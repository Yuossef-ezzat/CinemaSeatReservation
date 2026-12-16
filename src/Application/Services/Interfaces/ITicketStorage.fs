namespace CinemaSeatReservation.Application.Services.Interfaces

open Types

type ITicketStorage =
    abstract member Load: unit -> TicketDto list
    abstract member Save: tickets: TicketDto list -> Result<unit, string>
    abstract member Delete: ticketIds: Set<string> -> Result<unit, string>
