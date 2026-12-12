module TicketDialog

open System
open System.Drawing
open System.Windows.Forms
open Types

let private navy = Color.FromArgb(24, 35, 58)
let private blue = Color.FromArgb(55, 112, 230)
let private muted = Color.FromArgb(112, 124, 145)
let private pale = Color.FromArgb(244, 247, 252)

let private makeLabel text location size fontSize color bold =
    new Label(
        Text = text,
        Location = location,
        Size = size,
        Font = new Font("Segoe UI", fontSize, if bold then FontStyle.Bold else FontStyle.Regular),
        ForeColor = color,
        TextAlign = ContentAlignment.MiddleLeft,
        AutoEllipsis = true
    )

let private createTicketCard (width: int) (ticket: Ticket) =
    let card =
        new Panel(
            Size = Size(width, 154),
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = Padding(0, 0, 0, 12)
        )

    let accent =
        new Panel(Location = Point(0, 0), Size = Size(5, 154), BackColor = blue)

    let ticketId =
        makeLabel $"E-TICKET  |  {ticket.TicketId}" (Point(22, 13)) (Size(width - 145, 25)) 9.0f blue true

    let bookingId =
        makeLabel $"BOOKING  {ticket.BookingId}" (Point(22, 43)) (Size(width - 145, 22)) 8.5f muted false

    let customer =
        makeLabel ticket.CustomerName (Point(22, 75)) (Size(width - 150, 26)) 12.0f navy true

    let showtime =
        makeLabel $"SHOWTIME  {ticket.Showtime}" (Point(22, 104)) (Size(width - 150, 22)) 9.0f muted false

    let issuedAt =
        makeLabel (ticket.BookedAt.ToLocalTime().ToString("dd MMM yyyy  h:mm tt")) (Point(22, 128)) (Size(width - 150, 18)) 8.0f muted false

    let seatTile =
        new Panel(
            Location = Point(width - 112, 29),
            Size = Size(88, 96),
            BackColor = pale
        )

    let seatCaption =
        makeLabel "SEAT" (Point(0, 13)) (Size(88, 18)) 8.0f muted true

    let seatNumber =
        makeLabel (SeatLayout.seatLabel ticket.Row ticket.Col) (Point(0, 32)) (Size(88, 40)) 19.0f blue true

    seatCaption.TextAlign <- ContentAlignment.MiddleCenter
    seatNumber.TextAlign <- ContentAlignment.MiddleCenter
    seatTile.Controls.AddRange([| seatCaption :> Control; seatNumber :> Control |])
    card.Controls.AddRange(
        [| accent :> Control
           ticketId :> Control
           bookingId :> Control
           customer :> Control
           showtime :> Control
           issuedAt :> Control
           seatTile :> Control |]
    )
    card

let showMany (tickets: Ticket list) : unit =
    if not (List.isEmpty tickets) then
        let windowHeight = min 760 (max 430 (190 + tickets.Length * 174))

        use dialog =
            new Form(
                Text = "Booking confirmed",
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.Sizable,
                MaximizeBox = false,
                MinimizeBox = false,
                MinimumSize = Size(560, 420),
                ClientSize = Size(720, windowHeight),
                BackColor = pale,
                Font = new Font("Segoe UI", 9.0f)
            )

        let header =
            new Panel(Dock = DockStyle.Top, Height = 92, BackColor = navy)

        let headerTitle =
            makeLabel "BOOKING CONFIRMED" (Point(26, 15)) (Size(620, 32)) 17.0f Color.White true

        let headerSubtitle =
            let seatCount = tickets.Length
            let seatWord = if seatCount = 1 then "ticket is ready" else $"{seatCount} tickets are ready"
            makeLabel $"Your {seatWord}. Keep the ticket ID for reference." (Point(28, 51)) (Size(650, 24)) 9.5f (Color.FromArgb(190, 204, 225)) false

        header.Controls.AddRange([| headerTitle :> Control; headerSubtitle :> Control |])

        let ticketList =
            new FlowLayoutPanel(
                Dock = DockStyle.Fill,
                AutoScroll = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = Padding(22, 18, 22, 16),
                BackColor = pale
            )

        let footer =
            new Panel(Dock = DockStyle.Bottom, Height = 66, BackColor = Color.White)

        let doneButton =
            new Button(
                Text = "DONE",
                Size = Size(126, 40),
                Anchor = (AnchorStyles.Right ||| AnchorStyles.Top),
                BackColor = blue,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.0f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                DialogResult = DialogResult.OK
            )

        doneButton.FlatAppearance.BorderSize <- 0
        footer.Controls.Add doneButton
        footer.Resize.Add(fun _ -> doneButton.Location <- Point(footer.ClientSize.Width - 150, 13))
        dialog.AcceptButton <- doneButton
        dialog.CancelButton <- doneButton

        for ticket in tickets do
            ticketList.Controls.Add(createTicketCard (max 400 (dialog.ClientSize.Width - 92)) ticket)

        let resizeCards () =
            let cardWidth = max 400 (ticketList.ClientSize.Width - 46)
            for index in 0 .. ticketList.Controls.Count - 1 do
                ticketList.Controls.[index].Width <- cardWidth

        ticketList.SizeChanged.Add(fun _ -> resizeCards ())
        dialog.Controls.Add(ticketList)
        dialog.Controls.Add(footer)
        dialog.Controls.Add(header)
        dialog.Shown.Add(fun _ -> resizeCards ())

        match Form.ActiveForm with
        | null -> dialog.ShowDialog() |> ignore
        | owner -> dialog.ShowDialog(owner) |> ignore

let show (ticket: Ticket) : unit =
    showMany [ ticket ]
