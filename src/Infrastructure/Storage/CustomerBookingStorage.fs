namespace CinemaSeatReservation.Infrastructure.Storage

open System
open System.Globalization
open System.IO
open System.Text
open CinemaSeatReservation.Domain.Entities

module private CsvText =
    let escape (value: string) =
        let value = (if isNull value then "" else value).Replace("\r", " ").Replace("\n", " ")
        if value.Contains "," || value.Contains "\"" then
            "\"" + value.Replace("\"", "\"\"") + "\""
        else
            value

    let split (line: string) =
        let fields = ResizeArray<string>()
        let current = StringBuilder()
        let mutable inQuotes = false
        let mutable index = 0
        while index < line.Length do
            let character = line.[index]
            if inQuotes then
                if character = '"' && index + 1 < line.Length && line.[index + 1] = '"' then
                    current.Append '"' |> ignore
                    index <- index + 1
                elif character = '"' then
                    inQuotes <- false
                else
                    current.Append character |> ignore
            else
                match character with
                | '"' -> inQuotes <- true
                | ',' ->
                    fields.Add(current.ToString())
                    current.Clear() |> ignore
                | _ -> current.Append character |> ignore
            index <- index + 1
        fields.Add(current.ToString())
        List.ofSeq fields

    let append (path: string) (header: string) (line: string) =
        let folder = Path.GetDirectoryName path
        if not (String.IsNullOrWhiteSpace folder) then
            Directory.CreateDirectory folder |> ignore
        let needsHeader = not (File.Exists path) || FileInfo(path).Length = 0L
        if not needsHeader then
            let currentHeader = File.ReadLines(path) |> Seq.tryHead
            if currentHeader <> Some header then
                invalidOp $"CSV header in '{path}' does not match the expected format."
        let content = (if needsHeader then header + Environment.NewLine else "") + line + Environment.NewLine
        File.AppendAllText(path, content, UTF8Encoding(false))

module CsvCustomerStorage =
    let Header = "Id,Name,Email"

    let private toLine (customer: Customer) =
        [ customer.Id; customer.Name; customer.Email ]
        |> List.map CsvText.escape
        |> String.concat ","

    let private parseLine line =
        match CsvText.split line with
        | [ id; name; email ] when not (String.IsNullOrWhiteSpace id) && not (String.IsNullOrWhiteSpace email) ->
            Some { Id = id; Name = name; Email = email }
        | _ -> None

    let loadCustomers (path: string) =
        try
            if not (File.Exists path) then []
            else
                File.ReadAllLines(path, Encoding.UTF8)
                |> Array.filter (fun line -> not (String.IsNullOrWhiteSpace line) && line <> Header)
                |> Array.choose parseLine
                |> List.ofArray
        with _ -> []

    let findByEmail (path: string) (email: string) =
        let normalizedEmail = if isNull email then "" else email.Trim()
        loadCustomers path
        |> List.tryFind (fun customer -> String.Equals(customer.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase))

    let getOrCreate (path: string) (name: string) (email: string) : Result<Customer, string> =
        let name = if isNull name then "" else name.Trim()
        let email = if isNull email then "" else email.Trim()
        if String.IsNullOrWhiteSpace name then Error "Customer name cannot be empty."
        elif String.IsNullOrWhiteSpace email then Error "Customer email cannot be empty."
        else
            match findByEmail path email with
            | Some existing when existing.Name = name -> Ok existing
            | Some existing ->
                try
                    let updated = { existing with Name = name }
                    let customers =
                        loadCustomers path
                        |> List.map (fun customer -> if customer.Id = existing.Id then updated else customer)
                    let folder = Path.GetDirectoryName path
                    if not (String.IsNullOrWhiteSpace folder) then
                        Directory.CreateDirectory folder |> ignore
                    File.WriteAllLines(path, Header :: (customers |> List.map toLine), UTF8Encoding(false))
                    Ok updated
                with ex -> Error $"Could not update customer: {ex.Message}"
            | None ->
                try
                    let existingIds = loadCustomers path |> List.map (fun customer -> customer.Id) |> Set.ofList
                    let rec makeId () =
                        let candidate = "CUST-" + Guid.NewGuid().ToString("N").ToUpperInvariant()
                        if Set.contains candidate existingIds then makeId () else candidate
                    let customer = { Id = makeId (); Name = name; Email = email }
                    CsvText.append path Header (toLine customer)
                    Ok customer
                with ex -> Error $"Could not save customer: {ex.Message}"

module CsvBookingStorage =
    let Header = "Id,ShowtimeId,CustomerId,BookedAt"

    let private toLine (booking: Booking) =
        [ booking.Id
          booking.ShowtimeId
          booking.CustomerId
          booking.BookedAt.ToString("o", CultureInfo.InvariantCulture) ]
        |> List.map CsvText.escape
        |> String.concat ","

    let private parseLine line =
        match CsvText.split line with
        | [ id; showtimeId; customerId; bookedAt ] when not (String.IsNullOrWhiteSpace id) ->
            match DateTime.TryParse(bookedAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind) with
            | true, date -> Some { Id = id; ShowtimeId = showtimeId; CustomerId = customerId; BookedAt = date }
            | _ -> None
        | _ -> None

    let loadBookings (path: string) =
        try
            if not (File.Exists path) then []
            else
                File.ReadAllLines(path, Encoding.UTF8)
                |> Array.filter (fun line -> not (String.IsNullOrWhiteSpace line) && line <> Header)
                |> Array.choose parseLine
                |> List.ofArray
        with _ -> []

    let getByCustomerId (path: string) (customerId: string) =
        loadBookings path |> List.filter (fun booking -> booking.CustomerId = customerId)

    let saveBooking (path: string) (booking: Booking) : Result<unit, string> =
        try
            CsvText.append path Header (toLine booking)
            Ok ()
        with ex -> Error $"Could not save booking: {ex.Message}"

    let deleteBooking (path: string) (bookingId: string) : Result<unit, string> =
        try
            let remaining = loadBookings path |> List.filter (fun booking -> booking.Id <> bookingId)
            let folder = Path.GetDirectoryName path
            if not (String.IsNullOrWhiteSpace folder) then
                Directory.CreateDirectory folder |> ignore
            File.WriteAllLines(path, Header :: (remaining |> List.map toLine), UTF8Encoding(false))
            Ok ()
        with ex -> Error $"Could not roll back booking: {ex.Message}"