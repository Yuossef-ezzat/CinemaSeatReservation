#load "../src/Domain/Types/SeatGrid.fs"
#load "../src/Domain/Types/BookingError.fs"
#load "../src/Domain/Types/TicketDto.fs"
#load "../src/Application/Services/Implementations/SeatLayout.fs"
#load "../src/Application/Services/Implementations/Booking.fs"

open Types
open SeatLayout
open Booking

let check name cond =
    if not cond then failwithf "FAILED: %s" name
    printfn "OK: %s" name

let grid = createGrid ()

// 1. Boundary checks
check "valid first seat (0,0)" (isValidSeat grid 0 0)
check "valid last seat (7,9)" (isValidSeat grid (Rows - 1) (Cols - 1))
check "negative row invalid" (not (isValidSeat grid -1 0))
check "negative col invalid" (not (isValidSeat grid 0 -1))
check "row out of bounds invalid" (not (isValidSeat grid Rows 0))
check "col out of bounds invalid" (not (isValidSeat grid 0 Cols))
check "isAvailable out of bounds returns false safely" (not (isAvailable grid -1 100))

// 2. Successful booking + double booking prevention
check "initial seat (0,0) available" (isAvailable grid 0 0)
check "reserve (0,0) succeeds" (reserveSeat grid 0 0 = Ok ())
check "seat (0,0) no longer available" (not (isAvailable grid 0 0))
check "double booking (0,0) returns AlreadyReserved" (reserveSeat grid 0 0 = Error AlreadyReserved)

// 3. Invalid booking returns InvalidSeat without mutating grid
check "reserve (-1,0) returns InvalidSeat" (reserveSeat grid -1 0 = Error InvalidSeat)
check "reserve (8,0) returns InvalidSeat" (reserveSeat grid Rows 0 = Error InvalidSeat)
check "reserve (0,10) returns InvalidSeat" (reserveSeat grid 0 Cols = Error InvalidSeat)

// 4. Last seat + release rollback
check "reserve last seat (7,9) succeeds" (reserveSeat grid (Rows - 1) (Cols - 1) = Ok ())
releaseSeat grid (Rows - 1) (Cols - 1)
check "releaseSeat restores availability" (isAvailable grid (Rows - 1) (Cols - 1))
check "reserve after release succeeds" (reserveSeat grid (Rows - 1) (Cols - 1) = Ok ())

// releaseSeat on invalid coordinates never throws
releaseSeat grid -5 20
check "releaseSeat out of bounds is safe" true

printfn "Booking checks passed."
