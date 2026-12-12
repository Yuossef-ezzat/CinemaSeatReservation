namespace CinemaSeatReservation.Infrastructure.Storage

open System
open System.Globalization
open System.IO
open CinemaSeatReservation.Domain.Entities

module CsvCatalogStorage =
    let private findDataFolder () =
        let rec search (directory: DirectoryInfo) =
            if isNull directory then None
            else
                let candidate = Path.Combine(directory.FullName, "data")
                if Directory.Exists candidate then Some candidate else search directory.Parent
        match search (DirectoryInfo AppContext.BaseDirectory) with
        | Some folder -> folder
        | None -> Path.Combine(Environment.CurrentDirectory, "data")

    let private dataFolder = findDataFolder ()
    let MoviesPath = Path.Combine(dataFolder, "movies.csv")
    let ShowtimesPath = Path.Combine(dataFolder, "showtimes.csv")

    let resolveAssetPath (relativePath: string) =
        if Path.IsPathRooted relativePath then relativePath
        else Path.GetFullPath(Path.Combine(dataFolder, "..", relativePath))

    let private readRows path =
        if not (File.Exists path) then []
        else
            File.ReadAllLines path
            |> Array.skip 1
            |> Array.filter (String.IsNullOrWhiteSpace >> not)
            |> Array.map (fun line -> line.Split(','))
            |> List.ofArray

    let loadMovies () : Movie list =
        readRows MoviesPath
        |> List.choose (function
            | [| id; title; duration; description; genre; rating |] ->
                match Int32.TryParse duration, Double.TryParse(rating, NumberStyles.Float, CultureInfo.InvariantCulture) with
                | (true, minutes), (true, score) ->
                    Some { MovieId = id; Title = title; DurationMinutes = minutes; Description = description; Genre = genre; Rating = score; ImagePath = "" }
                | _ -> None
            | [| id; title; duration; description; genre; rating; imagePath |] ->
                match Int32.TryParse duration, Double.TryParse(rating, NumberStyles.Float, CultureInfo.InvariantCulture) with
                | (true, minutes), (true, score) ->
                    Some { MovieId = id; Title = title; DurationMinutes = minutes; Description = description; Genre = genre; Rating = score; ImagePath = imagePath }
                | _ -> None
            | _ -> None)

    let loadShowtimes () : Showtime list =
        readRows ShowtimesPath
        |> List.choose (function
            | [| id; movieId; startAt |] ->
                match DateTime.TryParse(startAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal) with
                | true, date -> Some { Id = id; MovieId = movieId; StartsAt = date }
                | _ -> None
            | _ -> None)
