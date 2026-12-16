#load "../src/Domain/Entities/Ticket.fs"
#load "../src/Domain/Types.fs"
#load "../src/Application/Services/Implementations/SeatLayout.fs"
#load "../src/Application/Services/Implementations/TicketFactory.fs"
#load "../src/Infrastructure/Storage/CsvTicketStorage.fs"
#load "../src/Repositories/Interfaces/ITicketRepository.fs"
#load "../src/Repositories/Implementations/TicketRepository.fs"

open System
open System.IO
open CinemaSeatReservation.Domain.Entities
open CinemaSeatReservation.Infrastructure.Storage
open CinemaSeatReservation.Repositories.Interfaces
open CinemaSeatReservation.Repositories.Implementations

let check name condition =
    if not condition then failwithf "FAILED: %s" name
    printfn "OK: %s" name

let tempPath = Path.Combine(Path.GetTempPath(), "cinema_tickets_test", "tickets.csv")
if File.Exists tempPath then File.Delete tempPath

let ticket bookingId seatId =
    { TicketId = ""; BookingId = bookingId; ShowtimeId = "S001"; CustomerId = "C1"; SeatId = seatId; IssuedAt = DateTime.UtcNow }

// 1) Create saves each ticket to the file and gives it a unique id
let repo = TicketRepository(tempPath) :> ITicketRepository
let created = [ ticket "B1" "SE001"; ticket "B1" "SE002"; ticket "B2" "SE010" ] |> List.map repo.Create
check "ids are filled" (created |> List.forall (fun t -> t.TicketId.StartsWith "TKT-"))
check "ids are unique" (created |> List.map (fun t -> t.TicketId) |> List.distinct |> List.length = 3)
check "file has header + 3 lines" (File.ReadAllLines tempPath = Array.append [| CsvTicketStorage.Header |] (File.ReadAllLines tempPath |> Array.skip 1) && (File.ReadAllLines tempPath).Length = 4)

// 2) A new repository (= app restarted) loads the same tickets from the file
let reopened = TicketRepository(tempPath) :> ITicketRepository
check "tickets survive restart" (reopened.GetAll() = created)
check "GetByBookingId works after restart" ((reopened.GetByBookingId "B1").Length = 2)

// 3) Values with commas/quotes round-trip
let tricky = { ticket "B,3" "SE\"5\"" with TicketId = "T-tricky"; CustomerId = "C, 9" }
check "save tricky" (CsvTicketStorage.saveTicket tempPath tricky = Ok ())
check "tricky round-trips" (CsvTicketStorage.loadTickets tempPath |> List.last = tricky)

// 4) Broken lines and missing files never crash
File.AppendAllText(tempPath, "broken,line" + Environment.NewLine + "T-x,B,S,C,SE,not-a-date" + Environment.NewLine)
check "broken lines are skipped" ((CsvTicketStorage.loadTickets tempPath).Length = 4)
check "missing file loads empty" (CsvTicketStorage.loadTickets (tempPath + ".missing") = [])

// 5) Existing sample file format (empty SeatId, no milliseconds) still loads
let sample = Path.Combine(Path.GetDirectoryName tempPath, "sample.csv")
File.WriteAllLines(sample, [ CsvTicketStorage.Header; "T-8f42c1,100,S001,1,,2026-12-01T16:22:10" ])
check "sample row loads" ((CsvTicketStorage.loadTickets sample).Head.TicketId = "T-8f42c1")

Directory.Delete(Path.GetDirectoryName tempPath, true)
printfn "Storage checks passed."
