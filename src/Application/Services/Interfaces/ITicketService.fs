namespace CinemaSeatReservation.Application.Services.Interfaces

open CinemaSeatReservation.Domain.Entities

type ITicketService =
    /// Issues one ticket for each seat linked to the booking.
    abstract member GenerateTickets:
        booking: Booking -> bookingSeats: BookingSeat list -> Result<Ticket list, string>

    abstract member GetTicketById: id: string -> Ticket option
    abstract member GetTicketsByBookingId: bookingId: string -> Ticket list
    abstract member GetTicketsByCustomerId: customerId: string -> Ticket list
    abstract member GetAllTickets: unit -> Ticket list
