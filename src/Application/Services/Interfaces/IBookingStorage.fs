namespace CinemaSeatReservation.Application.Services.Interfaces

open CinemaSeatReservation.Domain.Entities

type IBookingStorage =
    abstract member Save: booking: Booking -> Result<unit, string>
    abstract member GetByCustomerId: customerId: string -> Booking list
    abstract member Delete: bookingId: string -> Result<unit, string>
