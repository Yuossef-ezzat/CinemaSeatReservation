
namespace CinemaSeatReservation.Infrastructure.Storage

open System
open System.IO
open System.Text
open System.Globalization
open CinemaSeatReservation.Domain.Entities

module CsvBookingStorage =

    let Header = "BookingId,ShowtimeId,CustomerId,BookedAt,SeatId"

    let DefaultPath =
        Path.Combine(AppContext.BaseDirectory, "user-data", "bookings.csv")

    let private parseLine (line: string) =
        match line.Split(',') with
        | [| bookingId; showtimeId; customerId; bookedAt; seatId |] ->
            match DateTime.TryParse(
                bookedAt,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind
            ) with
            | true, date ->
                Some (
                    { Id = bookingId
                      ShowtimeId = showtimeId
                      CustomerId = customerId
                      BookedAt = date },
                    { BookingId = bookingId
                      SeatId = seatId }
                )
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

    let saveAll (path: string) (items: (Booking * BookingSeat) list) =
        try
            let folder = Path.GetDirectoryName path
            if not (String.IsNullOrEmpty folder) then
                Directory.CreateDirectory folder |> ignore

            let lines =
                items
                |> List.map (fun (booking, bookingSeat) ->
                    String.concat "," [
                        booking.Id
                        booking.ShowtimeId
                        booking.CustomerId
                        booking.BookedAt.ToString("o", CultureInfo.InvariantCulture)
                        bookingSeat.SeatId
                    ])

            let content = Header :: lines
            let tempPath = path + ".tmp"

            File.WriteAllLines(tempPath, content, UTF8Encoding(false))
            File.Move(tempPath, path, true)

            Ok()
        with ex ->
            Error ex.Message
