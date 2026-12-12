module Storage

open System
open System.IO
open System.Text
open System.Globalization
open Types

let private findUserDataFolder () =
    let rec search (dir: DirectoryInfo) =
        if isNull dir then None
        else
            let candidate = Path.Combine(dir.FullName, "user-data")
            if Directory.Exists candidate then Some candidate else search dir.Parent
    match search (DirectoryInfo AppContext.BaseDirectory) with
    | Some folder -> folder
    | None -> Path.Combine(AppContext.BaseDirectory, "user-data")

let UserDataFolder = findUserDataFolder ()
let CustomerPath = Path.Combine(UserDataFolder, "customer.csv")
let BookingPath = Path.Combine(UserDataFolder, "bookings.csv")
let DefaultPath = Path.Combine(UserDataFolder, "tickets.csv")

let private header = "TicketId,BookingId,ShowtimeId,Showtime,Row,Col,CustomerName,BookedAt"
let private previousHeader = "TicketId,BookingId,Showtime,Row,Col,CustomerName,BookedAt"
let private legacyHeader = "TicketId,Showtime,Row,Col,CustomerName,BookedAt"

// CSV field: wrap in quotes if it has a comma/quote, and double any quote inside
let private escape (s: string) =
    let s = s.Replace("\r", " ").Replace("\n", " ")
    if s.Contains "," || s.Contains "\"" then "\"" + s.Replace("\"", "\"\"") + "\""
    else s

let private toLine (t: Ticket) =
    [ t.TicketId
      t.BookingId
      t.ShowtimeId
      t.Showtime
      string t.Row
      string t.Col
      t.CustomerName
      t.BookedAt.ToString("o", CultureInfo.InvariantCulture) ]
    |> List.map escape
    |> String.concat ","

// splits one CSV line into fields, respecting quotes
let private splitLine (line: string) : string list =
    let fields = ResizeArray<string>()
    let current = StringBuilder()
    let mutable inQuotes = false
    let mutable i = 0
    while i < line.Length do
        let c = line.[i]
        if inQuotes then
            if c = '"' && i + 1 < line.Length && line.[i + 1] = '"' then
                current.Append '"' |> ignore
                i <- i + 1
            elif c = '"' then inQuotes <- false
            else current.Append c |> ignore
        else
            match c with
            | '"' -> inQuotes <- true
            | ',' ->
                fields.Add(current.ToString())
                current.Clear() |> ignore
            | _ -> current.Append c |> ignore
        i <- i + 1
    fields.Add(current.ToString())
    List.ofSeq fields

let private parseLine (line: string) : Ticket option =
    match splitLine line with
    | ([ id; _; _; _; _; _; _; _ ] as fields)
    | ([ id; _; _; _; _; _; _ ] as fields)
    | ([ id; _; _; _; _; _ ] as fields) ->
        let bookingId, showtimeId, showtime, row, col, name, bookedAt =
            match fields with
            | [ _; bookingId; showtimeId; showtime; row; col; name; bookedAt ] -> bookingId, showtimeId, showtime, row, col, name, bookedAt
            | [ _; bookingId; showtime; row; col; name; bookedAt ] -> bookingId, "", showtime, row, col, name, bookedAt
            | [ _; showtime; row; col; name; bookedAt ] -> "", "", showtime, row, col, name, bookedAt
            | _ -> failwith "Unreachable CSV row"
        match Int32.TryParse row, Int32.TryParse col,
              DateTime.TryParse(bookedAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind) with
        | (true, r), (true, c), (true, d) ->
            Some { TicketId = id; BookingId = bookingId; ShowtimeId = showtimeId; Showtime = showtime; Row = r; Col = c; CustomerName = name; BookedAt = d }
        | _ -> None
    | _ -> None

let saveTickets (path: string) (tickets: Ticket list) : Result<unit, string> =
    try
        if not (List.isEmpty tickets) then
            let needsHeader = not (File.Exists path) || FileInfo(path).Length = 0L
            let existingHeader =
                if needsHeader then None else File.ReadLines(path) |> Seq.tryHead
            let legacyFile = existingHeader = Some legacyHeader
            let previousFile = existingHeader = Some previousHeader
            let incompatibleFile =
                existingHeader |> Option.exists (fun existing -> existing <> header && existing <> legacyHeader && existing <> previousHeader)
            if incompatibleFile then
                // Preserve the original CSV before replacing its incompatible schema.
                let backupPath = path + ".legacy-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff") + ".csv"
                File.Copy(path, backupPath, false)
                let preservedTickets =
                    File.ReadAllLines(path)
                    |> Array.filter (String.IsNullOrWhiteSpace >> not)
                    |> Array.choose parseLine
                    |> Array.map toLine
                    |> List.ofArray
                File.WriteAllLines(path, header :: (preservedTickets @ (tickets |> List.map toLine)), UTF8Encoding(true))
            elif legacyFile || previousFile then
                let oldHeader = if legacyFile then legacyHeader else previousHeader
                let oldLines =
                    File.ReadAllLines(path)
                    |> Array.filter (fun line -> not (String.IsNullOrWhiteSpace line) && line <> oldHeader)
                    |> Array.map (fun line ->
                        match parseLine line with
                        | Some oldTicket -> toLine oldTicket
                        | None -> line)
                    |> List.ofArray
                let allLines =
                    header :: (oldLines @ (tickets |> List.map toLine))
                File.WriteAllLines(path, allLines, UTF8Encoding(true))
            else
                let text =
                    (if needsHeader then header + Environment.NewLine else "")
                    + (tickets |> List.map toLine |> String.concat Environment.NewLine)
                    + Environment.NewLine
                File.AppendAllText(path, text, UTF8Encoding(true))
        Ok ()
    with ex ->
        Error $"Failed to save ticket to '{path}': {ex.Message}"

let saveTicket (path: string) (ticket: Ticket) : Result<unit, string> =
    saveTickets path [ ticket ]

let loadTickets (path: string) : Ticket list =
    try
        if not (File.Exists path) then []
        else
            File.ReadAllLines(path, Encoding.UTF8)
            |> Array.filter (fun l -> not (String.IsNullOrWhiteSpace l) && l <> header && l <> previousHeader && l <> legacyHeader)
            |> Array.choose parseLine
            |> List.ofArray
    with _ -> []

let restoreReservations (cinema: Map<string, SeatGrid>) (tickets: Ticket list) : unit =
    for t in tickets do
        match Map.tryFind t.ShowtimeId cinema with
        | Some grid when t.Row >= 0 && t.Row < Array2D.length1 grid
                      && t.Col >= 0 && t.Col < Array2D.length2 grid ->
            grid.[t.Row, t.Col] <- Reserved
        | _ -> ()
let deleteTickets (path: string) (ticketIds: Set<string>) : Result<unit, string> =
    try
        let remaining =
            loadTickets path
            |> List.filter (fun ticket -> not (Set.contains ticket.TicketId ticketIds))
        let folder = Path.GetDirectoryName path
        if not (String.IsNullOrWhiteSpace folder) then
            Directory.CreateDirectory folder |> ignore
        File.WriteAllLines(path, header :: (remaining |> List.map toLine), UTF8Encoding(false))
        Ok ()
    with ex -> Error $"Could not roll back tickets: {ex.Message}"
