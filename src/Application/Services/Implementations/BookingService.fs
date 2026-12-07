namespace CinemaSeatReservation.Application.Services.Implementations

open System
open CinemaSeatReservation.Application.DTOs
open CinemaSeatReservation.Application.Services.Interfaces
open CinemaSeatReservation.Domain.Entities
open CinemaSeatReservation.Repositories.Interfaces

type BookingService
    (
        bookingRepo: IBookingRepository,
        showtimeSeatRepo: IShowtimeSeatRepository,
        ticketService: ITicketService
    ) =

    let toResponse (ticketIds: string list) (booking: Booking, seats: BookingSeat list) : BookingResponse =
        { BookingId = booking.Id
          ShowtimeId = booking.ShowtimeId
          CustomerId = booking.CustomerId
          SeatIds = seats |> List.map (fun seat -> seat.SeatId)
          TicketIds = ticketIds
          BookedAt = booking.BookedAt }

    let tryRelease showtimeId seatIds =
        try
            showtimeSeatRepo.Release(showtimeId, seatIds)
        with _ ->
            ()

    let tryDeleteBooking bookingId =
        try
            bookingRepo.Delete bookingId |> ignore
        with _ ->
            ()

    let ticketIdsFor bookingId =
        ticketService.GetTicketsByBookingId bookingId
        |> List.map (fun ticket -> ticket.TicketId)

    interface IBookingService with

        member _.CreateBooking(request) =
            if String.IsNullOrWhiteSpace request.ShowtimeId then
                Error "Showtime is required."
            elif String.IsNullOrWhiteSpace request.CustomerId then
                Error "Customer is required."
            elif List.isEmpty request.SeatIds then
                Error "Select at least one seat."
            else
                match showtimeSeatRepo.TryReserve(request.ShowtimeId, request.SeatIds) with
                | Error message ->
                    Error message
                | Ok () ->
                    let bookingId = Guid.NewGuid().ToString("N")

                    let booking: Booking =
                        { Id = bookingId
                          ShowtimeId = request.ShowtimeId
                          CustomerId = request.CustomerId
                          BookedAt = DateTime.UtcNow }

                    let bookingSeats: BookingSeat list =
                        request.SeatIds
                        |> List.map (fun seatId ->
                            { BookingId = bookingId
                              SeatId = seatId })

                    let createResult =
                        try
                            bookingRepo.Create(booking, bookingSeats)
                        with ex ->
                            Error ex.Message

                    match createResult with
                    | Error message ->
                        tryDeleteBooking bookingId
                        tryRelease request.ShowtimeId request.SeatIds
                        Error message
                    | Ok created ->
                        let ticketResult =
                            try
                                ticketService.GenerateTickets booking bookingSeats
                            with ex ->
                                Error ex.Message

                        match ticketResult with
                        | Error message ->
                            tryDeleteBooking bookingId
                            tryRelease request.ShowtimeId request.SeatIds
                            Error message
                        | Ok tickets ->
                            let ticketIds =
                                tickets
                                |> List.map (fun ticket -> ticket.TicketId)

                            Ok (toResponse ticketIds created)

        member _.GetBookingById(bookingId) =
            bookingRepo.GetById(bookingId)
            |> Option.map (fun ((booking, _) as item) ->
                toResponse (ticketIdsFor booking.Id) item)

        member _.GetAllBookings() =
            bookingRepo.GetAll()
            |> List.map (fun ((booking, _) as item) ->
                toResponse (ticketIdsFor booking.Id) item)