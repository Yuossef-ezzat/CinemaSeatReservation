namespace CinemaSeatReservation.Repositories.Implementations

open System
open CinemaSeatReservation.Domain.Entities
open CinemaSeatReservation.Repositories.Interfaces

/// Simple in-memory ticket store. Replace with persistent storage when needed.
type TicketRepository() =
    let tickets = ResizeArray<Ticket>()

    interface ITicketRepository with
        member _.Create(ticket) =
            let saved = { ticket with TicketId = "T-" + Guid.NewGuid().ToString("N") }
            tickets.Add(saved)
            saved

        member _.GetById(id) =
            tickets |> Seq.tryFind (fun ticket -> ticket.TicketId = id)

        member _.GetByBookingId(bookingId) =
            tickets |> Seq.filter (fun ticket -> ticket.BookingId = bookingId) |> Seq.toList

        member _.GetByCustomerId(customerId) =
            tickets |> Seq.filter (fun ticket -> ticket.CustomerId = customerId) |> Seq.toList

        member _.GetAll() = List.ofSeq tickets
