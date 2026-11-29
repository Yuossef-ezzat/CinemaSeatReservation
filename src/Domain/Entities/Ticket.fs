namespace CinemaSeatReservation.Domain.Entities

open System

/// One admission ticket for one seat in a booking.
type Ticket = {
    TicketId: string
    BookingId: string
    ShowtimeId: string
    CustomerId: string
    SeatId: string
    IssuedAt: DateTime
}
