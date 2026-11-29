namespace CinemaSeatReservation.Domain.Entities

open System


/// The current state of a seat in a showtime's cinema grid.
type SeatStatus =
    | Available
    | Reserved

