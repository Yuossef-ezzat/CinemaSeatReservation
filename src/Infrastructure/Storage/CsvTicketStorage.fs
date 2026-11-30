namespace CinemaSeatReservation.Infrastructure.Storage

open System
open System.IO
open System.Text
open System.Globalization
open CinemaSeatReservation.Domain.Entities

/// Reads and writes tickets in user-data/tickets.csv.
module CsvTicketStorage =

    let Header = "TicketId,BookingId,ShowtimeId,CustomerId,SeatId,IssuedAt"

    /// Walks up from the app folder to find the project's user-data folder,
    /// so tickets are kept in the same file when running from bin/Debug.
    let private findUserDataFolder () =
        let rec search (dir: DirectoryInfo) =
            if isNull dir then None
            else
                let candidate = Path.Combine(dir.FullName, "user-data")
                if Directory.Exists candidate then Some candidate else search dir.Parent
        match search (DirectoryInfo AppContext.BaseDirectory) with
        | Some folder -> folder
        | None -> Path.Combine(AppContext.BaseDirectory, "user-data")

    let DefaultPath = Path.Combine(findUserDataFolder (), "tickets.csv")

    let private escape (value: string) =
        let value = (if isNull value then "" else value).Replace("\r", " ").Replace("\n", " ")
        if value.Contains "," || value.Contains "\"" then
            "\"" + value.Replace("\"", "\"\"") + "\""
        else
            value

    let private toLine (ticket: Ticket) =
        [ ticket.TicketId
          ticket.BookingId
          ticket.ShowtimeId
          ticket.CustomerId
          ticket.SeatId
          ticket.IssuedAt.ToString("o", CultureInfo.InvariantCulture) ]
        |> List.map escape
        |> String.concat ","

    let private splitLine (line: string) =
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
                elif c = '"' then
                    inQuotes <- false
                else
                    current.Append c |> ignore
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
        | [ ticketId; bookingId; showtimeId; customerId; seatId; issuedAt ] when ticketId <> "" ->
            match DateTime.TryParse(issuedAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind) with
            | true, date ->
                Some
                    { TicketId = ticketId
                      BookingId = bookingId
                      ShowtimeId = showtimeId
                      CustomerId = customerId
                      SeatId = seatId
                      IssuedAt = date }
            | _ -> None
        | _ -> None

    /// Returns every valid ticket in the file. A missing file or a broken line never crashes the app.
    let loadTickets (path: string) : Ticket list =
        try
            if not (File.Exists path) then
                []
            else
                File.ReadAllLines(path, Encoding.UTF8)
                |> Array.filter (fun line -> not (String.IsNullOrWhiteSpace line) && line <> Header)
                |> Array.choose parseLine
                |> List.ofArray
        with _ ->
            []

    /// Appends one ticket to the end of the file, creating the file and header if needed.
    let saveTicket (path: string) (ticket: Ticket) : Result<unit, string> =
        try
            let folder = Path.GetDirectoryName path
            if not (String.IsNullOrEmpty folder) then
                Directory.CreateDirectory folder |> ignore

            let needsHeader = not (File.Exists path) || FileInfo(path).Length = 0L
            let text =
                (if needsHeader then Header + Environment.NewLine else "")
                + toLine ticket
                + Environment.NewLine

            File.AppendAllText(path, text, UTF8Encoding(false))
            Ok()
        with ex ->
            Error $"Could not save ticket to '{path}': {ex.Message}"
