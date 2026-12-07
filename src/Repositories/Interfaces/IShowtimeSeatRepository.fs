
namespace CinemaSeatReservation.Repositories.Interfaces

open CinemaSeatReservation.Domain.Entities

type IShowtimeSeatRepository =

    abstract member GetByShowtimeId:
        showtimeId: string -> ShowtimeSeat list

  
    abstract member TryReserve:
        showtimeId: string ->
        seatIds: string list ->
        Result<unit, string>

    abstract member Release:
        showtimeId: string ->
        seatIds: string list ->
        unit
