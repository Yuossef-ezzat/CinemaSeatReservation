namespace CinemaSeatReservation.Repositories.Interfaces

open CinemaSeatReservation.Domain.Entities

type IBookingRepository =

    abstract member Create:
        booking: Booking ->
        bookingSeats: BookingSeat list ->
        Result<Booking * BookingSeat list, string>

    abstract member GetById:
        bookingId: string ->
        (Booking * BookingSeat list) option

    abstract member GetAll:
        unit -> (Booking * BookingSeat list) list

    abstract member Delete:
        bookingId: string -> Result<unit, string>