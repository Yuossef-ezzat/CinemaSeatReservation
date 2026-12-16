namespace Types

open System

/// Details for a successfully booked seat.
type TicketDto =
    { TicketId: string
      BookingId: string
      ShowtimeId: string
      Showtime: string
      Row: int
      Col: int
      CustomerName: string
      BookedAt: DateTime }
