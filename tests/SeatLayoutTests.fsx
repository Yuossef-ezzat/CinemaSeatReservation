#load "../src/Domain/Types/SeatGrid.fs"
#load "../src/Domain/Types/TicketDto.fs"
#load "../src/Application/Services/Implementations/SeatLayout.fs"

open Types
open SeatLayout

let grid = createGrid ()
assert (grid.GetLength 0 = Rows)
assert (grid.GetLength 1 = Cols)
assert (countAvailable grid = Rows * Cols)
assert (countReserved grid = 0)
assert (seatLabel 0 4 = "A5")

let cinema = createCinema ()
assert (cinema.Count = Showtimes.Length)

let firstShowtime = Showtimes.Head
let secondShowtime = Showtimes.Tail.Head
cinema.[firstShowtime].[0, 0] <- Reserved
assert (cinema.[firstShowtime].[0, 0] = Reserved)
assert (cinema.[secondShowtime].[0, 0] = Available)

printfn "SeatLayout checks passed."

