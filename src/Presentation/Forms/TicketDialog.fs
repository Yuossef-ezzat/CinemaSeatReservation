
module TicketDialog

open System
open System.Drawing
open System.Drawing.Drawing2D
open System.Windows.Forms
open Types

// ── Palette ───────────────────────────────────────────────────
let private navy      = Color.FromArgb( 15,  23,  42)
let private blue      = Color.FromArgb( 56, 112, 230)
let private blueLight = Color.FromArgb(235, 242, 255)
let private mutedFg   = Color.FromArgb(100, 116, 139)
let private darkFg    = Color.FromArgb( 15,  23,  42)
let private pageBg    = Color.FromArgb(246, 248, 252)
let private cardBg    = Color.White
let private successGreen = Color.FromArgb( 34, 197, 118)

// ── Shared label factory ──────────────────────────────────────
let private lbl text (pt: Point) (sz: Size) fsize color bold =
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

// ── Single ticket card ────────────────────────────────────────
let private createTicketCard (width: int) (ticket: TicketDto) =
    let cardH = 158

    let card =
        new Panel(
            Size        = Size(width, cardH),
            BackColor   = cardBg,
            BorderStyle = BorderStyle.None,
            Margin      = Padding(0, 0, 0, 14)
        )

    // left accent bar — gradient green→blue
    let accentW = 5
    let accent  = new Panel(Location = Point(0, 0), Size = Size(accentW, cardH), BackColor = Color.Transparent)
    accent.Paint.Add(fun e ->
        e.Graphics.SmoothingMode <- SmoothingMode.AntiAlias
        use br = new LinearGradientBrush(
                        accent.ClientRectangle,
                        successGreen,
                        blue,
                        LinearGradientMode.Vertical)
        e.Graphics.FillRectangle(br, accent.ClientRectangle)
    )

    // subtle card border
    card.Paint.Add(fun e ->
        use pen = new Pen(Color.FromArgb(220, 228, 242), 1.0f)
        e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1)
    )

    // ticket id row
    let ticketId =
        lbl $"E-TICKET  ·  {ticket.TicketId}"
            (Point(accentW + 18, 14)) (Size(width - 148, 22)) 8.5f blue true

    // booking id
    let bookingId =
        lbl $"BOOKING  {ticket.BookingId}"
            (Point(accentW + 18, 42)) (Size(width - 148, 20)) 8.0f mutedFg false

    // thin rule between ids and customer block
    let rule =
        new Panel(
            Location  = Point(accentW + 18, 68),
            Size      = Size(width - accentW - 148, 1),
            BackColor = Color.FromArgb(230, 236, 248)
        )

    // customer name
    let customerName =
        lbl ticket.CustomerName
            (Point(accentW + 18, 76)) (Size(width - 148, 26)) 11.5f darkFg true

    // showtime
    let showtime =
        lbl $"SHOWTIME  {ticket.Showtime}"
            (Point(accentW + 18, 106)) (Size(width - 148, 20)) 8.5f mutedFg false

    // issued at
    let issuedAt =
        lbl (ticket.BookedAt.ToLocalTime().ToString("dd MMM yyyy  ·  h:mm tt"))
            (Point(accentW + 18, 130)) (Size(width - 148, 18)) 7.5f mutedFg false

    // ── Seat tile (right side) ──
    let tileW = 90
    let tileH = 100
    let tileX = width - tileW - 16
    let tileY = (cardH - tileH) / 2

    let seatTile =
        new Panel(
            Location  = Point(tileX, tileY),
            Size      = Size(tileW, tileH),
            BackColor = Color.Transparent
        )

    // rounded tile background via Paint
    seatTile.Paint.Add(fun e ->
        e.Graphics.SmoothingMode <- SmoothingMode.AntiAlias
        use br   = new SolidBrush(blueLight)
        use path = new GraphicsPath()
        let r  = 10
        let rc = seatTile.ClientRectangle
        path.AddArc(rc.X,         rc.Y,          r*2, r*2, 180.0f, 90.0f)
        path.AddArc(rc.Right-r*2, rc.Y,          r*2, r*2, 270.0f, 90.0f)
        path.AddArc(rc.Right-r*2, rc.Bottom-r*2, r*2, r*2,   0.0f, 90.0f)
        path.AddArc(rc.X,         rc.Bottom-r*2, r*2, r*2,  90.0f, 90.0f)
        path.CloseFigure()
        e.Graphics.FillPath(br, path)
    )

    let seatCaption =
        lbl "SEAT" (Point(0, 14)) (Size(tileW, 18)) 7.0f mutedFg true
    seatCaption.TextAlign <- ContentAlignment.MiddleCenter

    let seatNumber =
        lbl (SeatLayout.seatLabel ticket.Row ticket.Col)
            (Point(0, 34)) (Size(tileW, 44)) 20.0f blue true
    seatNumber.TextAlign <- ContentAlignment.MiddleCenter

    seatTile.Controls.AddRange([| seatCaption :> Control; seatNumber :> Control |])

    card.Controls.AddRange(
        [| accent       :> Control
           ticketId     :> Control
           bookingId    :> Control
           rule         :> Control
           customerName :> Control
           showtime     :> Control
           issuedAt     :> Control
           seatTile     :> Control |]
    )
    card

// ── Dialog ────────────────────────────────────────────────────
let showMany (tickets: TicketDto list) : unit =
    if List.isEmpty tickets then () else

    let winH = min 800 (max 440 (200 + tickets.Length * 180))

    use dialog =
        new Form(
            Text            = "Booking confirmed",
            StartPosition   = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.Sizable,
            MaximizeBox     = false,
            MinimizeBox     = false,
            MinimumSize     = Size(560, 420),
            ClientSize      = Size(740, winH),
            BackColor       = pageBg,
            Font            = new Font("Segoe UI", 9.0f)
        )

    // ── Header ──
    let header = new Panel(Dock = DockStyle.Top, Height = 92, BackColor = navy)

    // blue accent line at top of header
    let hAccent = new Panel(Dock = DockStyle.Top, Height = 3, BackColor = blue)

    let hTitle =
        lbl "BOOKING CONFIRMED"
            (Point(26, 16)) (Size(660, 30)) 16.0f Color.White true

    let seatCount = tickets.Length
    let hSub =
        let word = if seatCount = 1 then "ticket is ready" else $"{seatCount} tickets are ready"
        lbl $"Your {word}. Keep the ticket ID for your records."
            (Point(27, 52)) (Size(660, 24)) 9.5f (Color.FromArgb(160, 192, 235)) false

    header.Controls.AddRange([| hAccent :> Control; hTitle :> Control; hSub :> Control |])

    // ── Ticket list ──
    let ticketList =
        new FlowLayoutPanel(
            Dock          = DockStyle.Fill,
            AutoScroll    = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents  = false,
            Padding       = Padding(24, 20, 24, 20),
            BackColor     = pageBg
        )

    // ── Footer ──
    let footer = new Panel(Dock = DockStyle.Bottom, Height = 68, BackColor = cardBg)

    // hairline above footer
    let footerLine =
        new Panel(Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(226, 232, 240))

    let doneButton =
        new Button(
            Text         = "DONE",
            Size         = Size(130, 42),
            Anchor       = (AnchorStyles.Right ||| AnchorStyles.Top),
            BackColor    = blue,
            ForeColor    = Color.White,
            FlatStyle    = FlatStyle.Flat,
            Font         = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Cursor       = Cursors.Hand,
            DialogResult = DialogResult.OK
        )
    doneButton.FlatAppearance.BorderSize         <- 0
    doneButton.FlatAppearance.MouseOverBackColor <- Color.FromArgb(37, 88, 195)

    footer.Controls.Add footerLine
    footer.Controls.Add doneButton
    footer.Resize.Add(fun _ ->
        doneButton.Location <- Point(footer.ClientSize.Width - 158, 13))

    dialog.AcceptButton <- doneButton
    dialog.CancelButton <- doneButton

    // ── Populate cards ──
    for ticket in tickets do
        ticketList.Controls.Add(
            createTicketCard (max 420 (dialog.ClientSize.Width - 96)) ticket)

    let resizeCards () =
        let cw = max 420 (ticketList.ClientSize.Width - 48)
        for i in 0 .. ticketList.Controls.Count - 1 do
            ticketList.Controls.[i].Width <- cw

    ticketList.SizeChanged.Add(fun _ -> resizeCards ())
    dialog.Shown.Add(fun _ -> resizeCards ())

    dialog.Controls.Add ticketList
    dialog.Controls.Add footer
    dialog.Controls.Add header

    match Form.ActiveForm with
    | null  -> dialog.ShowDialog()       |> ignore
    | owner -> dialog.ShowDialog(owner)  |> ignore

let show (ticket: TicketDto) : unit = showMany [ ticket ]
