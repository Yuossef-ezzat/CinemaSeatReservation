namespace CinemaSeatReservation

open System
open System.Drawing
open System.Windows.Forms
open Types
open SeatGridView
open BookingPanel
open CinemaSeatReservation.Domain.Entities
open CinemaSeatReservation.Repositories.Interfaces
open CinemaSeatReservation.Application.Services.Interfaces
open CinemaSeatReservation.Application.Services.Implementations

/// Main application window wiring SeatGridView, BookingPanel, Booking, TicketService, Storage, and TicketDialog.
type MainForm(onTicketIssued: Types.Ticket -> unit, storagePath: string, ?onBookingIssued: Types.Ticket list -> unit) as this =
    inherit Form()

    let issueBooking = defaultArg onBookingIssued (fun tickets -> tickets |> List.iter onTicketIssued)

    let cinema = SeatLayout.createCinema ()
    let loadedTickets = Storage.loadTickets storagePath
    let mutable existingIds = loadedTickets |> List.map (fun t -> t.TicketId) |> Set.ofList
    let issuedServiceTickets = ResizeArray<CinemaSeatReservation.Domain.Entities.Ticket>()
    let ticketRepository =
        { new ITicketRepository with
            member _.Create(ticket) =
                let rec freshId () =
                    let candidate = "TKT-" + Guid.NewGuid().ToString("N").Substring(0, 12).ToUpperInvariant()
                    if Set.contains candidate existingIds || issuedServiceTickets |> Seq.exists (fun t -> t.TicketId = candidate) then freshId () else candidate
                let saved = { ticket with TicketId = freshId () }
                issuedServiceTickets.Add saved
                saved
            member _.GetById(id) = issuedServiceTickets |> Seq.tryFind (fun t -> t.TicketId = id)
            member _.GetByBookingId(id) = issuedServiceTickets |> Seq.filter (fun t -> t.BookingId = id) |> Seq.toList
            member _.GetByCustomerId(id) = issuedServiceTickets |> Seq.filter (fun t -> t.CustomerId = id) |> Seq.toList
            member _.GetAll() = List.ofSeq issuedServiceTickets }
    let ticketService = TicketService(ticketRepository) :> ITicketService
    let mutable currentShowtime = SeatLayout.Showtimes.Head
    let mutable selectedSeats : (int * int) list = []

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
            selectedSeats <- []
            seatGridView.ClearSelection()
            bookingPanel.SetSeats []
            bookingPanel.ShowMessage("", false)
            refreshView ()

    let handleSeatClicked (row: int, col: int) =
        let grid = cinema.[currentShowtime]
        if Booking.isAvailable grid row col then
            selectedSeats <-
                if List.contains (row, col) selectedSeats then List.filter ((<>) (row, col)) selectedSeats
                else selectedSeats @ [ row, col ]
            seatGridView.SelectSeats selectedSeats
            bookingPanel.SetSeats selectedSeats
            let labels = selectedSeats |> List.map (fun (r,c) -> SeatLayout.seatLabel r c) |> String.concat ", "
            bookingPanel.ShowMessage($"Selected seats ({selectedSeats.Length}): {labels}.", false)
        else
            bookingPanel.ShowMessage($"Seat {SeatLayout.seatLabel row col} is already reserved; other selections were kept.", true)

    let handleBookRequested (requests: MultiSeatBookingRequest) =
        match requests with
        | [] -> bookingPanel.ShowMessage("Select at least one seat.", true)
        | head :: _ ->
            match Map.tryFind head.Showtime cinema with
            | None ->
                bookingPanel.ShowMessage("Selected showtime was not found.", true)
            | Some grid ->
                if requests |> List.exists (fun req -> req.Showtime <> head.Showtime || req.CustomerName <> head.CustomerName) then
                    bookingPanel.ShowMessage("All seats in a booking must use the same showtime and customer.", true)
                else
                    let reserved = ResizeArray<int * int>()
                    let mutable reservationError : string option = None
                    for req in requests do
                        if reservationError.IsNone then
                            match Booking.reserveSeat grid req.Row req.Col with
                            | Ok () -> reserved.Add(req.Row, req.Col)
                            | Error InvalidSeat -> reservationError <- Some "Invalid seat position."
                            | Error AlreadyReserved -> reservationError <- Some $"Seat {SeatLayout.seatLabel req.Row req.Col} is already reserved."
                    match reservationError with
                    | Some message ->
                        for row, col in reserved do Booking.releaseSeat grid row col
                        bookingPanel.ShowMessage(message, true)
                    | None ->
                        let bookingId = "BKG-" + Guid.NewGuid().ToString("N")
                        let booking: CinemaSeatReservation.Domain.Entities.Booking =
                            { Id = bookingId
                              ShowtimeId = head.Showtime
                              CustomerId = head.CustomerName
                              BookedAt = DateTime.UtcNow }
                        let bookingSeats: CinemaSeatReservation.Domain.Entities.BookingSeat list =
                            requests
                            |> List.map (fun req ->
                                { BookingId = bookingId
                                  SeatId = SeatLayout.seatLabel req.Row req.Col })
                        match ticketService.GenerateTickets booking bookingSeats with
                        | Error err ->
                            for row, col in reserved do Booking.releaseSeat grid row col
                            bookingPanel.ShowMessage(err, true)
                        | Ok serviceTickets ->
                            let tickets: Types.Ticket list =
                                List.zip requests serviceTickets
                                |> List.map (fun (req, ticket) ->
                                    { Types.TicketId = ticket.TicketId
                                      BookingId = ticket.BookingId
                                      Showtime = req.Showtime
                                      Row = req.Row
                                      Col = req.Col
                                      CustomerName = req.CustomerName
                                      BookedAt = ticket.IssuedAt })
                            match Storage.saveTickets storagePath tickets with
                            | Error err ->
                                for row, col in reserved do Booking.releaseSeat grid row col
                                bookingPanel.ShowMessage(err, true)
                            | Ok () ->
                                existingIds <- tickets |> List.fold (fun ids t -> Set.add t.TicketId ids) existingIds
                                selectedSeats <- []
                                seatGridView.ClearSelection()
                                if head.Showtime = currentShowtime then refreshView ()
                                bookingPanel.ClearInputs()
                                let seats = requests |> List.map (fun req -> SeatLayout.seatLabel req.Row req.Col) |> String.concat ", "
                                bookingPanel.ShowMessage($"Booked {seats} together as {bookingId}.", false)
                                issueBooking tickets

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
        bookingPanel.BookSeatsRequested.Add(handleBookRequested)

        this.Controls.Add(headerPanel)
        this.Controls.Add(seatGridView)
        this.Controls.Add(bookingPanel)

        refreshView ()

    new() = new MainForm(ignore, Storage.DefaultPath, onBookingIssued = TicketDialog.showMany)

    member _.SeatGrid = seatGridView
    member _.BookingInputPanel = bookingPanel
    member _.SummaryText = summaryLabel.Text

module MainForm =
    /// Creates and returns the configured MainForm instance.
    let buildMainForm () : Form = new MainForm() :> Form
