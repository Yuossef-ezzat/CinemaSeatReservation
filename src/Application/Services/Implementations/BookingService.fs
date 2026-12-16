namespace CinemaSeatReservation.Application.Services.Implementations

open System
open Types
open CinemaSeatReservation.Application.Services.Interfaces
open CinemaSeatReservation.Domain.Entities

type BookingService(
    ticketService: ITicketService,
    ticketStorage: ITicketStorage,
    bookingStorage: IBookingStorage
) =
    member _.Cancel(cinema: Map<string, SeatGrid>, booking: CinemaSeatReservation.Domain.Entities.Booking) : Result<unit, string> =
        let bookingTickets =
            ticketStorage.Load ()
            |> List.filter (fun ticket -> ticket.BookingId = booking.Id)
        let ticketIds = bookingTickets |> List.map (fun ticket -> ticket.TicketId) |> Set.ofList

        match ticketStorage.Delete ticketIds with
        | Error err -> Error err
        | Ok () ->
            match bookingStorage.Delete booking.Id with
            | Error err ->
                match ticketStorage.Save bookingTickets with
                | Ok () -> Error err
                | Error restoreErr ->
                    Error $"{err} Tickets could not be restored: {restoreErr}"
            | Ok () ->
                for ticket in bookingTickets do
                    match Map.tryFind ticket.ShowtimeId cinema with
                    | Some grid when ticket.Row >= 0 && ticket.Row < Array2D.length1 grid
                                  && ticket.Col >= 0 && ticket.Col < Array2D.length2 grid ->
                        Booking.releaseSeat grid ticket.Row ticket.Col
                    | _ -> ()
                Ok ()

    member _.Book(cinema: Map<string, SeatGrid>, requests: MultiSeatBookingRequest) : Result<TicketDto list, string> =
        match requests with
        | [] -> Error "Select at least one seat."
        | head :: _ ->
            match Map.tryFind head.ShowtimeId cinema with
            | None -> Error "Selected showtime was not found."
            | Some grid ->
                if requests |> List.exists (fun r ->
                    r.ShowtimeId <> head.ShowtimeId ||
                    r.CustomerId <> head.CustomerId ||
                    r.CustomerEmail <> head.CustomerEmail) then
                    Error "All seats must use the same customer and showtime."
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
                    | Some msg ->
                        for r, c in reserved do Booking.releaseSeat grid r c
                        Error msg
                    | None ->
                        let bookingId = "BKG-" + Guid.NewGuid().ToString("N")
                        let booking : CinemaSeatReservation.Domain.Entities.Booking =
                            { Id = bookingId
                              ShowtimeId = head.ShowtimeId
                              CustomerId = head.CustomerId
                              BookedAt = DateTime.UtcNow }
                        let bookingSeats : BookingSeat list =
                            requests
                            |> List.map (fun req ->
                                { BookingId = bookingId
                                  SeatId = SeatLayout.seatLabel req.Row req.Col })
                        match ticketService.GenerateTickets booking bookingSeats with
                        | Error err ->
                            for r, c in reserved do Booking.releaseSeat grid r c
                            Error err
                        | Ok serviceTickets ->
                            let tickets : TicketDto list =
                                List.zip requests serviceTickets
                                |> List.map (fun (req, t) ->
                                    { TicketId = t.TicketId
                                      BookingId = t.BookingId
                                      ShowtimeId = req.ShowtimeId
                                      Showtime = req.Showtime
                                      Row = req.Row
                                      Col = req.Col
                                      CustomerName = req.CustomerName
                                      BookedAt = t.IssuedAt })
                            match ticketStorage.Save tickets with
                            | Error err ->
                                for r, c in reserved do Booking.releaseSeat grid r c
                                Error err
                            | Ok () ->
                                match bookingStorage.Save booking with
                                | Error err ->
                                    let ids = tickets |> List.map (fun t -> t.TicketId) |> Set.ofList
                                    ticketStorage.Delete ids |> ignore
                                    for r, c in reserved do Booking.releaseSeat grid r c
                                    Error err
                                | Ok () -> Ok tickets
