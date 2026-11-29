namespace CinemaSeatReservation.Repositories.Interfaces

open CinemaSeatReservation.Domain.Entities

type ITicketRepository =
    abstract member Create: ticket: Ticket -> Ticket
    abstract member GetById: id: string -> Ticket option
    abstract member GetByBookingId: bookingId: string -> Ticket list
    abstract member GetByCustomerId: customerId: string -> Ticket list
    abstract member GetAll: unit -> Ticket list
