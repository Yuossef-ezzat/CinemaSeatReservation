module BookingPanel

open System
open System.Drawing
open System.Windows.Forms
open Types

/// Input panel for selecting a showtime, row (1-based), column (1-based), and customer name.
/// Validates user input and raises events without executing booking or storage logic directly.
type BookingPanel() as this =
    inherit Panel()

    let bookRequestedEvent = Event<BookingRequest>()
    let bookSeatsRequestedEvent = Event<MultiSeatBookingRequest>()
    let showtimeChangedEvent = Event<string>()
    let mutable selectedSeats : (int * int) list = []

    let titleLabel =
        new Label(
            Text = "Seat Booking",
            Location = Point(18, 16),
            AutoSize = true,
            Font = new Font("Segoe UI", 13.0f, FontStyle.Bold),
            ForeColor = Color.FromArgb(33, 37, 41)
        )

    let showtimeLabel =
        new Label(
            Text = "Showtime",
            Location = Point(18, 58),
            AutoSize = true,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        )

    let showtimeCombo =
        new ComboBox(
            Location = Point(18, 80),
            Size = Size(244, 28),
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = new Font("Segoe UI", 10.0f)
        )

    let rowLabel =
        new Label(
            Text = $"Row (1 - {SeatLayout.Rows})",
            Location = Point(18, 122),
            AutoSize = true,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        )

    let rowTextBox =
        new TextBox(
            Location = Point(18, 144),
            Size = Size(112, 27),
            Font = new Font("Segoe UI", 10.0f),
            PlaceholderText = $"1..{SeatLayout.Rows}"
        )

    let colLabel =
        new Label(
            Text = $"Column (1 - {SeatLayout.Cols})",
            Location = Point(150, 122),
            AutoSize = true,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        )

    let colTextBox =
        new TextBox(
            Location = Point(150, 144),
            Size = Size(112, 27),
            Font = new Font("Segoe UI", 10.0f),
            PlaceholderText = $"1..{SeatLayout.Cols}"
        )

    let nameLabel =
        new Label(
            Text = "Customer Name",
            Location = Point(18, 186),
            AutoSize = true,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        )

    let nameTextBox =
        new TextBox(
            Location = Point(18, 208),
            Size = Size(244, 27),
            Font = new Font("Segoe UI", 10.0f),
            PlaceholderText = "Enter customer name"
        )

    let bookButton =
        new Button(
            Text = "Book Selected Seats",
            Location = Point(18, 252),
            Size = Size(244, 38),
            BackColor = Color.FromArgb(13, 110, 253),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            Cursor = Cursors.Hand
        )

    let messageLabel =
        new Label(
            Text = "",
            Location = Point(18, 304),
            Size = Size(244, 72),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular)
        )

    let showMessage (text: string) (isError: bool) =
        messageLabel.ForeColor <-
            if isError then Color.FromArgb(200, 35, 51)
            else Color.FromArgb(25, 135, 84)
        messageLabel.Text <- text

    let validateAndSubmit () =
        let selectedShowtime =
            if showtimeCombo.SelectedItem <> null then
                string showtimeCombo.SelectedItem
            else
                ""

        if String.IsNullOrWhiteSpace selectedShowtime then
            showMessage "Please select a showtime." true
        else
            match Int32.TryParse(rowTextBox.Text.Trim()) with
            | false, _ ->
                showMessage $"Row must be a number between 1 and {SeatLayout.Rows}." true
            | true, row1Based when row1Based < 1 || row1Based > SeatLayout.Rows ->
                showMessage $"Row must be between 1 and {SeatLayout.Rows}." true
            | true, row1Based ->
                match Int32.TryParse(colTextBox.Text.Trim()) with
                | false, _ ->
                    showMessage $"Column must be a number between 1 and {SeatLayout.Cols}." true
                | true, col1Based when col1Based < 1 || col1Based > SeatLayout.Cols ->
                    showMessage $"Column must be between 1 and {SeatLayout.Cols}." true
                | true, col1Based ->
                    let customerName = nameTextBox.Text.Trim()
                    if String.IsNullOrWhiteSpace customerName then
                        showMessage "Customer name cannot be empty." true
                    else
                        showMessage "" false
                        let baseRequest =
                            { Showtime = selectedShowtime
                              Row = row1Based - 1
                              Col = col1Based - 1
                              CustomerName = customerName }
                        let requests =
                            if List.isEmpty selectedSeats then [ baseRequest ]
                            else selectedSeats |> List.map (fun (row,col) -> { baseRequest with Row = row; Col = col })
                        bookSeatsRequestedEvent.Trigger requests
                        if requests.Length = 1 then bookRequestedEvent.Trigger requests.Head

    do
        this.BackColor <- Color.FromArgb(248, 249, 250)
        this.BorderStyle <- BorderStyle.FixedSingle
        this.Size <- Size(280, 410)

        bookButton.FlatAppearance.BorderSize <- 0

        for showtime in SeatLayout.Showtimes do
            showtimeCombo.Items.Add(showtime) |> ignore

        if showtimeCombo.Items.Count > 0 then
            showtimeCombo.SelectedIndex <- 0

        showtimeCombo.SelectedIndexChanged.Add(fun _ ->
            if showtimeCombo.SelectedItem <> null then
                showtimeChangedEvent.Trigger(string showtimeCombo.SelectedItem)
        )

        bookButton.Click.Add(fun _ -> validateAndSubmit ())

        this.Controls.AddRange(
            [| titleLabel :> Control
               showtimeLabel :> Control
               showtimeCombo :> Control
               rowLabel :> Control
               rowTextBox :> Control
               colLabel :> Control
               colTextBox :> Control
               nameLabel :> Control
               nameTextBox :> Control
               bookButton :> Control
               messageLabel :> Control |]
        )

    /// Raised when the user submits valid booking inputs. Row and Col are zero-based.
    [<CLIEvent>]
    member _.BookRequested : IEvent<BookingRequest> = bookRequestedEvent.Publish

    [<CLIEvent>]
    member _.BookSeatsRequested : IEvent<MultiSeatBookingRequest> = bookSeatsRequestedEvent.Publish

    /// Raised when the user selects a different showtime.
    [<CLIEvent>]
    member _.ShowtimeChanged : IEvent<string> = showtimeChangedEvent.Publish

    /// Displays a green success message or a red error message.
    member _.ShowMessage(text: string, isError: bool) : unit =
        showMessage text isError

    /// Clears the row, column, and customer name inputs after a successful booking.
    member _.ClearInputs() : unit =
        selectedSeats <- []
        rowTextBox.Text <- ""
        colTextBox.Text <- ""
        nameTextBox.Text <- ""

    /// Populates the 1-based row and column inputs from a zero-based seat selection.
    member _.SetSeat(row: int, col: int) : unit =
        if row >= 0 && row < SeatLayout.Rows && col >= 0 && col < SeatLayout.Cols then
            rowTextBox.Text <- string (row + 1)
            colTextBox.Text <- string (col + 1)

    member _.SetSeats(seats: (int * int) list) : unit =
        selectedSeats <- seats |> List.distinct
        match List.tryLast selectedSeats with
        | Some (row, col) ->
            rowTextBox.Text <- string (row + 1)
            colTextBox.Text <- string (col + 1)
        | None ->
            rowTextBox.Text <- ""
            colTextBox.Text <- ""
