
namespace CinemaSeatReservation.Infrastructure.Storage

open System
open System.IO
open System.Text
open CinemaSeatReservation.Domain.Entities

module CsvShowtimeSeatStorage =

    let Header = "ShowtimeId,SeatId,Status"

    let DefaultPath =
        Path.Combine(AppContext.BaseDirectory, "user-data", "showtime-seats.csv")

    let private parseLine (line: string) =
        match line.Split(',') with
        | [| showtimeId; seatId; status |] ->
            match status with
            | "Available" ->
                Some {
                    ShowtimeId = showtimeId
                    SeatId = seatId
                    Status = Available
                }
            | "Reserved" ->
                Some {
                    ShowtimeId = showtimeId
                    SeatId = seatId
                    Status = Reserved
                }
            | _ -> None
        | _ -> None

    let load (path: string) =
        try
            if not (File.Exists path) then []
            else
                File.ReadAllLines(path, Encoding.UTF8)
                |> Array.filter (fun line ->
                    not (String.IsNullOrWhiteSpace line) && line <> Header)
                |> Array.choose parseLine
                |> Array.toList
        with _ -> []

    let saveAll (path: string) (seats: ShowtimeSeat list) =
        try
            let folder = Path.GetDirectoryName path
            if not (String.IsNullOrEmpty folder) then
                Directory.CreateDirectory folder |> ignore

            let lines =
                seats
                |> List.map (fun seat ->
                    let status =
                        match seat.Status with
                        | Available -> "Available"
                        | Reserved -> "Reserved"

                    String.concat "," [
                        seat.ShowtimeId
                        seat.SeatId
                        status
                    ])

            let tempPath = path + ".tmp"
            File.WriteAllLines(tempPath, Header :: lines, UTF8Encoding(false))
            File.Move(tempPath, path, true)

            Ok()
        with ex ->
            Error ex.Message
