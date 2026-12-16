namespace Types

/// Booking details submitted by the booking panel. Row and column are zero-based.
type BookingRequest =
    { ShowtimeId: string
      Showtime: string
      Row: int
      Col: int
      CustomerId: string
      CustomerName: string
      CustomerEmail: string }

/// One UI submission containing every seat requested for the same customer and showtime.
type MultiSeatBookingRequest = BookingRequest list
