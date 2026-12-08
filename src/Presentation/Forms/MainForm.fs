namespace CinemaSeatReservation

open System.Drawing
open System.Windows.Forms
open Types
open SeatGridView
open BookingPanel

/// Main application window wiring SeatGridView, BookingPanel, Booking, TicketService, Storage, and TicketDialog.
type MainForm(onTicketIssued: Ticket -> unit, storagePath: string) as this =
    inherit Form()

    let cinema = SeatLayout.createCinema ()
    let loadedTickets = Storage.loadTickets storagePath
    let mutable existingIds = loadedTickets |> List.map (fun t -> t.TicketId) |> Set.ofList
    let mutable currentShowtime = SeatLayout.Showtimes.Head

    let headerPanel =
        new Panel(
            Dock = DockStyle.Top,
            Height = 56,
            BackColor = Color.FromArgb(33, 37, 41)
        )

    let titleLabel =
        new Label(
            Text = "Cinema Seat Reservation",
            Location = Point(18, 13),
            AutoSize = true,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 14.0f, FontStyle.Bold)
        )

    let summaryLabel =
        new Label(
            Text = "",
            Location = Point(420, 18),
            Size = Size(470, 24),
            TextAlign = ContentAlignment.MiddleRight,
            ForeColor = Color.FromArgb(206, 212, 218),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular)
        )

    let seatGridView = new SeatGridView(SeatLayout.Rows, SeatLayout.Cols)
    let bookingPanel = new BookingPanel()

    let refreshView () =
        let grid = cinema.[currentShowtime]
        seatGridView.Refresh(grid)
        let available = SeatLayout.countAvailable grid
        let reserved = SeatLayout.countReserved grid
        summaryLabel.Text <- $"Showtime: {currentShowtime}   |   Available: {available}   |   Reserved: {reserved}"

    let handleShowtimeChanged (showtime: string) =
        if Map.containsKey showtime cinema then
            currentShowtime <- showtime
            seatGridView.ClearSelection()
            bookingPanel.ShowMessage("", false)
            refreshView ()

    let handleSeatClicked (row: int, col: int) =
        let grid = cinema.[currentShowtime]
        bookingPanel.SetSeat(row, col)
        if Booking.isAvailable grid row col then
            seatGridView.SelectSeat(row, col)
            bookingPanel.ShowMessage($"Selected seat {SeatLayout.seatLabel row col}.", false)
        else
            seatGridView.ClearSelection()
            bookingPanel.ShowMessage($"Seat {SeatLayout.seatLabel row col} is already reserved.", true)

    let handleBookRequested (req: BookingRequest) =
        match Map.tryFind req.Showtime cinema with
        | None ->
            bookingPanel.ShowMessage("Selected showtime was not found.", true)
        | Some grid ->
            match Booking.reserveSeat grid req.Row req.Col with
            | Error InvalidSeat ->
                bookingPanel.ShowMessage("Invalid seat position.", true)
            | Error AlreadyReserved ->
                bookingPanel.ShowMessage($"Seat {SeatLayout.seatLabel req.Row req.Col} is already reserved.", true)
            | Ok () ->
                let ticket =
                    TicketFactory.createTicket existingIds req.Showtime req.Row req.Col req.CustomerName

                match Storage.saveTicket storagePath ticket with
                | Error err ->
                    Booking.releaseSeat grid req.Row req.Col
                    bookingPanel.ShowMessage(err, true)
                | Ok () ->
                    existingIds <- Set.add ticket.TicketId existingIds
                    seatGridView.ClearSelection()
                    if req.Showtime = currentShowtime then
                        refreshView ()
                    bookingPanel.ClearInputs()
                    bookingPanel.ShowMessage(
                        $"Booked {SeatLayout.seatLabel req.Row req.Col} ({ticket.TicketId}).",
                        false
                    )
                    onTicketIssued ticket

    do
        Storage.restoreReservations cinema loadedTickets

        this.Text <- "Cinema Seat Reservation System"
        this.StartPosition <- FormStartPosition.CenterScreen
        this.FormBorderStyle <- FormBorderStyle.FixedSingle
        this.MaximizeBox <- false
        this.ClientSize <- Size(912, 548)
        this.BackColor <- Color.FromArgb(241, 243, 245)

        headerPanel.Controls.Add(titleLabel)
        headerPanel.Controls.Add(summaryLabel)

        seatGridView.Location <- Point(16, 72)
        seatGridView.Size <- Size(584, 460)

        bookingPanel.Location <- Point(616, 72)
        bookingPanel.Size <- Size(280, 460)

        bookingPanel.ShowtimeChanged.Add(handleShowtimeChanged)
        seatGridView.SeatClicked.Add(handleSeatClicked)
        bookingPanel.BookRequested.Add(handleBookRequested)

        this.Controls.Add(headerPanel)
        this.Controls.Add(seatGridView)
        this.Controls.Add(bookingPanel)

        refreshView ()

    new() = new MainForm(TicketDialog.show, Storage.DefaultPath)

    member _.SeatGrid = seatGridView
    member _.BookingInputPanel = bookingPanel
    member _.SummaryText = summaryLabel.Text

module MainForm =
    /// Creates and returns the configured MainForm instance.
    let buildMainForm () : Form = new MainForm() :> Form
