module Types

open System

/// The current state of a seat in a showtime's cinema grid.
type SeatStatus =
    | Available
    | Reserved

/// A two-dimensional seat grid. Row and column indexes are zero-based.
type SeatGrid = SeatStatus[,]

/// Details for a successfully booked seat.
type Ticket =
    { TicketId: string
      BookingId: string
      ShowtimeId: string
      Showtime: string
      Row: int
      Col: int
      CustomerName: string
      BookedAt: DateTime }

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

type BookingError =
    | InvalidSeat
    | AlreadyReserved
