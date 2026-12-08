module Booking

open Types

/// Returns true when row and col fall within the bounds of the seat grid.
let isValidSeat (grid: SeatGrid) (row: int) (col: int) : bool =
    row >= 0
    && row < Array2D.length1 grid
    && col >= 0
    && col < Array2D.length2 grid

/// Returns true when the seat is inside the grid and currently available.
let isAvailable (grid: SeatGrid) (row: int) (col: int) : bool =
    isValidSeat grid row col && grid.[row, col] = Available

/// Marks a seat as Reserved, or returns InvalidSeat / AlreadyReserved without modifying the grid.
let reserveSeat (grid: SeatGrid) (row: int) (col: int) : Result<unit, BookingError> =
    if not (isValidSeat grid row col) then
        Error InvalidSeat
    elif grid.[row, col] = Reserved then
        Error AlreadyReserved
    else
        grid.[row, col] <- Reserved
        Ok ()

/// Restores a seat to Available (used to roll back if ticket persistence fails).
let releaseSeat (grid: SeatGrid) (row: int) (col: int) : unit =
    if isValidSeat grid row col then
        grid.[row, col] <- Available
