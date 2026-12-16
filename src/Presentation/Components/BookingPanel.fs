module BookingPanel

open System
open System.Drawing
open System.Drawing.Drawing2D
open System.Windows.Forms
open Types
open System.Net.Mail
open CinemaSeatReservation.Application.Services.Interfaces

type private ShowtimeChoice =
    { Id: string; Label: string }
    override this.ToString() = this.Label

type BookingPanel(customerService: ICustomerService) as this =
    inherit Panel()

    // ── Events ────────────────────────────────────────────────
    let bookRequestedEvent     = Event<BookingRequest>()
    let bookSeatsRequestedEvent = Event<MultiSeatBookingRequest>()
    let showtimeChangedEvent   = Event<string>()
    let mutable selectedSeats  : (int * int) list = []

    // ── Palette ───────────────────────────────────────────────
    let navy       = Color.FromArgb( 15,  23,  42)
    let navyMid    = Color.FromArgb( 24,  38,  66)
    let blue       = Color.FromArgb( 56, 112, 230)
    let blueHov    = Color.FromArgb( 37,  88, 195)
    let blueLight  = Color.FromArgb(235, 242, 255)
    let mutedFg    = Color.FromArgb(100, 116, 139)
    let darkFg     = Color.FromArgb( 30,  41,  59)
    let border     = Color.FromArgb(214, 224, 240)
    let inputBg    = Color.FromArgb(248, 250, 253)
    let pageBg     = Color.FromArgb(246, 248, 252)
    let successBg  = Color.FromArgb(240, 253, 244)
    let successFg  = Color.FromArgb( 21, 128,  61)
    let errorBg    = Color.FromArgb(255, 241, 242)
    let errorFg    = Color.FromArgb(185,  28,  28)

    // layout constants
    let padX   = 16
    let innerW = 308          // 340 - 2*16

    // ── Helpers ───────────────────────────────────────────────
    let inputBorder      = Color.FromArgb(203, 213, 230)
    let inputBorderFocus = blue

    // premium rounded field: bordered wrapper + clean borderless TextBox
    let input (placeholder: string) x y w =
        let wrap =
            new Panel(
                Location  = Point(x, y),
                Size      = Size(w, 40),
                BackColor = Color.White,
                Cursor    = Cursors.IBeam
            )
        wrap.Paint.Add(fun e ->
            e.Graphics.SmoothingMode <- SmoothingMode.AntiAlias
            let rc = RectangleF(0.5f, 0.5f, float32 (wrap.Width - 1), float32 (wrap.Height - 1))
            use path = new GraphicsPath()
            let d = 16.0f
            path.AddArc(rc.X,           rc.Y,            d, d, 180.0f, 90.0f)
            path.AddArc(rc.Right - d,   rc.Y,            d, d, 270.0f, 90.0f)
            path.AddArc(rc.Right - d,   rc.Bottom - d,   d, d,   0.0f, 90.0f)
            path.AddArc(rc.X,           rc.Bottom - d,   d, d,  90.0f, 90.0f)
            path.CloseFigure()
            let penColor = if wrap.ContainsFocus then inputBorderFocus else inputBorder
            use pen = new Pen(penColor, if wrap.ContainsFocus then 1.6f else 1.1f)
            e.Graphics.DrawPath(pen, path)
        )
        let tb =
            new TextBox(
                Location        = Point(12, 8),
                Size            = Size(max 10 (w - 24), 24),
                BorderStyle     = BorderStyle.None,
                BackColor       = Color.White,
                Font            = new Font("Segoe UI", 10.0f),
                PlaceholderText = placeholder
            )
        let refocus () = tb.Focus() |> ignore
        wrap.Click.Add(fun _ -> refocus ())
        tb.GotFocus.Add(fun _ -> wrap.Invalidate())
        tb.LostFocus.Add(fun _ -> wrap.Invalidate())
        wrap.Controls.Add tb
        wrap, tb

    let hairline y =
        new Panel(Location = Point(0, y), Size = Size(340, 1), BackColor = border)

    // numbered section header: "1 · SHOWTIME"
    let sectionHeader step text y =
        let host =
            new Panel(
                Location  = Point(padX, y),
                Size      = Size(innerW, 18),
                BackColor = Color.Transparent
            )
        let bar =
            new Panel(
                Location  = Point(0, 5),
                Size      = Size(3, 9),
                BackColor = blue
            )
        let num =
            new Label(
                Text      = step,
                Location  = Point(9, 0),
                Size      = Size(18, 18),
                Font      = new Font("Segoe UI", 7.5f, FontStyle.Bold),
                ForeColor = blue,
                TextAlign = ContentAlignment.MiddleLeft
            )
        let cap =
            new Label(
                Text      = text,
                Location  = Point(28, 0),
                Size      = Size(innerW - 28, 18),
                Font      = new Font("Segoe UI", 7.0f, FontStyle.Bold),
                ForeColor = mutedFg,
                TextAlign = ContentAlignment.MiddleLeft
            )
        host.Controls.AddRange([| bar :> Control; num :> Control; cap :> Control |])
        host :> Control

    // ── Header ────────────────────────────────────────────────
    let headerPanel =
        new Panel(Location = Point(0, 0), Size = Size(340, 78), BackColor = navy)

    let headerAccent =
        new Panel(Location = Point(0, 0), Size = Size(340, 3), BackColor = blue)

    let headerTitle =
        new Label(
            Text      = "Booking Details",
            Location  = Point(22, 14),
            Size      = Size(296, 28),
            Font      = new Font("Segoe UI", 13.5f, FontStyle.Bold),
            ForeColor = Color.White,
            TextAlign = ContentAlignment.MiddleLeft
        )

    let headerSub =
        new Label(
            Text      = "Complete the form to confirm your seat",
            Location  = Point(23, 46),
            Size      = Size(296, 20),
            Font      = new Font("Segoe UI", 8.5f),
            ForeColor = Color.FromArgb(148, 174, 220),
            TextAlign = ContentAlignment.MiddleLeft
        )

    // ── 1 · Showtime ──────────────────────────────────────────
    let showtimeCombo =
        new ComboBox(
            Location      = Point(padX, 110),
            Size          = Size(innerW, 38),
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font          = new Font("Segoe UI", 10.0f),
            BackColor     = inputBg,
            FlatStyle     = FlatStyle.Flat
        )
    let div1 = hairline 160

    // ── 2 · Customer ──────────────────────────────────────────
    let nameWrap,  nameInput  = input "Full name"      padX 192 innerW
    let emailWrap, emailInput = input "Email address"  padX 238 innerW
    let div2 = hairline 292

    // ── 3 · Seat position ─────────────────────────────────────
    let rowColHost =
        new Panel(Location = Point(padX, 322), Size = Size(innerW, 40), BackColor = Color.Transparent)

    let rowCaption  =
        new Label(Text = "Row", Location = Point(0, 0), Size = Size(40, 40),
                  Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                  ForeColor = mutedFg, TextAlign = ContentAlignment.MiddleLeft)
    let rowWrap,   rowInput  = input "—"  46  0 92
    let colCaption  =
        new Label(Text = "Col", Location = Point(150, 0), Size = Size(34, 40),
                  Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                  ForeColor = mutedFg, TextAlign = ContentAlignment.MiddleLeft)
    let colWrap,   colInput  = input "—"  190 0 118

    // ── Row / column dropdown pickers (available seats only) ──
    let mutable availableRows : string list = []
    let mutable availableCols : string list = []

    let rowMenu = new ContextMenuStrip()
    let colMenu = new ContextMenuStrip()

    let rebuildMenu (menu: ContextMenuStrip) (items: string list) (apply: string -> unit) =
        menu.Items.Clear() |> ignore
        if List.isEmpty items then
            let it = new ToolStripMenuItem("No seats available")
            it.Enabled <- false
            menu.Items.Add(it) |> ignore
        else
            for label in items do
                let it = new ToolStripMenuItem(label)
                it.Click.Add(fun _ -> apply label)
                menu.Items.Add(it) |> ignore

    let addDropdownArrow (wrap: Panel) (menu: ContextMenuStrip) (w: int) =
        let arrow =
            new Panel(
                Location  = Point(w - 26, 0),
                Size      = Size(22, 40),
                BackColor = Color.Transparent,
                Cursor    = Cursors.Hand
            )
        arrow.Paint.Add(fun e ->
            e.Graphics.SmoothingMode <- SmoothingMode.AntiAlias
            use pen = new Pen(mutedFg, 1.5f)
            pen.StartCap <- LineCap.Round
            pen.EndCap   <- LineCap.Round
            let cx = float32 (arrow.Width / 2)
            e.Graphics.DrawLine(pen, cx - 4.0f, 15.0f, cx, 21.0f)
            e.Graphics.DrawLine(pen, cx, 21.0f, cx + 4.0f, 15.0f))
        let openMenu () = menu.Show(wrap, Point(0, wrap.Height))
        arrow.Click.Add(fun _ -> openMenu ())
        wrap.Click.Add(fun _ -> openMenu ())
        wrap.Controls.Add arrow
        arrow

    do addDropdownArrow rowWrap rowMenu 92 |> ignore
    do addDropdownArrow colWrap colMenu 118 |> ignore

    do
        rowInput.ReadOnly <- true
        colInput.ReadOnly <- true
        rowInput.BackColor <- Color.White
        colInput.BackColor <- Color.White
        rowInput.Size <- Size(46, 24)
        colInput.Size <- Size(64, 24)
        rebuildMenu rowMenu availableRows (fun s -> rowInput.Text <- s)
        rebuildMenu colMenu availableCols (fun s -> colInput.Text <- s)

    let div3 = hairline 374

    // ── 4 · Selected seats (chips) ────────────────────────────
    let chipsFlow =
        new FlowLayoutPanel(
            Location      = Point(padX, 402),
            Size          = Size(innerW, 64),
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents  = true,
            AutoScroll    = false,
            BackColor     = pageBg
        )

    let chipsEmpty =
        new Label(
            Text      = "No seats selected — click seats on the left",
            Location  = Point(0, 0),
            AutoSize  = true,
            Font      = new Font("Segoe UI", 8.5f),
            ForeColor = mutedFg
        )
    do chipsFlow.Controls.Add(chipsEmpty) |> ignore

    let makeSeatChip (label: string) =
        let chip =
            new Panel(
                Size      = Size(36, 26),
                BackColor = blueLight,
                Margin    = Padding(0, 0, 5, 5),
                Cursor    = Cursors.Hand
            )
        chip.Paint.Add(fun e ->
            e.Graphics.SmoothingMode <- SmoothingMode.AntiAlias
            let rc = RectangleF(0.5f, 0.5f, float32 (chip.Width - 1), float32 (chip.Height - 1))
            use path = new GraphicsPath()
            let d = 12.0f
            path.AddArc(rc.X,         rc.Y,          d, d, 180.0f, 90.0f)
            path.AddArc(rc.Right - d, rc.Y,          d, d, 270.0f, 90.0f)
            path.AddArc(rc.Right - d, rc.Bottom - d, d, d,   0.0f, 90.0f)
            path.AddArc(rc.X,         rc.Bottom - d, d, d,  90.0f, 90.0f)
            path.CloseFigure()
            use pen = new Pen(Color.FromArgb(180, 205, 240), 1.0f)
            e.Graphics.DrawPath(pen, path)
        )
        let t =
            new Label(
                Text      = label,
                Dock      = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font      = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = blue
            )
        chip.Controls.Add t
        chip :> Control

    // ── Message bar ───────────────────────────────────────────
    let msgBar =
        new Panel(
            Location  = Point(0, 472),
            Size      = Size(340, 0),
            BackColor = Color.Transparent,
            Visible   = false
        )

    let msgLabel =
        new Label(
            Location  = Point(18, 0),
            Size      = Size(304, 0),
            Font      = new Font("Segoe UI", 9.0f),
            ForeColor = mutedFg,
            TextAlign = ContentAlignment.MiddleLeft
        )

    // ── Confirm button ────────────────────────────────────────
    let confirmBtn =
        new Button(
            Text      = "CONFIRM BOOKING",
            Location  = Point(padX, 490),
            Size      = Size(innerW, 44),
            BackColor = blue,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font      = new Font("Segoe UI", 10.0f, FontStyle.Bold),
            Cursor    = Cursors.Hand
        )

    // ── Internal logic (unchanged) ────────────────────────────
    let showMessage (message: string) (isError: bool) =
        if String.IsNullOrWhiteSpace message then
            msgBar.Visible  <- false
            msgBar.Height   <- 0
            msgLabel.Text   <- ""
            confirmBtn.Location <- Point(padX, 490)
        else
            msgLabel.ForeColor <- if isError then errorFg else successFg
            msgBar.BackColor   <- if isError then errorBg else successBg
            msgLabel.Text      <- message
            msgBar.Height      <- 44
            msgBar.Visible     <- true
            msgLabel.Size      <- Size(304, 44)
            confirmBtn.Location <- Point(padX, 528)

    let updateSelDisplay () =
        for c in chipsFlow.Controls |> Seq.cast<Control> |> Seq.toList do
            if not (obj.ReferenceEquals(c, chipsEmpty)) then c.Dispose()
        chipsFlow.Controls.Clear()
        if List.isEmpty selectedSeats then
            chipsFlow.Controls.Add chipsEmpty
        else
            for (r, c) in selectedSeats do
                chipsFlow.Controls.Add(makeSeatChip (SeatLayout.seatLabel r c))

    let validateAndSubmit () =
        let selShowtime =
            match showtimeCombo.SelectedItem with
            | :? ShowtimeChoice as s -> s.Label
            | _ -> ""
        let selShowtimeId =
            match showtimeCombo.SelectedItem with
            | :? ShowtimeChoice as s -> s.Id
            | _ -> ""

        if String.IsNullOrWhiteSpace selShowtime then
            showMessage "Please select a showtime." true
        else
            let rowText = rowInput.Text.Trim().ToUpperInvariant()
            let rowIdx =
                if rowText.Length = 1 then
                    let code = int rowText.[0]
                    let baseCode = int 'A'
                    if code >= baseCode && code < baseCode + SeatLayout.Rows
                    then Some (code - baseCode) else None
                else None
            match rowIdx with
            | None ->
                let lastRow = char (int 'A' + SeatLayout.Rows - 1)
                showMessage $"Row must be a letter from A to {lastRow}." true
            | Some row ->
                match Int32.TryParse(colInput.Text.Trim() : string) with
                | false, _ ->
                    showMessage $"Column must be a number between 1 and {SeatLayout.Cols}." true
                | true, col when col < 1 || col > SeatLayout.Cols ->
                    showMessage $"Column must be between 1 and {SeatLayout.Cols}." true
                | true, col ->
                    let customerName  = nameInput.Text.Trim()
                    let customerEmail = emailInput.Text.Trim()
                    if String.IsNullOrWhiteSpace customerName then
                        showMessage "Customer name cannot be empty." true
                    elif String.IsNullOrWhiteSpace customerEmail then
                        showMessage "Customer email cannot be empty." true
                    else
                        let validEmail =
                            try
                                let p = MailAddress(customerEmail)
                                String.Equals(p.Address, customerEmail,
                                              StringComparison.OrdinalIgnoreCase)
                            with _ -> false
                        if not validEmail then
                            showMessage "Enter a valid email address." true
                        else
                            match customerService.GetOrCreate customerName customerEmail with
                            | Error err -> showMessage err true
                            | Ok customer ->
                                let baseReq =
                                    { ShowtimeId   = selShowtimeId
                                      Showtime     = selShowtime
                                      Row          = row
                                      Col          = col - 1
                                      CustomerId   = customer.Id
                                      CustomerName = customer.Name
                                      CustomerEmail = customer.Email }
                                let requests =
                                    if List.isEmpty selectedSeats then [ baseReq ]
                                    else selectedSeats |> List.map (fun (r, c) -> { baseReq with Row = r; Col = c })
                                showMessage $"Customer ID: {customer.Id}. Confirming booking..." false
                                bookSeatsRequestedEvent.Trigger requests
                                if requests.Length = 1 then bookRequestedEvent.Trigger requests.Head

    // ── Construction ──────────────────────────────────────────
    do
        this.BackColor   <- pageBg
        this.BorderStyle <- BorderStyle.None
        this.Size        <- Size(340, 560)

        headerPanel.Controls.AddRange(
            [| headerAccent :> Control; headerTitle :> Control; headerSub :> Control |]
        )

        rowColHost.Controls.AddRange(
            [| rowCaption :> Control; rowWrap :> Control
               colCaption :> Control; colWrap :> Control |]
        )

        msgBar.Controls.Add msgLabel

        confirmBtn.FlatAppearance.BorderSize           <- 0
        confirmBtn.FlatAppearance.MouseOverBackColor   <- blueHov

        confirmBtn.Paint.Add(fun e ->
            e.Graphics.SmoothingMode <- SmoothingMode.AntiAlias
            use br = new SolidBrush(confirmBtn.BackColor)
            use path = new GraphicsPath()
            let r = 7
            let rc = confirmBtn.ClientRectangle
            path.AddArc(rc.X,          rc.Y,           r*2, r*2, 180.0f, 90.0f)
            path.AddArc(rc.Right-r*2,  rc.Y,           r*2, r*2, 270.0f, 90.0f)
            path.AddArc(rc.Right-r*2,  rc.Bottom-r*2,  r*2, r*2,   0.0f, 90.0f)
            path.AddArc(rc.X,          rc.Bottom-r*2,  r*2, r*2,  90.0f, 90.0f)
            path.CloseFigure()
            e.Graphics.FillPath(br, path)
            use sf = new StringFormat(Alignment = StringAlignment.Center,
                                      LineAlignment = StringAlignment.Center)
            use font = new Font("Segoe UI", 10.0f, FontStyle.Bold)
            use fg   = new SolidBrush(Color.White)
            e.Graphics.DrawString(confirmBtn.Text, font, fg,
                RectangleF(0.0f, 0.0f, float32 rc.Width, float32 rc.Height), sf)
        )

        showtimeCombo.SelectedIndexChanged.Add(fun _ ->
            match showtimeCombo.SelectedItem with
            | :? ShowtimeChoice as s -> showtimeChangedEvent.Trigger s.Id
            | _ -> ()
        )

        confirmBtn.Click.Add(fun _ -> validateAndSubmit ())

        this.Controls.AddRange(
            [| headerPanel      :> Control
               sectionHeader "1" "SHOWTIME"        90
               showtimeCombo    :> Control
               div1             :> Control
               sectionHeader "2" "CUSTOMER"       172
               nameWrap        :> Control
               emailWrap       :> Control
               div2             :> Control
               sectionHeader "3" "SEAT POSITION"  304
               rowColHost       :> Control
               div3             :> Control
               sectionHeader "4" "SELECTED SEATS" 386
               chipsFlow        :> Control
               msgBar           :> Control
               confirmBtn       :> Control |]
        )

    // ── Public API (all original members preserved) ───────────
    member _.CustomerEmail = emailInput.Text.Trim()
    member _.CustomerName  = nameInput.Text.Trim()

    member _.FocusCustomerInfo() = nameInput.Focus() |> ignore

    member _.SetShowtimes(showtimes: (string * string) list) =
        showtimeCombo.BeginUpdate()
        showtimeCombo.Items.Clear()
        for id, label in showtimes do
            showtimeCombo.Items.Add({ Id = id; Label = label } :> obj) |> ignore
        showtimeCombo.EndUpdate()
        if showtimeCombo.Items.Count > 0 then showtimeCombo.SelectedIndex <- 0

    member _.SetAvailableSeats(grid: SeatGrid) =
        let rowHasSeat r =
            r < Array2D.length1 grid &&
            [ for c in 0 .. min (SeatLayout.Cols - 1) (Array2D.length2 grid - 1) ->
                grid.[r, c] = Available ]
            |> List.exists id
        let colHasSeat c =
            c < Array2D.length2 grid &&
            [ for r in 0 .. min (SeatLayout.Rows - 1) (Array2D.length1 grid - 1) ->
                grid.[r, c] = Available ]
            |> List.exists id
        availableRows <-
            [ for r in 0 .. SeatLayout.Rows - 1 do
                if rowHasSeat r then yield string (char (int 'A' + r)) ]
        availableCols <-
            [ for c in 0 .. SeatLayout.Cols - 1 do
                if colHasSeat c then yield string (c + 1) ]
        rebuildMenu rowMenu availableRows (fun s -> rowInput.Text <- s)
        rebuildMenu colMenu availableCols (fun s -> colInput.Text <- s)

    member _.SetMovieTitle(title: string) =
        headerSub.Text <-
            if String.IsNullOrWhiteSpace title then "Complete the form to confirm your seat"
            else $"Booking for  {title}"

    [<CLIEvent>]
    member _.BookRequested : IEvent<BookingRequest> = bookRequestedEvent.Publish

    [<CLIEvent>]
    member _.BookSeatsRequested : IEvent<MultiSeatBookingRequest> = bookSeatsRequestedEvent.Publish

    [<CLIEvent>]
    member _.ShowtimeChanged : IEvent<string> = showtimeChangedEvent.Publish

    member _.ShowMessage(text: string, isError: bool) = showMessage text isError

    member _.ClearInputs() =
        selectedSeats  <- []
        rowInput.Text  <- ""
        colInput.Text  <- ""
        nameInput.Text <- ""
        updateSelDisplay ()

    member _.SetSeat(row: int, col: int) =
        if row >= 0 && row < SeatLayout.Rows && col >= 0 && col < SeatLayout.Cols then
            rowInput.Text <- string (char (int 'A' + row))
            colInput.Text <- string (col + 1)

    member _.SetSeats(seats: (int * int) list) =
        selectedSeats <- seats |> List.distinct
        match List.tryLast selectedSeats with
        | Some (r, c) ->
            rowInput.Text <- string (char (int 'A' + r))
            colInput.Text <- string (c + 1)
        | None ->
            rowInput.Text <- ""
            colInput.Text <- ""
        updateSelDisplay ()
