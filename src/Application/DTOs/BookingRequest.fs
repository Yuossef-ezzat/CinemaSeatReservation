    namespace CinemaSeatReservation.Application.DTOs

    /// Booking details submitted by the booking panel. SeatIds may contain several seats.
    type BookingRequest = {
        ShowtimeId: string
        SeatIds: string list
        CustomerId: string
    }
