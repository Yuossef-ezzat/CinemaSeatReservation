namespace CinemaSeatReservation.Application.DTOs

open System

/// Booking details and the tickets issued for its selected seats.
type BookingResponse = {
    BookingId: string
    ShowtimeId: string
    CustomerId: string
    SeatIds: string list
    TicketIds: string list
    BookedAt: DateTime
}
