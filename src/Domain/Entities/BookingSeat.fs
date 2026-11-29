namespace CinemaSeatReservation.Domain.Entities

/// Connects one booking to one seat; a booking has one row per booked seat.
type BookingSeat = {
    BookingId: string
    SeatId: string
}
