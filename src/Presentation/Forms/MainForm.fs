
namespace CinemaSeatReservation

open System
open System.IO
open System.Drawing
open System.Drawing.Drawing2D
open System.Windows.Forms
open Types
open SeatGridView
open BookingPanel
open CinemaSeatReservation.Domain.Entities
open CinemaSeatReservation.Repositories.Interfaces
open CinemaSeatReservation.Application.Services.Interfaces
open CinemaSeatReservation.Application.Services.Implementations
open CinemaSeatReservation.Infrastructure.Storage

type MainForm(
    onTicketIssued   : Types.Ticket -> unit,
    storagePath      : string,
    ?onBookingIssued : Types.Ticket list -> unit
) as this =

    inherit Form()

    // ── Booking callback ──────────────────────────────────────
    let issueBooking =
        defaultArg onBookingIssued (fun tickets -> tickets |> List.iter onTicketIssued)

    // ── Storage paths ─────────────────────────────────────────
    let storageDirectory =
        let d = Path.GetDirectoryName storagePath
        if String.IsNullOrWhiteSpace d then AppContext.BaseDirectory else d
    let customerCsvPath = Path.Combine(storageDirectory, "customer.csv")
    let bookingCsvPath  = Path.Combine(storageDirectory, "bookings.csv")

    // ── Data ──────────────────────────────────────────────────
    let movies        = CsvCatalogStorage.loadMovies ()
    let showtimes     = CsvCatalogStorage.loadShowtimes ()
    let cinema        = SeatLayout.createCinemaForShowtimes (showtimes |> Seq.map (fun s -> s.Id))
    let loadedTickets = Storage.loadTickets storagePath

    let mutable existingIds =
        loadedTickets |> List.map (fun t -> t.TicketId) |> Set.ofList

    let issuedServiceTickets = ResizeArray<CinemaSeatReservation.Domain.Entities.Ticket>()

    // ── Ticket repository (logic unchanged) ───────────────────
    let ticketRepository =
        { new ITicketRepository with
            member _.Create(ticket) =
                let rec freshId () =
                    let c = "TKT-" + Guid.NewGuid().ToString("N").Substring(0,12).ToUpperInvariant()
                    if Set.contains c existingIds ||
                       issuedServiceTickets |> Seq.exists (fun t -> t.TicketId = c)
                    then freshId () else c
                let saved = { ticket with TicketId = freshId () }
                issuedServiceTickets.Add saved
                saved
            member _.GetById id =
                issuedServiceTickets |> Seq.tryFind (fun t -> t.TicketId = id)
            member _.GetByBookingId id =
                issuedServiceTickets |> Seq.filter (fun t -> t.BookingId = id) |> Seq.toList
            member _.GetByCustomerId id =
                issuedServiceTickets |> Seq.filter (fun t -> t.CustomerId = id) |> Seq.toList
            member _.GetAll() = List.ofSeq issuedServiceTickets }

    let ticketService = TicketService(ticketRepository) :> ITicketService

    let mutable currentMovieId  = movies    |> List.tryHead |> Option.map (fun m -> m.MovieId)  |> Option.defaultValue ""
    let mutable currentShowtime = showtimes |> List.tryHead |> Option.map (fun s -> s.Id)        |> Option.defaultValue ""
    let mutable selectedSeats   : (int * int) list = []

    // ═══════════════════════════════════════════════════════════
    // PALETTE
    // ═══════════════════════════════════════════════════════════
    let navy      = Color.FromArgb( 15,  23,  42)
    let navyMid   = Color.FromArgb( 24,  38,  66)
    let navyCard  = Color.FromArgb( 30,  46,  78)
    let blue      = Color.FromArgb( 56, 112, 230)
    let blueLight = Color.FromArgb(235, 242, 255)
    let pageBg    = Color.FromArgb(243, 246, 251)
    let cardBg    = Color.White
    let mutedFg   = Color.FromArgb(100, 116, 139)
    let darkFg    = Color.FromArgb( 15,  23,  42)

    // ═══════════════════════════════════════════════════════════
    // SHARED HELPERS
    // ═══════════════════════════════════════════════════════════
    let infoLbl text (pt: Point) (sz: Size) fsize color bold =
        new Label(
            Text      = text,
            Location  = pt,
            Size      = sz,
            Font      = new Font("Segoe UI", fsize,
                                 if bold then FontStyle.Bold else FontStyle.Regular),
            ForeColor = color,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        )

    // ═══════════════════════════════════════════════════════════
    // TOP HEADER BAR
    // ═══════════════════════════════════════════════════════════
    let headerPanel =
        new Panel(Dock = DockStyle.Top, Height = 64, BackColor = navy)

    // blue accent line at very bottom of header
    let headerBottomLine =
        new Panel(
            Dock      = DockStyle.Bottom,
            Height    = 2,
            BackColor = blue
        )

    let menuButton =
        new Button(
            Text      = "",
            Location  = Point(14, 12),
            Size      = Size(40, 40),
            BackColor = navyMid,
            FlatStyle = FlatStyle.Flat,
            Cursor    = Cursors.Hand,
            TabStop   = false
        )

    let titleLabel =
        new Label(
            Text      = "CINEMA",
            Location  = Point(68, 8),
            Size      = Size(180, 28),
            Font      = new Font("Segoe UI", 16.0f, FontStyle.Bold),
            ForeColor = Color.White,
            TextAlign = ContentAlignment.MiddleLeft
        )

    let subtitleLabel =
        new Label(
            Text      = "SEAT RESERVATION",
            Location  = Point(69, 36),
            Size      = Size(220, 15),
            Font      = new Font("Segoe UI", 7.0f, FontStyle.Bold),
            ForeColor = Color.FromArgb(100, 130, 185),
            TextAlign = ContentAlignment.MiddleLeft
        )

    let summaryLabel =
        new Label(
            Text      = "",
            Location  = Point(400, 12),
            Size      = Size(300, 40),
            TextAlign = ContentAlignment.MiddleRight,
            ForeColor = Color.FromArgb(180, 200, 235),
            Font      = new Font("Segoe UI", 9.0f)
        )

    // account badge — click opens customer details
    let mutable badgeHover = false
    let accountBadge =
        let p =
            new Panel(
                Location  = Point(0, 10),
                Size      = Size(46, 46),
                BackColor = Color.Transparent,
                Cursor    = Cursors.Hand
            )
        p.Paint.Add(fun e ->
            e.Graphics.SmoothingMode <- SmoothingMode.AntiAlias
            let cx = 23.0f
            let cy = 23.0f
            use fill = new SolidBrush(if badgeHover then Color.FromArgb(40, 58, 94) else navyCard)
            e.Graphics.FillEllipse(fill, cx - 21.0f, cy - 21.0f, 42.0f, 42.0f)
            use pen = new Pen((if badgeHover then blue else Color.FromArgb(74, 104, 168)), 1.6f)
            e.Graphics.DrawEllipse(pen, cx - 21.0f, cy - 21.0f, 42.0f, 42.0f)
            use fg = new SolidBrush(Color.FromArgb(190, 212, 245))
            e.Graphics.FillEllipse(fg, cx - 6.0f, cy - 9.0f, 12.0f, 12.0f)
            e.Graphics.DrawArc(pen, RectangleF(cx - 11.0f, cy + 1.0f, 22.0f, 14.0f), 15.0f, 150.0f))
        p.MouseEnter.Add(fun _ -> badgeHover <- true;  p.Invalidate())
        p.MouseLeave.Add(fun _ -> badgeHover <- false; p.Invalidate())
        p

    // ═══════════════════════════════════════════════════════════
    // DRAWER
    // ═══════════════════════════════════════════════════════════
    let drawerIconColor = Color.FromArgb(165, 185, 225)

    let drawDrawerIcon (kind: string) (g: Graphics) (btn: Button) =
        g.SmoothingMode <- SmoothingMode.AntiAlias
        use pen = new Pen(drawerIconColor, 1.7f)
        pen.StartCap <- LineCap.Round
        pen.EndCap   <- LineCap.Round
        use iconBrush = new SolidBrush(drawerIconColor)
        match kind with
        | "calendar" ->
            g.DrawEllipse(pen, RectangleF(14.0f, 11.0f, 4.5f, 4.5f))
            g.DrawEllipse(pen, RectangleF(21.0f, 11.0f, 4.5f, 4.5f))
            g.DrawRectangle(pen, RectangleF(12.0f, 15.0f, 16.0f, 13.0f))
            g.DrawLine(pen, 12.0f, 20.0f, 28.0f, 20.0f)
        | "ticket" ->
            g.DrawRectangle(pen, RectangleF(12.0f, 14.0f, 16.0f, 12.0f))
            g.DrawLine(pen, 20.0f, 14.0f, 20.0f, 26.0f)
            use bg = new SolidBrush(btn.BackColor)
            g.FillEllipse(bg, RectangleF(9.0f,  18.0f, 5.0f, 5.0f))
            g.FillEllipse(bg, RectangleF(26.0f, 18.0f, 5.0f, 5.0f))
        | "user" ->
            g.DrawEllipse(pen, RectangleF(16.0f, 11.0f, 8.0f, 8.0f))
            g.DrawArc(pen, RectangleF(12.0f, 21.0f, 16.0f, 10.0f), 15.0f, 150.0f)
        | "film" ->
            g.DrawRectangle(pen, RectangleF(12.0f, 13.0f, 16.0f, 14.0f))
            g.DrawLine(pen, 16.0f, 13.0f, 16.0f, 27.0f)
            g.DrawLine(pen, 24.0f, 13.0f, 24.0f, 27.0f)
            g.FillPolygon(iconBrush, [| PointF(17.5f, 16.5f); PointF(17.5f, 23.5f); PointF(25.5f, 20.0f) |])
        | "list" ->
            g.DrawLine(pen, 12.0f, 17.0f,  28.0f, 17.0f)
            g.DrawLine(pen, 12.0f, 20.5f, 28.0f, 20.5f)
            g.DrawLine(pen, 12.0f, 24.0f,  28.0f, 24.0f)
        | _ -> ()

    let createDrawerBtn text icon x y =
        let btn =
            new Button(
                Text      = text,
                Location  = Point(x, y),
                Size      = Size(220, 40),
                BackColor = navyCard,
                ForeColor = Color.FromArgb(200, 215, 240),
                FlatStyle = FlatStyle.Flat,
                Font      = new Font("Segoe UI", 9.0f, FontStyle.Bold),
                Cursor    = Cursors.Hand,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding   = Padding(38, 0, 0, 0),
                TabStop   = false
            )
        btn.Paint.Add(fun e -> drawDrawerIcon icon e.Graphics btn)
        btn

    let bookingsButton     = createDrawerBtn "MY BOOKINGS"      "calendar" 14  86
    let ticketsButton      = createDrawerBtn "MY TICKETS"       "ticket"   14 132
    let customerInfoButton = createDrawerBtn "CUSTOMER DETAILS" "user"     14 178
    let showMoviesButton   = createDrawerBtn "SHOW MOVIES"      "film"     14 254

    let drawerCloseButton =
        new Button(
            Text      = "✕",
            Location  = Point(212, 14),
            Size      = Size(32, 32),
            Anchor    = (AnchorStyles.Top ||| AnchorStyles.Right),
            BackColor = navyCard,
            ForeColor = Color.FromArgb(170, 190, 225),
            FlatStyle = FlatStyle.Flat,
            Font      = new Font("Segoe UI", 10.0f, FontStyle.Bold),
            Cursor    = Cursors.Hand,
            TabStop   = false
        )

    let movieNavigation =
        new FlowLayoutPanel(
            Location      = Point(14, 302),
            Size          = Size(228, 400),
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents  = true,
            AutoScroll    = false,
            BackColor     = navy,
            Padding       = Padding(6, 4, 6, 4),
            Anchor        = (AnchorStyles.Top ||| AnchorStyles.Bottom |||
                             AnchorStyles.Left ||| AnchorStyles.Right)
        )

    let drawerPanel =
        new Panel(
            Dock      = DockStyle.Left,
            Width     = 256,
            BackColor = navy,
            Visible   = false
        )

    // ═══════════════════════════════════════════════════════════
    // CONTENT AREA
    // ═══════════════════════════════════════════════════════════
    let contentPanel =
        new Panel(
            Dock       = DockStyle.Fill,
            BackColor  = pageBg,
            AutoScroll = false
        )

    // ── Seat card ─────────────────────────────────────────────
    let seatCard =
        new Panel(
            Location    = Point(16, 16),
            Size        = Size(860, 740),
            BackColor   = cardBg,
            BorderStyle = BorderStyle.None
        )

    // top accent bar
    let seatCardTopBar =
        new Panel(Location = Point(0, 0), Size = Size(860, 3), BackColor = blue)

    let seatTitle =
        new Label(
            Text      = "Choose Your Seats",
            Location  = Point(26, 16),
            Size      = Size(500, 28),
            Font      = new Font("Segoe UI", 14.5f, FontStyle.Bold),
            ForeColor = darkFg
        )

    let seatSubtitle =
        new Label(
            Text      = "Select one or more available seats from the cinema layout.",
            Location  = Point(27, 46),
            Size      = Size(600, 20),
            Font      = new Font("Segoe UI", 9.0f),
            ForeColor = mutedFg
        )

    // movie info band
    let movieBand =
        new Panel(
            Location  = Point(0, 72),
            Size      = Size(860, 158),
            BackColor = Color.FromArgb(249, 251, 254)
        )

    let moviePoster =
        new PictureBox(
            Location  = Point(22, 14),
            Size      = Size(100, 130),
            SizeMode  = PictureBoxSizeMode.Zoom,
            BackColor = Color.FromArgb(224, 232, 248)
        )

    let movieTitleDetail =
        new Label(
            Location     = Point(140, 14),
            Size         = Size(680, 30),
            Font         = new Font("Segoe UI", 16.0f, FontStyle.Bold),
            ForeColor    = darkFg,
            AutoEllipsis = true
        )

    let movieMetaDetail =
        new Label(
            Location     = Point(141, 50),
            Size         = Size(680, 22),
            Font         = new Font("Segoe UI", 9.0f, FontStyle.Bold),
            ForeColor    = blue,
            AutoEllipsis = true
        )

    let movieDescriptionDetail =
        new Label(
            Location     = Point(141, 76),
            Size         = Size(680, 68),
            Font         = new Font("Segoe UI", 9.5f),
            ForeColor    = Color.FromArgb(71, 85, 105),
            AutoEllipsis = true
        )

    let seatDivider =
        new Panel(
            Location  = Point(0, 230),
            Size      = Size(860, 1),
            BackColor = Color.FromArgb(226, 232, 240)
        )

    let seatGridView = new SeatGridView(SeatLayout.Rows, SeatLayout.Cols)

    // ── Booking host ──────────────────────────────────────────
    let bookingPanel = new BookingPanel(customerCsvPath)

    let bookingHost =
        new Panel(
            Location    = Point(892, 16),
            Size        = Size(340, 740),
            BackColor   = cardBg,
            BorderStyle = BorderStyle.None
        )

    let bookingHostTopBar =
        new Panel(Location = Point(0, 0), Size = Size(340, 3), BackColor = blue)

    // ═══════════════════════════════════════════════════════════
    // LAYOUT HELPERS
    // ═══════════════════════════════════════════════════════════
    let layoutHeader () =
        let sw = max 160 (this.ClientSize.Width - 660)
        summaryLabel.Location <- Point(max 340 (this.ClientSize.Width - sw - 90), 12)
        summaryLabel.Size     <- Size(sw, 40)
        summaryLabel.Visible  <- this.ClientSize.Width >= 740
        accountBadge.Location <- Point(this.ClientSize.Width - 68, 9)
        movieNavigation.Size  <-
            Size(max 210 (drawerPanel.ClientSize.Width - 28),
                 max 100 (drawerPanel.ClientSize.Height - 316))

    let layoutContent () =
        let m   = 16
        let gap = 12
        let hw  = 340
        let aw  = contentPanel.ClientSize.Width
        let ah  = contentPanel.ClientSize.Height
        let ph  = max 400 (ah - m * 2)
        let cw  = max 420 (aw - m * 2 - gap - hw)

        seatCard.Location <- Point(m, m)
        seatCard.Size     <- Size(cw, ph)
        seatCardTopBar.Size <- Size(cw, 3)

        movieBand.Size    <- Size(cw, 158)
        movieTitleDetail.Size       <- Size(max 200 (cw - 158), 30)
        movieMetaDetail.Size        <- Size(max 200 (cw - 158), 22)
        movieDescriptionDetail.Size <- Size(max 200 (cw - 158), 68)
        seatDivider.Size  <- Size(cw, 1)

        bookingHost.Location <- Point(m + cw + gap, m)
        bookingHost.Size     <- Size(hw, ph)
        bookingHostTopBar.Size <- Size(hw, 3)
        bookingPanel.Location <- Point(0, 0)
        bookingPanel.Size     <- Size(hw, ph)

        seatGridView.Location <- Point(22, 240)
        seatGridView.Size     <- Size(max 400 (cw - 44), max 300 (ph - 258))

    // ═══════════════════════════════════════════════════════════
    // VIEW REFRESH (logic unchanged)
    // ═══════════════════════════════════════════════════════════
    let updateMovieDetails (movie: Movie option) =
        match movie with
        | None ->
            movieTitleDetail.Text       <- "Select a movie"
            movieMetaDetail.Text        <- ""
            movieDescriptionDetail.Text <- "Choose a film from the menu to see its details."
            if not (isNull moviePoster.Image) then
                let old = moviePoster.Image
                moviePoster.Image <- null
                old.Dispose()
        | Some m ->
            movieTitleDetail.Text <- m.Title
            movieMetaDetail.Text  <- $"{m.Genre}  ·  {m.DurationMinutes} min  ·  ★ {m.Rating:F1}"
            movieDescriptionDetail.Text <- m.Description
            if not (isNull moviePoster.Image) then
                let old = moviePoster.Image
                moviePoster.Image <- null
                old.Dispose()
            let imgPath = CsvCatalogStorage.resolveAssetPath m.ImagePath
            if not (String.IsNullOrWhiteSpace m.ImagePath) && File.Exists imgPath then
                try
                    use src = Image.FromFile imgPath
                    moviePoster.Image <- new Bitmap(src)
                with _ -> moviePoster.Image <- null

    let refreshView () =
        let grid = Map.tryFind currentShowtime cinema |> Option.defaultValue (SeatLayout.createGrid ())
        seatGridView.Refresh grid
        bookingPanel.SetAvailableSeats grid
        let avail    = SeatLayout.countAvailable grid
        let reserved = SeatLayout.countReserved  grid
        let title   = movies    |> List.tryFind (fun m -> m.MovieId = currentMovieId) |> Option.map (fun m -> m.Title) |> Option.defaultValue "No movie"
        let startAt = showtimes |> List.tryFind (fun s -> s.Id = currentShowtime)     |> Option.map (fun s -> s.StartsAt.ToString("ddd, dd MMM yyyy  h:mm tt")) |> Option.defaultValue "No showtime"
        summaryLabel.Text <- $"{title}  ·  {startAt}    ✓{avail}  ✗{reserved}"

    // ═══════════════════════════════════════════════════════════
    // EVENT HANDLERS (logic unchanged)
    // ═══════════════════════════════════════════════════════════
    let handleShowtimeChanged showtime =
        if Map.containsKey showtime cinema then
            currentShowtime <- showtime
            selectedSeats   <- []
            seatGridView.ClearSelection()
            bookingPanel.SetSeats []
            bookingPanel.ShowMessage("", false)
            refreshView ()

    let selectMovie movieId =
        currentMovieId <- movieId
        let movie = movies |> List.tryFind (fun m -> m.MovieId = movieId)
        updateMovieDetails movie
        bookingPanel.SetMovieTitle(movie |> Option.map (fun m -> m.Title) |> Option.defaultValue "")
        let opts =
            showtimes
            |> List.filter (fun s -> s.MovieId = movieId)
            |> List.map (fun s -> s.Id, s.StartsAt.ToString("ddd, dd MMM yyyy  h:mm tt"))
        bookingPanel.SetShowtimes opts
        layoutContent ()
        if List.isEmpty opts then
            currentShowtime <- ""
            selectedSeats   <- []
            seatGridView.ClearSelection()
            bookingPanel.SetSeats []
            bookingPanel.ShowMessage("There are no showtimes for this movie.", true)
            refreshView ()

    let handleSeatClicked (row, col) =
        let grid = Map.tryFind currentShowtime cinema |> Option.defaultValue (SeatLayout.createGrid ())
        if Booking.isAvailable grid row col then
            selectedSeats <-
                if List.contains (row, col) selectedSeats
                then List.filter ((<>) (row, col)) selectedSeats
                else selectedSeats @ [ row, col ]
            seatGridView.SelectSeats selectedSeats
            bookingPanel.SetSeats selectedSeats
            let labels = selectedSeats |> List.map (fun (r,c) -> SeatLayout.seatLabel r c) |> String.concat ", "
            if List.isEmpty selectedSeats
            then bookingPanel.ShowMessage("No seats selected.", false)
            else bookingPanel.ShowMessage($"{selectedSeats.Length} seat(s) selected: {labels}", false)
        else
            bookingPanel.ShowMessage($"Seat {SeatLayout.seatLabel row col} is already reserved.", true)

    let handleBookRequested (requests: MultiSeatBookingRequest) =
        match requests with
        | [] -> bookingPanel.ShowMessage("Select at least one seat.", true)
        | head :: _ ->
            match Map.tryFind head.ShowtimeId cinema with
            | None -> bookingPanel.ShowMessage("Selected showtime was not found.", true)
            | Some grid ->
                if requests |> List.exists (fun r ->
                    r.ShowtimeId <> head.ShowtimeId ||
                    r.CustomerId <> head.CustomerId ||
                    r.CustomerEmail <> head.CustomerEmail)
                then bookingPanel.ShowMessage("All seats must use the same customer and showtime.", true)
                else
                    let reserved = ResizeArray<int * int>()
                    let mutable reservationError : string option = None
                    for req in requests do
                        if reservationError.IsNone then
                            match Booking.reserveSeat grid req.Row req.Col with
                            | Ok ()                -> reserved.Add(req.Row, req.Col)
                            | Error InvalidSeat    -> reservationError <- Some "Invalid seat position."
                            | Error AlreadyReserved ->
                                reservationError <- Some $"Seat {SeatLayout.seatLabel req.Row req.Col} is already reserved."
                    match reservationError with
                    | Some msg ->
                        for r,c in reserved do Booking.releaseSeat grid r c
                        bookingPanel.ShowMessage(msg, true)
                    | None ->
                        let bookingId = "BKG-" + Guid.NewGuid().ToString("N")
                        let booking : CinemaSeatReservation.Domain.Entities.Booking =
                            { Id = bookingId; ShowtimeId = head.ShowtimeId
                              CustomerId = head.CustomerId; BookedAt = DateTime.UtcNow }
                        let bookingSeats : CinemaSeatReservation.Domain.Entities.BookingSeat list =
                            requests |> List.map (fun req ->
                                { BookingId = bookingId; SeatId = SeatLayout.seatLabel req.Row req.Col })
                        match ticketService.GenerateTickets booking bookingSeats with
                        | Error err ->
                            for r,c in reserved do Booking.releaseSeat grid r c
                            bookingPanel.ShowMessage(err, true)
                        | Ok serviceTickets ->
                            let tickets : Types.Ticket list =
                                List.zip requests serviceTickets
                                |> List.map (fun (req, t) ->
                                    { Types.TicketId     = t.TicketId
                                      BookingId          = t.BookingId
                                      ShowtimeId         = req.ShowtimeId
                                      Showtime           = req.Showtime
                                      Row                = req.Row
                                      Col                = req.Col
                                      CustomerName       = req.CustomerName
                                      BookedAt           = t.IssuedAt })
                            match Storage.saveTickets storagePath tickets with
                            | Error err ->
                                for r,c in reserved do Booking.releaseSeat grid r c
                                bookingPanel.ShowMessage(err, true)
                            | Ok () ->
                                match CsvBookingStorage.saveBooking bookingCsvPath booking with
                                | Error err ->
                                    let ids = tickets |> List.map (fun t -> t.TicketId) |> Set.ofList
                                    Storage.deleteTickets storagePath ids |> ignore
                                    for r,c in reserved do Booking.releaseSeat grid r c
                                    bookingPanel.ShowMessage(err, true)
                                | Ok () ->
                                    existingIds <-
                                        tickets |> List.fold (fun s t -> Set.add t.TicketId s) existingIds
                                    selectedSeats <- []
                                    seatGridView.ClearSelection()
                                    if head.ShowtimeId = currentShowtime then refreshView ()
                                    bookingPanel.ClearInputs()
                                    let seats = requests |> List.map (fun r -> SeatLayout.seatLabel r.Row r.Col) |> String.concat ", "
                                    bookingPanel.ShowMessage($"Successfully booked {seats}.", false)
                                    issueBooking tickets

    // ═══════════════════════════════════════════════════════════
    // DIALOG HELPERS
    // ═══════════════════════════════════════════════════════════
    let makeInfoLabel text (pt: Point) (sz: Size) fsize color bold =
        new Label(
            Text         = text,
            Location     = pt,
            Size         = sz,
            Font         = new Font("Segoe UI", fsize,
                                    if bold then FontStyle.Bold else FontStyle.Regular),
            ForeColor    = color,
            TextAlign    = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        )

    let makeDialogButton (text: string) =
        let btn =
            new Button(
                Text      = text,
                Size      = Size(130, 40),
                Anchor    = (AnchorStyles.Right ||| AnchorStyles.Top),
                BackColor = blue,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font      = new Font("Segoe UI", 9.0f, FontStyle.Bold),
                Cursor    = Cursors.Hand,
                DialogResult = DialogResult.OK
            )
        btn.FlatAppearance.BorderSize         <- 0
        btn.FlatAppearance.MouseOverBackColor <- Color.FromArgb(37, 88, 195)
        btn

    let makeStyledDialog windowTitle clientW clientH =
        new Form(
            Text             = windowTitle,
            StartPosition    = FormStartPosition.CenterParent,
            FormBorderStyle  = FormBorderStyle.Sizable,
            MaximizeBox      = false,
            MinimizeBox      = false,
            MinimumSize      = Size(520, 380),
            ClientSize       = Size(clientW, clientH),
            BackColor        = Color.FromArgb(246, 248, 252),
            Font             = new Font("Segoe UI", 9.0f)
        )

    let makeDialogHeader (dialog: Form) title subtitle =
        let hdr = new Panel(Dock = DockStyle.Top, Height = 88, BackColor = navy)
        let accent = new Panel(Dock = DockStyle.Top, Height = 3, BackColor = blue)
        let t = makeInfoLabel title    (Point(26, 16)) (Size(dialog.ClientSize.Width - 52, 30)) 16.0f Color.White true
        let s = makeInfoLabel subtitle (Point(27, 50)) (Size(dialog.ClientSize.Width - 54, 24)) 9.5f (Color.FromArgb(160, 192, 235)) false
        hdr.Controls.AddRange([| accent :> Control; t :> Control; s :> Control |])
        hdr

    let makeDialogFooter (dialog: Form) btnText =
        let footer = new Panel(Dock = DockStyle.Bottom, Height = 64, BackColor = cardBg)
        let hairline = new Panel(Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(226, 232, 240))
        let btn = makeDialogButton btnText
        footer.Controls.Add hairline
        footer.Controls.Add btn
        footer.Resize.Add(fun _ -> btn.Location <- Point(footer.ClientSize.Width - 154, 12))
        dialog.AcceptButton <- btn
        dialog.CancelButton <- btn
        footer

    let makeCard (width: int) (height: int) (build: Panel -> unit) =
        let card =
            new Panel(
                Size        = Size(width, height),
                BackColor   = cardBg,
                BorderStyle = BorderStyle.None,
                Margin      = Padding(0, 0, 0, 12)
            )
        // left accent bar
        let accent = new Panel(Location = Point(0, 0), Size = Size(4, height), BackColor = blue)
        // subtle bottom border
        let bottom = new Panel(Location = Point(0, height - 1), Size = Size(width, 1), BackColor = Color.FromArgb(226, 232, 240))
        card.Controls.Add accent
        card.Controls.Add bottom
        build card
        // drop-shadow illusion via Paint on parent — handled by card itself with a subtle border paint
        card.Paint.Add(fun e ->
            e.Graphics.SmoothingMode <- SmoothingMode.AntiAlias
            use pen = new Pen(Color.FromArgb(220, 228, 242), 1.0f)
            e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1)
        )
        card :> Control

    let showStyledDialog windowTitle headerTitle headerSubtitle (buildCards: int -> Control list) =
        use dialog = makeStyledDialog windowTitle 660 500
        let hdr    = makeDialogHeader dialog headerTitle headerSubtitle
        let footer = makeDialogFooter dialog "CLOSE"
        let pale   = Color.FromArgb(246, 248, 252)
        let scroll =
            new FlowLayoutPanel(
                Dock          = DockStyle.Fill,
                AutoScroll    = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents  = false,
                Padding       = Padding(22, 16, 22, 16),
                BackColor     = pale
            )
        let rebuild () =
            scroll.Controls.Clear()
            let cw = max 380 (scroll.ClientSize.Width - 46)
            for ctrl in buildCards cw do scroll.Controls.Add ctrl
        scroll.SizeChanged.Add(fun _ -> rebuild ())
        dialog.Controls.Add scroll
        dialog.Controls.Add footer
        dialog.Controls.Add hdr
        dialog.Shown.Add(fun _ -> rebuild ())
        dialog.ShowDialog(this) |> ignore

    let showTextDialog title content =
        use dialog = makeStyledDialog title 700 540
        let hdr    = makeDialogHeader dialog title "Review the information below."
        let footer = makeDialogFooter dialog "CLOSE"
        let pale   = Color.FromArgb(246, 248, 252)
        let details =
            new TextBox(
                Dock        = DockStyle.Fill,
                Multiline   = true,
                ReadOnly    = true,
                ScrollBars  = ScrollBars.Vertical,
                WordWrap    = true,
                BorderStyle = BorderStyle.None,
                BackColor   = pale,
                Font        = new Font("Segoe UI", 10.0f),
                Padding     = Padding(22, 14, 22, 14),
                Text        = content
            )
        dialog.Controls.Add details
        dialog.Controls.Add footer
        dialog.Controls.Add hdr
        dialog.ShowDialog(this) |> ignore

    // ── Customer info dialog ───────────────────────────────────
    let showCustomerInfo () =
        let email = bookingPanel.CustomerEmail
        if String.IsNullOrWhiteSpace email then
            bookingPanel.FocusCustomerInfo()
            MessageBox.Show(this, "Enter the customer's email in the booking panel first.", "Customer details") |> ignore
        else
            let (name, customerId, subtitle) =
                match CsvCustomerStorage.findByEmail customerCsvPath email with
                | Some c -> c.Name, c.Id, "Your profile is saved and ready."
                | None   ->
                    let n = bookingPanel.CustomerName
                    (if String.IsNullOrWhiteSpace n then "Not saved yet" else n),
                    "(not saved yet)",
                    "This profile will be created with the first booking."
            showStyledDialog "Customer Details" "CUSTOMER PROFILE" subtitle
                (fun w ->
                    [ makeCard w 168 (fun card ->
                        card.Controls.AddRange([|
                            makeInfoLabel "CUSTOMER ID" (Point(22,14)) (Size(w-40,20)) 7.5f mutedFg true :> Control
                            makeInfoLabel customerId    (Point(22,36)) (Size(w-40,22)) 9.0f blue    true :> Control
                            makeInfoLabel "NAME"        (Point(22,72)) (Size(w-40,20)) 7.5f mutedFg true :> Control
                            makeInfoLabel name          (Point(22,94)) (Size(w-40,26)) 12.0f darkFg true :> Control
                            makeInfoLabel "EMAIL"       (Point(22,128))(Size(w-40,20)) 7.5f mutedFg true :> Control
                            makeInfoLabel email         (Point(22,148))(Size(w-40,22)) 10.0f blue   false:> Control
                        |])
                    ) ]
                )

    let findCustomerForHistory () =
        let email = bookingPanel.CustomerEmail
        if String.IsNullOrWhiteSpace email then
            MessageBox.Show(this, "Enter your email in the booking panel first.", "Email required") |> ignore
            None
        else
            match CsvCustomerStorage.findByEmail customerCsvPath email with
            | Some c -> Some c
            | None ->
                MessageBox.Show(this, "No customer was found for that email.", "Customer not found") |> ignore
                None

    let showCustomerBookings () =
        match findCustomerForHistory () with
        | None -> ()
        | Some customer ->
            let bookings = CsvBookingStorage.getByCustomerId bookingCsvPath customer.Id
            let tickets  = Storage.loadTickets storagePath
            let pale = Color.FromArgb(246, 248, 252)
            let subtitle =
                if List.isEmpty bookings then "No bookings found."
                elif bookings.Length = 1 then "1 booking found."
                else $"{bookings.Length} bookings found."
            showStyledDialog $"Bookings for {customer.Email}" "MY BOOKINGS" subtitle
                (fun w ->
                    if List.isEmpty bookings then
                        [ makeCard w 60 (fun card ->
                            card.Controls.Add(
                                makeInfoLabel $"No bookings were found for {customer.Email}."
                                    (Point(22,18)) (Size(w-40,26)) 10.0f mutedFg false)) ]
                    else
                        bookings |> List.map (fun b ->
                            let seatList =
                                tickets
                                |> List.filter (fun t -> t.BookingId = b.Id)
                                |> List.map (fun t -> SeatLayout.seatLabel t.Row t.Col)
                            let stText =
                                showtimes
                                |> List.tryFind (fun s -> s.Id = b.ShowtimeId)
                                |> Option.map (fun s ->
                                    let title = movies |> List.tryFind (fun m -> m.MovieId = s.MovieId) |> Option.map (fun m -> m.Title) |> Option.defaultValue "Movie"
                                    let dateStr = s.StartsAt.ToString("ddd, dd MMM yyyy  h:mm tt")
                                    $"{title}  ·  {dateStr}")
                                |> Option.defaultValue b.ShowtimeId
                            let seatsText =
                                if List.isEmpty seatList then "(ticket details unavailable)"
                                else String.concat ", " seatList
                            makeCard w 168 (fun card ->
                                let count = seatList.Length
                                let seatTile =
                                    new Panel(Location = Point(w-114, 30),
                                              Size = Size(90, 100), BackColor = pale)
                                let sCap = makeInfoLabel "SEATS" (Point(0,14)) (Size(90,18)) 7.5f mutedFg true
                                sCap.TextAlign <- ContentAlignment.MiddleCenter
                                let sNum = makeInfoLabel (string count)
                                               (Point(0,32)) (Size(90,44)) 22.0f blue true
                                sNum.TextAlign <- ContentAlignment.MiddleCenter
                                let sSub = makeInfoLabel (if count = 1 then "seat" else "seats")
                                               (Point(0,76)) (Size(90,18)) 8.0f mutedFg false
                                sSub.TextAlign <- ContentAlignment.MiddleCenter
                                seatTile.Controls.AddRange([| sCap :> Control; sNum :> Control; sSub :> Control |])
                                card.Controls.AddRange([|
                                    makeInfoLabel $"BOOKING  ·  {b.Id}"
                                        (Point(22,13)) (Size(w-148,24)) 9.0f blue true :> Control
                                    makeInfoLabel customer.Name
                                        (Point(22,44)) (Size(w-152,26)) 12.0f darkFg true :> Control
                                    makeInfoLabel $"SHOWTIME  {stText}"
                                        (Point(22,76)) (Size(w-152,22)) 9.0f mutedFg false :> Control
                                    makeInfoLabel (b.BookedAt.ToLocalTime().ToString("dd MMM yyyy  ·  h:mm tt"))
                                        (Point(22,102))(Size(w-152,18)) 8.0f mutedFg false :> Control
                                    makeInfoLabel $"SEATS  {seatsText}"
                                        (Point(22,126))(Size(w-152,20)) 9.0f blue false :> Control
                                    seatTile :> Control
                                |])
                            )
                        )
                )

    let showCustomerTickets () =
        match findCustomerForHistory () with
        | None -> ()
        | Some customer ->
            let bookingIds =
                CsvBookingStorage.getByCustomerId bookingCsvPath customer.Id
                |> List.map (fun b -> b.Id) |> Set.ofList
            let tickets =
                Storage.loadTickets storagePath
                |> List.filter (fun t -> Set.contains t.BookingId bookingIds)
            let pale = Color.FromArgb(246, 248, 252)
            let subtitle =
                if List.isEmpty tickets then "No tickets found."
                else let n = tickets.Length in if n = 1 then "1 ticket found." else $"{n} tickets found."
            showStyledDialog $"Tickets for {customer.Email}" "MY TICKETS" subtitle
                (fun w ->
                    if List.isEmpty tickets then
                        [ makeCard w 60 (fun card ->
                            card.Controls.Add(
                                makeInfoLabel $"No tickets were found for {customer.Email}."
                                    (Point(22,18)) (Size(w-40,26)) 10.0f mutedFg false)) ]
                    else
                        tickets |> List.map (fun ticket ->
                            makeCard w 154 (fun card ->
                                let seatTile =
                                    new Panel(Location = Point(w-114, 28),
                                              Size = Size(90, 96), BackColor = pale)
                                let sCap = makeInfoLabel "SEAT" (Point(0,12)) (Size(90,18)) 7.5f mutedFg true
                                sCap.TextAlign <- ContentAlignment.MiddleCenter
                                let sNum = makeInfoLabel (SeatLayout.seatLabel ticket.Row ticket.Col)
                                               (Point(0,30)) (Size(90,42)) 20.0f blue true
                                sNum.TextAlign <- ContentAlignment.MiddleCenter
                                seatTile.Controls.AddRange([| sCap :> Control; sNum :> Control |])
                                card.Controls.AddRange([|
                                    makeInfoLabel $"E-TICKET  ·  {ticket.TicketId}"
                                        (Point(22,13)) (Size(w-148,24)) 9.0f blue true :> Control
                                    makeInfoLabel $"BOOKING  {ticket.BookingId}"
                                        (Point(22,42)) (Size(w-148,22)) 8.0f mutedFg false :> Control
                                    makeInfoLabel customer.Name
                                        (Point(22,74)) (Size(w-152,26)) 12.0f darkFg true :> Control
                                    makeInfoLabel $"SHOWTIME  {ticket.Showtime}"
                                        (Point(22,104))(Size(w-152,22)) 9.0f mutedFg false :> Control
                                    makeInfoLabel (ticket.BookedAt.ToLocalTime().ToString("dd MMM yyyy  h:mm tt"))
                                        (Point(22,128))(Size(w-152,18)) 8.0f mutedFg false :> Control
                                    seatTile :> Control
                                |])
                            )
                        )
                )

    // ═══════════════════════════════════════════════════════════
    // FORM INITIALIZATION
    // ═══════════════════════════════════════════════════════════
    do
        Storage.restoreReservations cinema loadedTickets

        this.Text            <- "Cinema Seat Reservation"
        this.StartPosition   <- FormStartPosition.CenterScreen
        this.FormBorderStyle <- FormBorderStyle.Sizable
        this.MinimumSize     <- Size(800, 640)
        this.ClientSize      <- Size(1340, 840)
        this.BackColor       <- pageBg
        this.Font            <- new Font("Segoe UI", 9.0f)
        this.AutoScaleMode   <- AutoScaleMode.Font

        // ── Header ──
        headerPanel.Paint.Add(fun e ->
            use br = new LinearGradientBrush(
                            headerPanel.ClientRectangle,
                            navy, navyMid, LinearGradientMode.Vertical)
            e.Graphics.FillRectangle(br, headerPanel.ClientRectangle))
        headerPanel.Controls.Add headerBottomLine
        headerPanel.Controls.Add titleLabel
        headerPanel.Controls.Add subtitleLabel
        headerPanel.Controls.Add summaryLabel
        headerPanel.Controls.Add accountBadge
        headerPanel.Controls.Add menuButton

        accountBadge.Click.Add(fun _ -> showCustomerInfo ())

        menuButton.FlatAppearance.BorderSize         <- 0
        menuButton.FlatAppearance.MouseOverBackColor <- Color.FromArgb(38, 56, 86)
        // hamburger lines
        menuButton.Paint.Add(fun e ->
            e.Graphics.SmoothingMode <- SmoothingMode.AntiAlias
            use pen = new Pen(Color.White, 1.8f)
            pen.StartCap <- LineCap.Round
            pen.EndCap   <- LineCap.Round
            let cx = menuButton.ClientSize.Width  / 2
            let cy = menuButton.ClientSize.Height / 2
            e.Graphics.DrawLine(pen, cx - 9, cy - 7, cx + 9, cy - 7)
            e.Graphics.DrawLine(pen, cx - 9, cy,     cx + 9, cy)
            e.Graphics.DrawLine(pen, cx - 9, cy + 7, cx + 9, cy + 7)
        )

        // ── Drawer ──
        let dLogo =
            new Label(
                Text      = "CINEMA",
                Location  = Point(16, 16),
                Size      = Size(220, 26),
                Font      = new Font("Segoe UI", 13.0f, FontStyle.Bold),
                ForeColor = Color.White
            )
        let dSub =
            new Label(
                Text      = "SEAT RESERVATION SYSTEM",
                Location  = Point(17, 42),
                Size      = Size(220, 15),
                Font      = new Font("Segoe UI", 7.0f, FontStyle.Bold),
                ForeColor = Color.FromArgb(80, 110, 160)
            )
        let dDiv1 =
            new Panel(
                Location  = Point(0, 60),
                Size      = Size(256, 1),
                BackColor = Color.FromArgb(36, 55, 88)
            )
        let dDiv2 =
            new Panel(
                Location  = Point(0, 228),
                Size      = Size(256, 1),
                BackColor = Color.FromArgb(36, 55, 88)
            )
        let dDiv3 =
            new Panel(
                Dock      = DockStyle.Right,
                Width     = 1,
                BackColor = Color.FromArgb(42, 60, 92)
            )
        // section label inside drawer
        let dSectionLbl text y =
            new Label(
                Text      = text,
                Location  = Point(16, y),
                Size      = Size(220, 14),
                Font      = new Font("Segoe UI", 7.0f, FontStyle.Bold),
                ForeColor = Color.FromArgb(80, 110, 160)
            )
        let accountSectionLbl = dSectionLbl "ACCOUNT" 68
        let moviesSectionLbl  = dSectionLbl "MOVIES"  236

        for btn in [| bookingsButton; ticketsButton; customerInfoButton; showMoviesButton; drawerCloseButton |] do
            btn.FlatAppearance.BorderSize         <- 0
            btn.FlatAppearance.MouseOverBackColor <- Color.FromArgb(38, 58, 94)

        movieNavigation.Location <- Point(14, 302)
        movieNavigation.Size     <- Size(228, max 100 (drawerPanel.ClientSize.Height - 316))

        drawerPanel.Controls.AddRange(
            [| dLogo              :> Control
               dSub               :> Control
               dDiv1              :> Control
               accountSectionLbl  :> Control
               bookingsButton     :> Control
               ticketsButton      :> Control
               customerInfoButton :> Control
               dDiv2              :> Control
               moviesSectionLbl   :> Control
               showMoviesButton   :> Control
               movieNavigation    :> Control
               drawerCloseButton  :> Control
               dDiv3              :> Control |]
        )

        // ── Movie cards: poster on top, title below ──
        let cardNormalBg  = Color.FromArgb(26,  40,  65)
        let cardHoverBg   = Color.FromArgb(38,  56,  88)
        let cardSelBg     = Color.FromArgb(30,  58, 104)
        let cardBorder    = Color.FromArgb(48,  70, 108)
        let movieCards    = ResizeArray<Panel>()

        let cardIsSelected (c: Panel) =
            match c.Tag with
            | :? bool as b -> b
            | _ -> false

        let selectMovieCard (card: Panel) (movieId: string) =
            for c in movieCards do
                c.Tag       <- false
                c.BackColor <- cardNormalBg
                c.Invalidate()
            card.Tag       <- true
            card.BackColor <- cardSelBg
            card.Invalidate()
            selectMovie movieId

        let drawCardBorder (e: PaintEventArgs) (card: Panel) =
            e.Graphics.SmoothingMode <- SmoothingMode.AntiAlias
            let sel = cardIsSelected card
            use pen = new Pen((if sel then blue else cardBorder), (if sel then 2.0f else 1.0f))
            let rc = RectangleF(0.5f, 0.5f, float32 (card.Width - 1), float32 (card.Height - 1))
            use path = new GraphicsPath()
            let d = 14.0f
            path.AddArc(rc.X,           rc.Y,            d, d, 180.0f, 90.0f)
            path.AddArc(rc.Right - d,   rc.Y,            d, d, 270.0f, 90.0f)
            path.AddArc(rc.Right - d,   rc.Bottom - d,   d, d,   0.0f, 90.0f)
            path.AddArc(rc.X,           rc.Bottom - d,   d, d,  90.0f, 90.0f)
            path.CloseFigure()
            e.Graphics.DrawPath(pen, path)

        for movie in movies do
            let card =
                new Panel(
                    Size      = Size(100, 84),
                    BackColor = cardNormalBg,
                    Cursor    = Cursors.Hand,
                    Margin    = Padding(3),
                    Tag       = false
                )

            let pic =
                new PictureBox(
                    Location  = Point(4, 4),
                    Size      = Size(92, 48),
                    SizeMode  = PictureBoxSizeMode.Zoom,
                    BackColor = navyCard
                )
            if not (String.IsNullOrWhiteSpace movie.ImagePath) then
                try
                    let imgPath = CsvCatalogStorage.resolveAssetPath movie.ImagePath
                    if File.Exists imgPath then
                        use src = Image.FromFile imgPath
                        pic.Image <- new Bitmap(src)
                with _ -> ()

            let title =
                new Label(
                    Text         = movie.Title,
                    Location     = Point(3, 54),
                    Size         = Size(94, 26),
                    Font         = new Font("Segoe UI", 7.5f, FontStyle.Bold),
                    ForeColor    = Color.FromArgb(205, 220, 245),
                    TextAlign    = ContentAlignment.MiddleCenter,
                    AutoEllipsis = true
                )

            card.Paint.Add(fun e -> drawCardBorder e card)
            card.MouseEnter.Add(fun _ ->
                if not (cardIsSelected card) then card.BackColor <- cardHoverBg)
            card.MouseLeave.Add(fun _ ->
                card.BackColor <- (if cardIsSelected card then cardSelBg else cardNormalBg))

            let activate () = selectMovieCard card movie.MovieId
            card.Click.Add(fun _ -> activate ())
            pic.Click.Add(fun _ -> activate ())
            title.Click.Add(fun _ -> activate ())

            card.Controls.AddRange([| pic :> Control; title :> Control |])
            movieCards.Add card
            movieNavigation.Controls.Add card

        // ── Seat card ──
        movieBand.Controls.AddRange(
            [| moviePoster            :> Control
               movieTitleDetail       :> Control
               movieMetaDetail        :> Control
               movieDescriptionDetail :> Control |]
        )
        seatGridView.Anchor <-
            AnchorStyles.Top ||| AnchorStyles.Bottom |||
            AnchorStyles.Left ||| AnchorStyles.Right

        seatCard.Controls.Add seatCardTopBar
        seatCard.Controls.Add seatTitle
        seatCard.Controls.Add seatSubtitle
        seatCard.Controls.Add movieBand
        seatCard.Controls.Add seatDivider
        seatCard.Controls.Add seatGridView

        // subtle shadow effect on seat card via Paint
        seatCard.Paint.Add(fun e ->
            use pen = new Pen(Color.FromArgb(220, 228, 244), 1.0f)
            e.Graphics.DrawRectangle(pen, 0, 0, seatCard.Width - 1, seatCard.Height - 1)
        )

        // ── Booking host ──
        bookingHost.Controls.Add bookingHostTopBar
        bookingPanel.Location <- Point(0, 0)
        bookingPanel.Anchor   <- AnchorStyles.Top ||| AnchorStyles.Left
        bookingHost.Controls.Add bookingPanel

        bookingHost.Paint.Add(fun e ->
            use pen = new Pen(Color.FromArgb(220, 228, 244), 1.0f)
            e.Graphics.DrawRectangle(pen, 0, 0, bookingHost.Width - 1, bookingHost.Height - 1)
        )

        seatCard.Anchor    <- AnchorStyles.Top ||| AnchorStyles.Left
        bookingHost.Anchor <- AnchorStyles.Top ||| AnchorStyles.Left

        contentPanel.Controls.Add seatCard
        contentPanel.Controls.Add bookingHost

        // ── Wire events ──
        bookingPanel.ShowtimeChanged.Add   handleShowtimeChanged
        seatGridView.SeatClicked.Add       handleSeatClicked
        bookingPanel.BookSeatsRequested.Add handleBookRequested

        bookingsButton.Click.Add(fun _ ->
            drawerPanel.Visible <- false; layoutContent (); showCustomerBookings ())
        ticketsButton.Click.Add(fun _ ->
            drawerPanel.Visible <- false; layoutContent (); showCustomerTickets ())
        showMoviesButton.Click.Add(fun _ ->
            movieNavigation.Visible <- not movieNavigation.Visible
            showMoviesButton.Text   <-
                if movieNavigation.Visible then "HIDE MOVIES" else "SHOW MOVIES")
        customerInfoButton.Click.Add(fun _ ->
            drawerPanel.Visible <- false; layoutContent (); showCustomerInfo ())
        drawerCloseButton.Click.Add(fun _ ->
            drawerPanel.Visible <- false; layoutContent ())
        menuButton.Click.Add(fun _ ->
            drawerPanel.Visible <- not drawerPanel.Visible; layoutContent ())
        drawerPanel.Resize.Add(fun _ ->
            movieNavigation.Size <-
                Size(max 210 (drawerPanel.ClientSize.Width - 28),
                     max 100 (drawerPanel.ClientSize.Height - 316)))

        this.KeyPreview <- true
        this.KeyDown.Add(fun e ->
            if e.KeyCode = Keys.Escape && drawerPanel.Visible then
                drawerPanel.Visible <- false
                layoutContent ())

        if not (List.isEmpty movies) then
            match movieCards |> Seq.tryHead with
            | Some c -> c.Tag <- true; c.BackColor <- cardSelBg; c.Invalidate()
            | None -> ()
            selectMovie currentMovieId
        contentPanel.Resize.Add(fun _ -> layoutContent ())
        this.Resize.Add(fun _ -> layoutHeader ())

        this.Controls.Add contentPanel
        this.Controls.Add drawerPanel
        this.Controls.Add headerPanel

        layoutHeader ()
        layoutContent ()
        refreshView ()

    // ═══════════════════════════════════════════════════════════
    // CONSTRUCTORS + PUBLIC MEMBERS
    // ═══════════════════════════════════════════════════════════
    new() =
        new MainForm(ignore, Storage.DefaultPath, onBookingIssued = TicketDialog.showMany)

    member _.SeatGrid          = seatGridView
    member _.BookingInputPanel = bookingPanel
    member _.SummaryText       = summaryLabel.Text

module MainForm =
    let buildMainForm () : Form = new MainForm() :> Form
