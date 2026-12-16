namespace CinemaSeatReservation.Infrastructure.Storage

open CinemaSeatReservation.Application.Services.Interfaces
open CinemaSeatReservation.Domain.Entities

type FileBookingStorage(path: string) =
    interface IBookingStorage with
        member _.Save booking = CsvBookingStorage.saveBooking path booking
        member _.GetByCustomerId customerId = CsvBookingStorage.getByCustomerId path customerId
        member _.Delete bookingId = CsvBookingStorage.deleteBooking path bookingId
