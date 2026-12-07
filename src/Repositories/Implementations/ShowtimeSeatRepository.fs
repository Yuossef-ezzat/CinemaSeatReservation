namespace CinemaSeatReservation.Repositories.Implementations

open System
open System.Collections.Concurrent
open System.IO
open CinemaSeatReservation.Domain.Entities
open CinemaSeatReservation.Repositories.Interfaces
open CinemaSeatReservation.Infrastructure.Storage

type ShowtimeSeatRepository(filePath: string) =

    static let gates =
        ConcurrentDictionary<string, obj>(StringComparer.OrdinalIgnoreCase)

    static let gateForPath (path: string) =
        gates.GetOrAdd(
            Path.GetFullPath path,
            Func<string, obj>(fun _ -> obj())
        )

    let gate = gateForPath filePath
    let mutable seats = CsvShowtimeSeatStorage.load filePath

    new() = ShowtimeSeatRepository(CsvShowtimeSeatStorage.DefaultPath)

    interface IShowtimeSeatRepository with

        member _.GetByShowtimeId(showtimeId) =
            lock gate (fun () ->
                seats <- CsvShowtimeSeatStorage.load filePath
                seats
                |> List.filter (fun seat -> seat.ShowtimeId = showtimeId)
            )

        member _.TryReserve(showtimeId, seatIds) =
            lock gate (fun () ->
                if List.isEmpty seatIds then
                    Error "Select at least one seat."
                elif (List.distinct seatIds).Length <> seatIds.Length then
                    Error "Duplicate seats are not allowed."
                else
                    seats <- CsvShowtimeSeatStorage.load filePath
                    let requested = Set.ofList seatIds

                    let showtimeSeats =
                        seats
                        |> List.filter (fun seat ->
                            seat.ShowtimeId = showtimeId
                            && Set.contains seat.SeatId requested)

                    if showtimeSeats.Length <> seatIds.Length then
                        Error "One or more selected seats do not exist for this showtime."
                    elif showtimeSeats |> List.exists (fun seat -> seat.Status <> Available) then
                        Error "One or more selected seats are already reserved."
                    else
                        let updated =
                            seats
                            |> List.map (fun seat ->
                                if seat.ShowtimeId = showtimeId
                                   && Set.contains seat.SeatId requested then
                                    { seat with Status = Reserved }
                                else
                                    seat
                            )

                        match CsvShowtimeSeatStorage.saveAll filePath updated with
                        | Ok () ->
                            seats <- updated
                            Ok ()
                        | Error message ->
                            Error message
            )

        member _.Release(showtimeId, seatIds) =
            lock gate (fun () ->
                seats <- CsvShowtimeSeatStorage.load filePath
                let requested = Set.ofList seatIds

                let updated =
                    seats
                    |> List.map (fun seat ->
                        if seat.ShowtimeId = showtimeId
                           && Set.contains seat.SeatId requested then
                            { seat with Status = Available }
                        else
                            seat
                    )

                match CsvShowtimeSeatStorage.saveAll filePath updated with
                | Ok () ->
                    seats <- updated
                | Error message ->
                    failwith message
            )