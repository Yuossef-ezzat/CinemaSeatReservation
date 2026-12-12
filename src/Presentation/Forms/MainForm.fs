
namespace CinemaSeatReservation

open System
open System.IO
open System.Drawing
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
    onTicketIssued: Types.Ticket -> unit,
    storagePath: string,
    ?onBookingIssued: Types.Ticket list -> unit
) as this =

    inherit Form()

    let issueBooking =
        defaultArg onBookingIssued (fun tickets ->
            tickets |> List.iter onTicketIssued
        )

    let storageDirectory =
        let directory = Path.GetDirectoryName storagePath
        if String.IsNullOrWhiteSpace directory then AppContext.BaseDirectory else directory
    let customerCsvPath = Path.Combine(storageDirectory, "customer.csv")
    let bookingCsvPath = Path.Combine(storageDirectory, "bookings.csv")

    let movies = CsvCatalogStorage.loadMovies ()
    let showtimes = CsvCatalogStorage.loadShowtimes ()
    let cinema = SeatLayout.createCinemaForShowtimes (showtimes |> Seq.map (fun showtime -> showtime.Id))
    let loadedTickets = Storage.loadTickets storagePath

    let mutable existingIds =
        loadedTickets
        |> List.map (fun t -> t.TicketId)
        |> Set.ofList

    let issuedServiceTickets =
        ResizeArray<CinemaSeatReservation.Domain.Entities.Ticket>()

    let ticketRepository =
        { new ITicketRepository with

            member _.Create(ticket) =
                let rec freshId () =
                    let candidate =
                        "TKT-" +
                        Guid.NewGuid().ToString("N").Substring(0, 12).ToUpperInvariant()

                    if Set.contains candidate existingIds ||
                       issuedServiceTickets |> Seq.exists (fun t -> t.TicketId = candidate) then
                        freshId ()
                    else
                        candidate

                let saved =
                    { ticket with TicketId = freshId () }

                issuedServiceTickets.Add saved
                saved

            member _.GetById(id) =
                issuedServiceTickets
                |> Seq.tryFind (fun t -> t.TicketId = id)

            member _.GetByBookingId(id) =
                issuedServiceTickets
                |> Seq.filter (fun t -> t.BookingId = id)
                |> Seq.toList

            member _.GetByCustomerId(id) =
                issuedServiceTickets
                |> Seq.filter (fun t -> t.CustomerId = id)
                |> Seq.toList

            member _.GetAll() =
                List.ofSeq issuedServiceTickets
        }

    let ticketService =
        TicketService(ticketRepository) :> ITicketService

    let mutable currentMovieId = movies |> List.tryHead |> Option.map (fun movie -> movie.MovieId) |> Option.defaultValue ""
    let mutable currentShowtime = showtimes |> List.tryHead |> Option.map (fun showtime -> showtime.Id) |> Option.defaultValue ""
    let mutable selectedSeats : (int * int) list = []

    // ---------------------------------------------------------
    // THEME
    // ---------------------------------------------------------

    let navy = Color.FromArgb(24, 35, 58)
    let background = Color.FromArgb(244, 247, 252)
    let muted = Color.FromArgb(170, 184, 205)

    // ---------------------------------------------------------
    // HEADER
    // ---------------------------------------------------------

    let headerPanel =
        new Panel(
            Dock = DockStyle.Top,
            Height = 72,
            BackColor = navy
        )

    let menuButton =
        new Button(
            Text = "MENU",
            Location = Point(20, 17),
            Size = Size(76, 38),
            BackColor = Color.FromArgb(55, 112, 230),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9.0f, FontStyle.Bold),
            Cursor = Cursors.Hand
        )

    let titleLabel =
        new Label(
            Text = "CINEMA",
            Location = Point(112, 13),
            Size = Size(220, 34),
            Font = new Font("Segoe UI", 18.0f, FontStyle.Bold),
            ForeColor = Color.White,
            TextAlign = ContentAlignment.MiddleLeft
        )

    let subtitleLabel =
        new Label(
            Text = "SEAT RESERVATION SYSTEM",
            Location = Point(114, 45),
            Size = Size(300, 17),
            Font = new Font("Segoe UI", 8.0f, FontStyle.Bold),
            ForeColor = Color.FromArgb(160, 180, 210),
            TextAlign = ContentAlignment.MiddleLeft
        )

    let summaryLabel =
        new Label(
            Text = "",
            Location = Point(420, 25),
            Size = Size(300, 38),
            TextAlign = ContentAlignment.MiddleRight,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 10.0f, FontStyle.Regular)
        )

    // ---------------------------------------------------------
    // MAIN CONTENT
    // ---------------------------------------------------------

    let createHeaderButton text x y =
        new Button(
            Text = text,
            Location = Point(x, y),
            Size = Size(218, 38),
            BackColor = Color.FromArgb(55, 112, 230),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9.0f, FontStyle.Bold),
            Cursor = Cursors.Hand
        )

    let bookingsButton = createHeaderButton "MY BOOKINGS" 16 62
    let ticketsButton = createHeaderButton "MY TICKETS" 16 112
    let customerInfoButton = createHeaderButton "CUSTOMER DETAILS" 16 162
    let showMoviesButton = createHeaderButton "SHOW MOVIES" 16 204
    let movieNavigation =
        new FlowLayoutPanel(
            Location = Point(12, 252),
            Size = Size(226, 470),
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = navy,
            Anchor = (AnchorStyles.Top ||| AnchorStyles.Bottom ||| AnchorStyles.Left ||| AnchorStyles.Right)
        )
    let drawerPanel =
        new Panel(
            Dock = DockStyle.Left,
            Width = 250,
            BackColor = navy,
            Visible = false
        )
    let layoutHeader () =
        let summaryWidth = max 140 (this.ClientSize.Width - 610)
        summaryLabel.Location <- Point(max 360 (this.ClientSize.Width - summaryWidth - 24), 17)
        summaryLabel.Size <- Size(summaryWidth, 38)
        summaryLabel.Visible <- this.ClientSize.Width >= 760
        movieNavigation.Size <- Size(max 200 (drawerPanel.ClientSize.Width - 24), max 120 (drawerPanel.ClientSize.Height - 268))
    let contentPanel =
        new Panel(
            Dock = DockStyle.Fill,
            BackColor = background,
            Padding = Padding(24),
            AutoScroll = true
        )

    let seatCard =
        new Panel(
            Location = Point(24, 24),
            Size = Size(850, 740),
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Anchor = (AnchorStyles.Top ||| AnchorStyles.Bottom ||| AnchorStyles.Left ||| AnchorStyles.Right)
        )

    let seatTitle =
        new Label(
            Text = "Choose Your Seats",
            Location = Point(26, 20),
            Size = Size(500, 32),
            Font = new Font("Segoe UI", 16.0f, FontStyle.Bold),
            ForeColor = navy
        )

    let seatSubtitle =
        new Label(
            Text = "Select one or more available seats from the cinema layout.",
            Location = Point(28, 55),
            Size = Size(600, 24),
            Font = new Font("Segoe UI", 9.0f),
            ForeColor = Color.FromArgb(130, 143, 163)
        )

    let seatDivider =
        new Panel(
            Location = Point(25, 248),
            Size = Size(795, 1),
            BackColor = Color.FromArgb(230, 235, 243)
        )

    let moviePoster =
        new PictureBox(
            Location = Point(26, 94),
            Size = Size(108, 140),
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.FromArgb(238, 242, 248)
        )

    let movieTitleDetail =
        new Label(
            Location = Point(152, 94),
            Size = Size(620, 32),
            Font = new Font("Segoe UI", 17.0f, FontStyle.Bold),
            ForeColor = navy,
            AutoEllipsis = true
        )

    let movieMetaDetail =
        new Label(
            Location = Point(154, 132),
            Size = Size(620, 26),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(55, 112, 230),
            AutoEllipsis = true
        )

    let movieDescriptionDetail =
        new Label(
            Location = Point(154, 164),
            Size = Size(620, 66),
            Font = new Font("Segoe UI", 10.0f),
            ForeColor = Color.FromArgb(85, 96, 115),
            AutoEllipsis = true
        )

    let seatGridView =
        new SeatGridView(SeatLayout.Rows, SeatLayout.Cols)

    let bookingPanel =
        new BookingPanel(customerCsvPath)

    let bookingHost =
        new Panel(
            Location = Point(898, 24),
            Size = Size(365, 650),
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Anchor = (AnchorStyles.Top ||| AnchorStyles.Bottom ||| AnchorStyles.Right)
        )

    // ---------------------------------------------------------
    // VIEW REFRESH
    // ---------------------------------------------------------

    let updateMovieDetails (movie: Movie option) =
        match movie with
        | None ->
            movieTitleDetail.Text <- "Select a movie"
            movieMetaDetail.Text <- ""
            movieDescriptionDetail.Text <- "Choose a film from the menu to see its details and showtimes."
            if not (isNull moviePoster.Image) then
                let oldImage = moviePoster.Image
                moviePoster.Image <- null
                oldImage.Dispose()
        | Some selected ->
            movieTitleDetail.Text <- selected.Title
            let ratingText = selected.Rating.ToString("0.0")
            movieMetaDetail.Text <- $"{selected.Genre}  |  {selected.DurationMinutes} min  |  Rating {ratingText}/10"
            movieDescriptionDetail.Text <- selected.Description
            if not (isNull moviePoster.Image) then
                let oldImage = moviePoster.Image
                moviePoster.Image <- null
                oldImage.Dispose()
            let imagePath = CsvCatalogStorage.resolveAssetPath selected.ImagePath
            if not (String.IsNullOrWhiteSpace selected.ImagePath) && File.Exists imagePath then
                try
                    use sourceImage = Image.FromFile(imagePath)
                    moviePoster.Image <- new Bitmap(sourceImage)
                with _ -> moviePoster.Image <- null

    let layoutContent () =
        let margin = 24
        let gap = 24
        let hostWidth = 365
        let availableWidth = contentPanel.ClientSize.Width
        let availableHeight = contentPanel.ClientSize.Height
        let panelHeight = max 740 (min 780 (availableHeight - margin * 2))

        if availableWidth < 1020 then
            let cardWidth = max 500 (availableWidth - margin * 2)
            seatCard.Location <- Point(margin, margin)
            seatCard.Size <- Size(cardWidth, panelHeight)
            movieTitleDetail.Size <- Size(max 220 (cardWidth - 180), 32)
            movieMetaDetail.Size <- Size(max 220 (cardWidth - 180), 26)
            movieDescriptionDetail.Size <- Size(max 220 (cardWidth - 180), 66)
            bookingHost.Location <- Point(margin, margin + panelHeight + gap)
            bookingHost.Size <- Size(cardWidth, panelHeight)
            bookingPanel.Location <- Point(max 0 ((cardWidth - 340) / 2), 0)
            seatGridView.Location <- Point(25, 260)
            seatGridView.Size <- Size(max 450 (cardWidth - 50), max 400 (panelHeight - 285))
            seatDivider.Size <- Size(max 100 (cardWidth - 55), 1)
            seatSubtitle.Size <- Size(max 250 (cardWidth - 56), 24)
        else
            let cardWidth = availableWidth - margin * 2 - gap - hostWidth
            seatCard.Location <- Point(margin, margin)
            seatCard.Size <- Size(cardWidth, panelHeight)
            movieTitleDetail.Size <- Size(max 220 (cardWidth - 180), 32)
            movieMetaDetail.Size <- Size(max 220 (cardWidth - 180), 26)
            movieDescriptionDetail.Size <- Size(max 220 (cardWidth - 180), 66)
            bookingHost.Location <- Point(margin + cardWidth + gap, margin)
            bookingHost.Size <- Size(hostWidth, panelHeight)
            bookingPanel.Location <- Point(max 0 ((hostWidth - 340) / 2), 0)
            seatGridView.Location <- Point(25, 260)
            seatGridView.Size <- Size(max 450 (cardWidth - 50), max 400 (panelHeight - 285))
            seatDivider.Size <- Size(max 100 (cardWidth - 55), 1)
            seatSubtitle.Size <- Size(max 250 (cardWidth - 56), 24)
        let scrollHeight =
            if availableWidth < 1020 then margin * 2 + panelHeight * 2 + gap
            else margin * 2 + panelHeight
        contentPanel.AutoScrollMinSize <- Size(0, scrollHeight)
    let refreshView () =
        let grid = Map.tryFind currentShowtime cinema |> Option.defaultValue (SeatLayout.createGrid ())

        seatGridView.Refresh(grid)

        let available = SeatLayout.countAvailable grid
        let reserved = SeatLayout.countReserved grid

        summaryLabel.Text <-
            let title = movies |> List.tryFind (fun movie -> movie.MovieId = currentMovieId) |> Option.map (fun movie -> movie.Title) |> Option.defaultValue "No movie"
            let startAt = showtimes |> List.tryFind (fun showtime -> showtime.Id = currentShowtime) |> Option.map (fun showtime -> showtime.StartsAt.ToString("ddd, dd MMM yyyy  h:mm tt")) |> Option.defaultValue "No showtime"
            $"{title} • {startAt}   A:{available}   R:{reserved}"

    // ---------------------------------------------------------
    // SHOWTIME EVENT
    // ---------------------------------------------------------

    let handleShowtimeChanged (showtime: string) =
        if Map.containsKey showtime cinema then
            currentShowtime <- showtime
            selectedSeats <- []

            seatGridView.ClearSelection()
            bookingPanel.SetSeats []
            bookingPanel.ShowMessage("", false)

            refreshView ()

    let selectMovie (movieId: string) =
        currentMovieId <- movieId
        let movie = movies |> List.tryFind (fun item -> item.MovieId = movieId)
        updateMovieDetails movie
        bookingPanel.SetMovieTitle(movie |> Option.map (fun item -> item.Title) |> Option.defaultValue "")
        let options =
            showtimes
            |> List.filter (fun showtime -> showtime.MovieId = movieId)
            |> List.map (fun showtime -> showtime.Id, showtime.StartsAt.ToString("ddd, dd MMM yyyy  h:mm tt"))
        bookingPanel.SetShowtimes options
        drawerPanel.Visible <- false
        layoutContent ()
        if List.isEmpty options then
            currentShowtime <- ""
            selectedSeats <- []
            seatGridView.ClearSelection()
            bookingPanel.SetSeats []
            bookingPanel.ShowMessage("There are no showtimes for this movie.", true)
            refreshView ()

    // ---------------------------------------------------------
    // SEAT SELECTION EVENT
    // ---------------------------------------------------------

    let handleSeatClicked (row: int, col: int) =
        let grid = Map.tryFind currentShowtime cinema |> Option.defaultValue (SeatLayout.createGrid ())

        if Booking.isAvailable grid row col then

            selectedSeats <-
                if List.contains (row, col) selectedSeats then
                    List.filter ((<>) (row, col)) selectedSeats
                else
                    selectedSeats @ [ row, col ]

            seatGridView.SelectSeats selectedSeats
            bookingPanel.SetSeats selectedSeats

            let labels =
                selectedSeats
                |> List.map (fun (r, c) -> SeatLayout.seatLabel r c)
                |> String.concat ", "

            if List.isEmpty selectedSeats then
                bookingPanel.ShowMessage("No seats selected.", false)
            else
                bookingPanel.ShowMessage(
                    $"{selectedSeats.Length} seat(s) selected: {labels}",
                    false
                )

        else
            bookingPanel.ShowMessage(
                $"Seat {SeatLayout.seatLabel row col} is already reserved.",
                true
            )

    // ---------------------------------------------------------
    // BOOKING EVENT
    // ---------------------------------------------------------

    let handleBookRequested (requests: MultiSeatBookingRequest) =
        match requests with
        | [] -> bookingPanel.ShowMessage("Select at least one seat.", true)
        | head :: _ ->
            match Map.tryFind head.ShowtimeId cinema with
            | None -> bookingPanel.ShowMessage("Selected showtime was not found.", true)
            | Some grid ->
                if requests |> List.exists (fun req ->
                    req.ShowtimeId <> head.ShowtimeId ||
                    req.CustomerId <> head.CustomerId ||
                    req.CustomerEmail <> head.CustomerEmail
                ) then
                    bookingPanel.ShowMessage("All seats must use the same customer and showtime.", true)
                else
                    let reserved = ResizeArray<int * int>()
                    let mutable reservationError : string option = None
                    for req in requests do
                        if reservationError.IsNone then
                            match Booking.reserveSeat grid req.Row req.Col with
                            | Ok () -> reserved.Add(req.Row, req.Col)
                            | Error InvalidSeat -> reservationError <- Some "Invalid seat position."
                            | Error AlreadyReserved ->
                                reservationError <- Some $"Seat {SeatLayout.seatLabel req.Row req.Col} is already reserved."

                    match reservationError with
                    | Some message ->
                        for row, col in reserved do Booking.releaseSeat grid row col
                        bookingPanel.ShowMessage(message, true)
                    | None ->
                        let bookingId = "BKG-" + Guid.NewGuid().ToString("N")
                        let booking : CinemaSeatReservation.Domain.Entities.Booking =
                            { Id = bookingId
                              ShowtimeId = head.ShowtimeId
                              CustomerId = head.CustomerId
                              BookedAt = DateTime.UtcNow }
                        let bookingSeats : CinemaSeatReservation.Domain.Entities.BookingSeat list =
                            requests
                            |> List.map (fun req ->
                                { BookingId = bookingId
                                  SeatId = SeatLayout.seatLabel req.Row req.Col })

                        match ticketService.GenerateTickets booking bookingSeats with
                        | Error error ->
                            for row, col in reserved do Booking.releaseSeat grid row col
                            bookingPanel.ShowMessage(error, true)
                        | Ok serviceTickets ->
                            let tickets : Types.Ticket list =
                                List.zip requests serviceTickets
                                |> List.map (fun (req, ticket) ->
                                    { Types.TicketId = ticket.TicketId
                                      BookingId = ticket.BookingId
                                      ShowtimeId = req.ShowtimeId
                                      Showtime = req.Showtime
                                      Row = req.Row
                                      Col = req.Col
                                      CustomerName = req.CustomerName
                                      BookedAt = ticket.IssuedAt })

                            match Storage.saveTickets storagePath tickets with
                            | Error error ->
                                for row, col in reserved do Booking.releaseSeat grid row col
                                bookingPanel.ShowMessage(error, true)
                            | Ok () ->
                                match CsvBookingStorage.saveBooking bookingCsvPath booking with
                                | Error error ->
                                    let ticketIds = tickets |> List.map (fun ticket -> ticket.TicketId) |> Set.ofList
                                    Storage.deleteTickets storagePath ticketIds |> ignore
                                    for row, col in reserved do Booking.releaseSeat grid row col
                                    bookingPanel.ShowMessage(error, true)
                                | Ok () ->
                                    existingIds <-
                                        tickets
                                        |> List.fold (fun ids ticket -> Set.add ticket.TicketId ids) existingIds
                                    selectedSeats <- []
                                    seatGridView.ClearSelection()
                                    if head.ShowtimeId = currentShowtime then refreshView ()
                                    bookingPanel.ClearInputs()
                                    let seats =
                                        requests
                                        |> List.map (fun req -> SeatLayout.seatLabel req.Row req.Col)
                                        |> String.concat ", "
                                    bookingPanel.ShowMessage(
                                        $"Successfully booked {seats}. Booking ID: {bookingId}", false)
                                    issueBooking tickets

    let showTextDialog title content =
        use dialog =
            new Form(
                Text = title,
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.Sizable,
                MinimumSize = Size(620, 380),
                ClientSize = Size(760, 500),
                BackColor = Color.White
            )
        let details =
            new TextBox(
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Both,
                WordWrap = false,
                Font = new Font("Consolas", 10.0f),
                Text = content
            )
        let closeButton =
            new Button(
                Text = "Close",
                Dock = DockStyle.Bottom,
                Height = 42,
                DialogResult = DialogResult.OK
            )
        dialog.Controls.Add(closeButton)
        dialog.Controls.Add(details)
        dialog.AcceptButton <- closeButton
        dialog.CancelButton <- closeButton
        dialog.ShowDialog(this) |> ignore

    let showCustomerInfo () =
        let email = bookingPanel.CustomerEmail
        if String.IsNullOrWhiteSpace email then
            bookingPanel.FocusCustomerInfo()
            MessageBox.Show(this, "Enter the customer's email in the booking panel first.", "Customer details") |> ignore
        else
            match CsvCustomerStorage.findByEmail customerCsvPath email with
            | Some customer ->
                showTextDialog "Customer details"
                    $"Customer ID: {customer.Id}{Environment.NewLine}Name: {customer.Name}{Environment.NewLine}Email: {customer.Email}"
            | None ->
                let name = bookingPanel.CustomerName
                let nameLine = if String.IsNullOrWhiteSpace name then "Name has not been saved yet." else $"Name: {name}"
                showTextDialog "Customer details" $"{nameLine}{Environment.NewLine}Email: {email}{Environment.NewLine}This profile will be saved with the first booking."

    let findCustomerForHistory () =
        let email = bookingPanel.CustomerEmail
        if String.IsNullOrWhiteSpace email then
            MessageBox.Show(this, "Enter your email in the booking panel first.", "Email required") |> ignore
            None
        else
            match CsvCustomerStorage.findByEmail customerCsvPath email with
            | Some customer -> Some customer
            | None ->
                MessageBox.Show(this, "No customer was found for that email.", "Customer not found") |> ignore
                None

    let showCustomerBookings () =
        match findCustomerForHistory () with
        | None -> ()
        | Some customer ->
            let bookings = CsvBookingStorage.getByCustomerId bookingCsvPath customer.Id
            let tickets = Storage.loadTickets storagePath
            let details =
                if List.isEmpty bookings then
                    $"No bookings were found for {customer.Email}."
                else
                    bookings
                    |> List.map (fun booking ->
                        let seats =
                            tickets
                            |> List.filter (fun ticket -> ticket.BookingId = booking.Id)
                            |> List.map (fun ticket -> SeatLayout.seatLabel ticket.Row ticket.Col)
                            |> String.concat ", "
                        let seatsText = if String.IsNullOrWhiteSpace seats then "(ticket details unavailable)" else seats
                        let showtimeText =
                            showtimes
                            |> List.tryFind (fun showtime -> showtime.Id = booking.ShowtimeId)
                            |> Option.map (fun showtime ->
                                let title = movies |> List.tryFind (fun movie -> movie.MovieId = showtime.MovieId) |> Option.map (fun movie -> movie.Title) |> Option.defaultValue "Movie"
                                let dateText = showtime.StartsAt.ToString("ddd, dd MMM yyyy  h:mm tt")
                                $"{title} - {dateText}")
                            |> Option.defaultValue booking.ShowtimeId
                        String.Join(Environment.NewLine,
                            [| $"Booking ID: {booking.Id}"
                               $"Customer: {customer.Name}"
                               $"Showtime: {showtimeText}"
                               $"Booked at: {booking.BookedAt.ToLocalTime()}"
                               $"Seats: {seatsText}"
                               "" |])
                    )
                    |> String.concat Environment.NewLine
            showTextDialog $"Bookings for {customer.Email}" details

    let showCustomerTickets () =
        match findCustomerForHistory () with
        | None -> ()
        | Some customer ->
            let bookingIds =
                CsvBookingStorage.getByCustomerId bookingCsvPath customer.Id
                |> List.map (fun booking -> booking.Id)
                |> Set.ofList
            let tickets =
                Storage.loadTickets storagePath
                |> List.filter (fun ticket -> Set.contains ticket.BookingId bookingIds)
            let details =
                if List.isEmpty tickets then
                    $"No tickets were found for {customer.Email}."
                else
                    tickets
                    |> List.map (fun ticket ->
                        String.Join(Environment.NewLine,
                            [| $"Ticket ID: {ticket.TicketId}"
                               $"Booking ID: {ticket.BookingId}"
                               $"Showtime: {ticket.Showtime}"
                               $"Seat: {SeatLayout.seatLabel ticket.Row ticket.Col}"
                               // Customer names are profile data keyed by email. Show the
                               // current name so older tickets reflect profile updates.
                               $"Customer: {customer.Name}"
                               $"Issued at: {ticket.BookedAt.ToLocalTime()}"
                               "" |])
                    )
                    |> String.concat Environment.NewLine
            showTextDialog $"Tickets for {customer.Email}" details
    // ---------------------------------------------------------
    // FORM INITIALIZATION
    // ---------------------------------------------------------

    do
        Storage.restoreReservations cinema loadedTickets

        this.Text <- "Cinema Seat Reservation System"
        this.StartPosition <- FormStartPosition.CenterScreen
        this.FormBorderStyle <- FormBorderStyle.Sizable
        this.MinimumSize <- Size(760, 620)
        this.ClientSize <- Size(1320, 820)
        this.BackColor <- background
        this.Font <- new Font("Segoe UI", 9.0f)
        this.AutoScaleMode <- AutoScaleMode.Font

        headerPanel.Controls.Add(titleLabel)
        headerPanel.Controls.Add(subtitleLabel)
        headerPanel.Controls.Add(summaryLabel)
        headerPanel.Controls.Add(menuButton)

        let drawerHeading =
            new Label(
                Text = "CINEMA MENU",
                Location = Point(16, 18),
                Size = Size(218, 30),
                Font = new Font("Segoe UI", 13.0f, FontStyle.Bold),
                ForeColor = Color.White
            )
        movieNavigation.Location <- Point(12, 252)
        movieNavigation.Size <- Size(226, max 120 (drawerPanel.ClientSize.Height - 268))
        drawerPanel.Controls.AddRange(
            [| movieNavigation :> Control
               bookingsButton :> Control
               ticketsButton :> Control
               customerInfoButton :> Control
               showMoviesButton :> Control
               drawerHeading :> Control |]
        )

        for movie in movies do
            let movieButton =
                new Button(
                    Text = movie.Title,
                    Size = Size(208, 48),
                    TextAlign = ContentAlignment.MiddleLeft,
                    BackColor = Color.FromArgb(34, 49, 76),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 9.0f, FontStyle.Bold),
                    Cursor = Cursors.Hand,
                    Margin = Padding(2, 4, 2, 4)
                )
            movieButton.Click.Add(fun _ -> selectMovie movie.MovieId)
            movieNavigation.Controls.Add(movieButton)

        seatGridView.Anchor <-
            AnchorStyles.Top ||| AnchorStyles.Bottom ||| AnchorStyles.Left ||| AnchorStyles.Right

        seatCard.Controls.Add(seatTitle)
        seatCard.Controls.Add(seatSubtitle)
        seatCard.Controls.Add(moviePoster)
        seatCard.Controls.Add(movieTitleDetail)
        seatCard.Controls.Add(movieMetaDetail)
        seatCard.Controls.Add(movieDescriptionDetail)
        seatCard.Controls.Add(seatDivider)
        seatCard.Controls.Add(seatGridView)

        bookingPanel.Location <- Point(0, 0)
        bookingPanel.Size <- Size(340, 650)
        bookingPanel.Anchor <- AnchorStyles.Top ||| AnchorStyles.Left

        bookingHost.Controls.Add(bookingPanel)

        // Keep the content cards at fixed virtual coordinates so AutoScroll can expose them.
        seatCard.Anchor <- AnchorStyles.Top ||| AnchorStyles.Left
        bookingHost.Anchor <- AnchorStyles.Top ||| AnchorStyles.Left

        contentPanel.Controls.Add(seatCard)
        contentPanel.Controls.Add(bookingHost)

        bookingPanel.ShowtimeChanged.Add(handleShowtimeChanged)
        seatGridView.SeatClicked.Add(handleSeatClicked)
        bookingPanel.BookSeatsRequested.Add(handleBookRequested)
        bookingsButton.Click.Add(fun _ ->
            drawerPanel.Visible <- false
            layoutContent ()
            showCustomerBookings ())
        ticketsButton.Click.Add(fun _ ->
            drawerPanel.Visible <- false
            layoutContent ()
            showCustomerTickets ())
        showMoviesButton.Click.Add(fun _ ->
            movieNavigation.Visible <- not movieNavigation.Visible
            showMoviesButton.Text <- if movieNavigation.Visible then "HIDE MOVIES" else "SHOW MOVIES")
        customerInfoButton.Click.Add(fun _ ->
            drawerPanel.Visible <- false
            layoutContent ()
            showCustomerInfo ())
        menuButton.Click.Add(fun _ ->
            drawerPanel.Visible <- not drawerPanel.Visible
            layoutContent ())
        drawerPanel.Resize.Add(fun _ ->
            movieNavigation.Size <- Size(max 200 (drawerPanel.ClientSize.Width - 24), max 120 (drawerPanel.ClientSize.Height - 268)))
        if not (List.isEmpty movies) then selectMovie currentMovieId
        contentPanel.Resize.Add(fun _ -> layoutContent ())
        this.Resize.Add(fun _ -> layoutHeader ())

        this.Controls.Add(contentPanel)
        this.Controls.Add(drawerPanel)
        this.Controls.Add(headerPanel)
        layoutHeader ()
        layoutContent ()

        refreshView ()

    new() =
        new MainForm(
            ignore,
            Storage.DefaultPath,
            onBookingIssued = TicketDialog.showMany
        )

    member _.SeatGrid = seatGridView
    member _.BookingInputPanel = bookingPanel
    member _.SummaryText = summaryLabel.Text

module MainForm =

    let buildMainForm () : Form =
        new MainForm() :> Form
