namespace CinemaSeatReservation.Repositories.Implementations

open System
open CinemaSeatReservation.Domain.Entities
open CinemaSeatReservation.Repositories.Interfaces
open CinemaSeatReservation.Infrastructure.Storage

type BookingRepository(filePath: string) =

    let mutable items = CsvBookingStorage.load filePath
    let gate = obj()

    new() = BookingRepository(CsvBookingStorage.DefaultPath)

    interface IBookingRepository with

        member _.Create(booking, bookingSeats) =
            lock gate (fun () ->
                if List.isEmpty bookingSeats then
                    Error "A booking must contain at least one seat."
                elif bookingSeats |> List.exists (fun seat -> seat.BookingId <> booking.Id) then
                    Error "All seats must belong to this booking."
                elif items |> List.exists (fun (existing, _) -> existing.Id = booking.Id) then
                    Error "Booking ID already exists."
                else
                    let newItems =
                        items @ (bookingSeats |> List.map (fun seat -> booking, seat))

                    match CsvBookingStorage.saveAll filePath newItems with
                    | Ok () ->
                        items <- newItems
                        Ok (booking, bookingSeats)
                    | Error message ->
                        Error message
            )

        member _.GetById(bookingId) =
            lock gate (fun () ->
                let matches =
                    items
                    |> List.filter (fun (booking, _) -> booking.Id = bookingId)

                match matches with
                | [] ->
                    None
                | (booking, _) :: _ ->
                    let seats = matches |> List.map snd
                    Some (booking, seats)
            )

        member _.GetAll() =
            lock gate (fun () ->
                items
                |> List.groupBy (fun (booking, _) -> booking.Id)
                |> List.map (fun (_, rows) ->
                    let booking = rows |> List.head |> fst
                    let seats = rows |> List.map snd
                    booking, seats)
            )

        member _.Delete(bookingId) =
            lock gate (fun () ->
                let remaining =
                    items
                    |> List.filter (fun (booking, _) -> booking.Id <> bookingId)

                match CsvBookingStorage.saveAll filePath remaining with
                | Ok () ->
                    items <- remaining
                    Ok ()
                | Error message ->
                    Error message
            )