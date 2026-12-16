namespace CinemaSeatReservation.Infrastructure.Storage

open Types
open CinemaSeatReservation.Application.Services.Interfaces

type FileTicketStorage(path: string) =
    interface ITicketStorage with
        member _.Load() = TicketCsvStorage.loadTickets path
        member _.Save tickets = TicketCsvStorage.saveTickets path tickets
        member _.Delete ticketIds = TicketCsvStorage.deleteTickets path ticketIds
