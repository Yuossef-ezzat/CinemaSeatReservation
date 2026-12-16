namespace CinemaSeatReservation.Repositories.Implementations

open System
open CinemaSeatReservation.Domain.Entities
open CinemaSeatReservation.Repositories.Interfaces
open CinemaSeatReservation.Infrastructure.Storage

/// Ticket store backed by a CSV file: tickets are loaded on start and appended on every Create.
type TicketRepository(filePath: string) =
    let tickets = ResizeArray<Ticket>(CsvTicketStorage.loadTickets filePath)

    let newTicketId () =
        TicketFactory.generateTicketId (
            tickets
            |> Seq.map (fun ticket -> ticket.TicketId)
            |> Set.ofSeq)

    new() = TicketRepository(CsvTicketStorage.DefaultPath)

    interface ITicketRepository with
        member _.Create(ticket) =
            let saved = { ticket with TicketId = newTicketId () }
            match CsvTicketStorage.saveTicket filePath saved with
            | Ok () ->
                tickets.Add(saved)
                saved
            | Error message -> failwith message

        member _.GetById(id) =
            tickets |> Seq.tryFind (fun ticket -> ticket.TicketId = id)

        member _.GetByBookingId(bookingId) =
            tickets |> Seq.filter (fun ticket -> ticket.BookingId = bookingId) |> Seq.toList

        member _.GetByCustomerId(customerId) =
            tickets |> Seq.filter (fun ticket -> ticket.CustomerId = customerId) |> Seq.toList

        member _.GetAll() = List.ofSeq tickets
