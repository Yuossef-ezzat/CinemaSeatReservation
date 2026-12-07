
namespace CinemaSeatReservation.Application.Services.Interfaces

open CinemaSeatReservation.Application.DTOs

type IBookingService =

    abstract member CreateBooking:
        request: BookingRequest -> Result<BookingResponse, string>

    abstract member GetBookingById:
        bookingId: string -> BookingResponse option

    abstract member GetAllBookings:
        unit -> BookingResponse list
