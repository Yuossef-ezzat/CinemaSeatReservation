module SeatLayout

open Types

let Rows = 8
let Cols = 10

let Showtimes : string list =
    [ "12:00 PM"; "03:00 PM"; "06:00 PM"; "09:00 PM" ]

let createGrid () : SeatGrid =
    Array2D.create Rows Cols Available

/// Creates an independent seat grid for every configured showtime.
let createCinema () : Map<string, SeatGrid> =
    Showtimes
    |> List.map (fun showtime -> showtime, createGrid ())
    |> Map.ofList

let countAvailable (grid: SeatGrid) : int =
    grid
    |> Seq.cast<SeatStatus>
    |> Seq.filter ((=) Available)
    |> Seq.length

let countReserved (grid: SeatGrid) : int =
    grid
    |> Seq.cast<SeatStatus>
    |> Seq.filter ((=) Reserved)
    |> Seq.length

/// Converts a zero-based row and column to a seat label (for example, 0, 4 -> A5).
let seatLabel (row: int) (col: int) : string =
    if row < 0 || row >= Rows then
        invalidArg (nameof row) $"Row must be between 0 and {Rows - 1}."

    if col < 0 || col >= Cols then
        invalidArg (nameof col) $"Column must be between 0 and {Cols - 1}."

    let rowLabel = char (int 'A' + row)
    $"{rowLabel}{col + 1}"
/// Creates one independent seat grid for each showtime ID.
let createCinemaForShowtimes (showtimeIds: seq<string>) : Map<string, SeatGrid> =
    showtimeIds
    |> Seq.distinct
    |> Seq.map (fun showtimeId -> showtimeId, createGrid ())
    |> Map.ofSeq

/// Marks seats as Reserved for every persisted ticket that maps to a grid cell.
let restoreReservations (cinema: Map<string, SeatGrid>) (tickets: TicketDto list) : unit =
    for t in tickets do
        match Map.tryFind t.ShowtimeId cinema with
        | Some grid when t.Row >= 0 && t.Row < Array2D.length1 grid
                      && t.Col >= 0 && t.Col < Array2D.length2 grid ->
            grid.[t.Row, t.Col] <- Reserved
        | _ -> ()