namespace CinemaSeatReservation.Domain.Entities

open System

type Booking = {
    Id: string
    ShowtimeId: string
    CustomerId: string
    BookedAt: DateTime
}
