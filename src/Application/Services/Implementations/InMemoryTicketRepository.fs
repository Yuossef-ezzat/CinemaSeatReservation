namespace CinemaSeatReservation.Application.Services.Implementations

open System
open CinemaSeatReservation.Domain.Entities
open CinemaSeatReservation.Repositories.Interfaces

type InMemoryTicketRepository(existingTicketIds: Set<string>) =
    let mutable existingIds = existingTicketIds
    let issuedTickets = ResizeArray<Ticket>()

    let rec freshId () =
        let candidate = "TKT-" + Guid.NewGuid().ToString("N").Substring(0, 12).ToUpperInvariant()
        if Set.contains candidate existingIds ||
           issuedTickets |> Seq.exists (fun t -> t.TicketId = candidate)
        then freshId () else candidate

    interface ITicketRepository with
        member _.Create ticket =
            let saved = { ticket with TicketId = freshId () }
            issuedTickets.Add saved
            existingIds <- Set.add saved.TicketId existingIds
            saved

        member _.GetById id =
            issuedTickets |> Seq.tryFind (fun t -> t.TicketId = id)

        member _.GetByBookingId bookingId =
            issuedTickets |> Seq.filter (fun t -> t.BookingId = bookingId) |> Seq.toList

        member _.GetByCustomerId customerId =
            issuedTickets |> Seq.filter (fun t -> t.CustomerId = customerId) |> Seq.toList

        member _.GetAll() = List.ofSeq issuedTickets
