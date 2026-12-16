namespace CinemaSeatReservation.Application.Services.Interfaces

open CinemaSeatReservation.Domain.Entities

type ICatalogService =
    abstract member GetMovies: unit -> Movie list
    abstract member GetShowtimes: unit -> Showtime list
    abstract member ResolveAssetPath: relativePath: string -> string
