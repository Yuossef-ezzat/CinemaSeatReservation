namespace CinemaSeatReservation.Infrastructure.Storage

open CinemaSeatReservation.Application.Services.Interfaces
open CinemaSeatReservation.Domain.Entities

type FileCatalogService() =
    interface ICatalogService with
        member _.GetMovies() = CsvCatalogStorage.loadMovies ()
        member _.GetShowtimes() = CsvCatalogStorage.loadShowtimes ()
        member _.ResolveAssetPath relativePath = CsvCatalogStorage.resolveAssetPath relativePath
