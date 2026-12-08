#load "../src/Domain/Types.fs"
#load "../src/Application/Services/Implementations/SeatLayout.fs"
#load "../src/Application/Services/Implementations/TicketFactory.fs"

open System.Collections.Generic
open Types
open TicketFactory

let check name cond =
    if not cond then failwithf "FAILED: %s" name
    printfn "OK: %s" name

// 1. Generate 10,000 ticket IDs and verify zero duplicates
let seen = HashSet<string>()
let mutable existing = Set.empty<string>
for _ in 1 .. 10000 do
    let id = generateTicketId existing
    if not (id.StartsWith "TKT-") then
        failwithf "Invalid ticket id format: %s" id
    if not (seen.Add id) then
        failwithf "Duplicate ticket id generated: %s" id
    existing <- Set.add id existing

check "all 10,000 generated IDs match TKT- format and are unique" (seen.Count = 10000)

// 2. createTicket + formatTicket receipt formatting
let t = createTicket existing "06:00 PM" 0 4 "  Ahmed Ali  "
check "customer name trimmed" (t.CustomerName = "Ahmed Ali")
check "ticket id unique against existing" (not (Set.contains t.TicketId existing))

let receipt = formatTicket t
check "receipt contains ticket id" (receipt.Contains t.TicketId)
check "receipt contains customer name" (receipt.Contains "Ahmed Ali")
check "receipt contains showtime" (receipt.Contains "06:00 PM")
check "receipt contains seat label A5" (receipt.Contains "A5")

printfn "TicketFactory checks passed."
