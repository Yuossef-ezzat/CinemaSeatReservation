namespace CinemaSeatReservation.Application.Services.Implementations

open System
open CinemaSeatReservation.Application.Services.Interfaces
open CinemaSeatReservation.Domain.Entities
open CinemaSeatReservation.Repositories.Interfaces

type TicketService(ticketRepository: ITicketRepository) =
    interface ITicketService with
        member _.GenerateTickets booking bookingSeats =
            if List.isEmpty bookingSeats then
                Error "A booking must contain at least one seat."
            elif bookingSeats |> List.exists (fun link -> link.BookingId <> booking.Id) then
                Error "Every seat must belong to the supplied booking."
            elif
                bookingSeats
                |> List.groupBy (fun link -> link.SeatId)
                |> List.exists (fun (_, links) -> List.length links > 1)
            then
                Error "A seat can only appear once in a booking."
            else
                let existingSeatIds =
                    ticketRepository.GetTicketsByBookingId booking.Id
                    |> List.map (fun ticket -> ticket.SeatId)
                    |> Set.ofList

                if bookingSeats |> List.exists (fun link -> Set.contains link.SeatId existingSeatIds) then
                    Error "A ticket has already been issued for at least one of these seats."
                else
                    try
                        let issuedAt = DateTime.UtcNow
                        let tickets =
                            bookingSeats
                            |> List.map (fun link -> {
                                TicketId = ""
                                BookingId = booking.Id
                                ShowtimeId = booking.ShowtimeId
                                CustomerId = booking.CustomerId
                                SeatId = link.SeatId
                                IssuedAt = issuedAt
                            })
                            |> List.map (fun ticket -> ticketRepository.Create ticket)

                        Ok tickets
                    with ex ->
                        Error ex.Message

        member _.GetTicketById(id) = ticketRepository.GetById id

        member _.GetTicketsByBookingId(bookingId) =
            ticketRepository.GetByBookingId bookingId

        member _.GetTicketsByCustomerId(customerId) =
            ticketRepository.GetByCustomerId customerId

        member _.GetAllTickets() = ticketRepository.GetAll()


