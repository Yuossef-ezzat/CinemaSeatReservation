namespace CinemaSeatReservation.Presentation

open System
open System.Globalization
open Types

module BookingInput =

    type Field =
        | ShowtimeField
        | RowField
        | ColField
        | NameField

    type InputError =
        { Field: Field
          Message: string }

    [<Literal>]
    let MaxNameLength = 50

    let private tryParseInRange (text: string) (maxValue: int) : int option =
        if String.IsNullOrWhiteSpace text then
            None
        else
            match Int32.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture) with
            | true, value when value >= 1 && value <= maxValue -> Some value
            | _ -> None

    let validate
        (showtime: string)
        (rowText: string)
        (colText: string)
        (customerName: string)
        : Result<Types.BookingRequest, InputError> =

        let fail field message = Error { Field = field; Message = message }
        let trimmedName = if isNull customerName then "" else customerName.Trim()

        if String.IsNullOrWhiteSpace showtime then
            fail ShowtimeField "Please select a showtime."
        else
            match tryParseInRange rowText SeatLayout.Rows, tryParseInRange colText SeatLayout.Cols with
            | None, _ ->
                fail RowField (sprintf "Row must be between 1 and %d." SeatLayout.Rows)
            | _, None ->
                fail ColField (sprintf "Column must be between 1 and %d." SeatLayout.Cols)
            | Some r, Some c ->
                if String.IsNullOrWhiteSpace trimmedName then
                    fail NameField "Please enter customer name."
                elif trimmedName.Length > MaxNameLength then
                    fail NameField (sprintf "Customer name must not exceed %d characters." MaxNameLength)
                else
                    Ok
                        { Showtime = showtime.Trim()
                          Row = r - 1
                          Col = c - 1
                          CustomerName = trimmedName }
