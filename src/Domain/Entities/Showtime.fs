namespace CinemaSeatReservation.Domain.Entities

open System

type Showtime = {
    Id: string
    MovieId: string
    StartsAt: DateTime
}
