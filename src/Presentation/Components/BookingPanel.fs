
module BookingPanel

open System
open System.Drawing
open System.Windows.Forms
open Types
open System.Net.Mail
open CinemaSeatReservation.Infrastructure.Storage

type private ShowtimeChoice =
    { Id: string
      Label: string }
    override this.ToString() = this.Label

type BookingPanel(customerPath: string) as this =
    inherit Panel()

    let bookRequestedEvent = Event<BookingRequest>()
    let bookSeatsRequestedEvent = Event<MultiSeatBookingRequest>()
    let showtimeChangedEvent = Event<string>()
    let mutable selectedSeats : (int * int) list = []

    let navy = Color.FromArgb(24, 35, 58)
    let blue = Color.FromArgb(55, 112, 230)
    let muted = Color.FromArgb(125, 137, 158)
    let dark = Color.FromArgb(35, 45, 65)
    let border = Color.FromArgb(225, 231, 240)

    let makeLabel text x y width height size color bold =
        new Label(
            Text = text,
            Location = Point(x, y),
            Size = Size(width, height),
            Font = new Font("Segoe UI", size, if bold then FontStyle.Bold else FontStyle.Regular),
            ForeColor = color,
            TextAlign = ContentAlignment.MiddleLeft
        )

    let makeTextBox placeholder x y width =
        new TextBox(
            Location = Point(x, y),
            Size = Size(width, 34),
            Font = new Font("Segoe UI", 10.0f),
            PlaceholderText = placeholder,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Color.FromArgb(248, 250, 253)
        )

    let heading =
        makeLabel "Booking Details" 24 22 290 32 16.0f navy true

    let subtitle =
        makeLabel "Complete the information below" 24 54 290 24 9.0f muted false

    let divider =
        new Panel(
            Location = Point(24, 88),
            Size = Size(292, 1),
            BackColor = border
        )

    let showtimeLabel =
        makeLabel "SHOWTIME" 24 108 290 22 8.5f muted true

    let showtimeCombo =
        new ComboBox(
            Location = Point(24, 134),
            Size = Size(292, 36),
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = new Font("Segoe UI", 10.0f),
            BackColor = Color.FromArgb(248, 250, 253),
            FlatStyle = FlatStyle.Flat
        )

    let customerLabel =
        makeLabel "CUSTOMER NAME" 24 188 290 22 8.5f muted true

    let nameTextBox =
        makeTextBox "Enter customer name" 24 214 292

    let emailLabel =
        makeLabel "EMAIL ADDRESS" 24 252 290 22 8.5f muted true

    let emailTextBox =
        makeTextBox "Enter your email" 24 278 292

    let seatsHeading =
        makeLabel "SEAT SELECTION" 24 326 290 22 8.5f muted true

    let rowLabel =
        makeLabel "Row" 24 358 130 22 9.0f dark true

    let colLabel =
        makeLabel "Column" 174 358 142 22 9.0f dark true

    let rowTextBox =
        makeTextBox "1" 24 384 130

    let colTextBox =
        makeTextBox "1" 174 384 142

    let selectedTitle =
        makeLabel "Selected seats" 24 436 292 22 9.0f muted true

    let selectedSeatsLabel =
        makeLabel "No seats selected" 12 8 268 42 10.0f navy true

    let selectionPanel =
        new Panel(
            Location = Point(24, 462),
            Size = Size(292, 58),
            BackColor = Color.FromArgb(244, 247, 252)
        )

    let messageLabel =
        makeLabel "" 24 532 292 46 9.0f muted false

    let bookButton =
        new Button(
            Text = "CONFIRM BOOKING",
            Location = Point(24, 590),
            Size = Size(292, 48),
            BackColor = blue,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 10.0f, FontStyle.Bold),
            Cursor = Cursors.Hand
        )

    let showMessage (message: string) (isError: bool) =
        messageLabel.ForeColor <-
            if isError then Color.FromArgb(200, 55, 65)
            else Color.FromArgb(25, 135, 84)
        messageLabel.Text <- message

    let updateSelectedSeatsDisplay () =
        if List.isEmpty selectedSeats then
            selectedSeatsLabel.Text <- "No seats selected"
            selectedSeatsLabel.ForeColor <- muted
        else
            let labels =
                selectedSeats
                |> List.map (fun (r, c) -> SeatLayout.seatLabel r c)
                |> String.concat "   •   "

            selectedSeatsLabel.Text <- labels
            selectedSeatsLabel.ForeColor <- blue

    let validateAndSubmit () =
        let selectedShowtime =
            match showtimeCombo.SelectedItem with
            | :? ShowtimeChoice as choice -> choice.Label
            | _ -> ""
        let selectedShowtimeId =
            match showtimeCombo.SelectedItem with
            | :? ShowtimeChoice as choice -> choice.Id
            | _ -> ""

        if String.IsNullOrWhiteSpace selectedShowtime then
            showMessage "Please select a showtime." true
        else
            match Int32.TryParse(rowTextBox.Text.Trim()) with
            | false, _ -> showMessage $"Row must be a number between 1 and {SeatLayout.Rows}." true
            | true, row when row < 1 || row > SeatLayout.Rows ->
                showMessage $"Row must be between 1 and {SeatLayout.Rows}." true
            | true, row ->
                match Int32.TryParse(colTextBox.Text.Trim()) with
                | false, _ -> showMessage $"Column must be a number between 1 and {SeatLayout.Cols}." true
                | true, col when col < 1 || col > SeatLayout.Cols ->
                    showMessage $"Column must be between 1 and {SeatLayout.Cols}." true
                | true, col ->
                    let customerName = nameTextBox.Text.Trim()
                    let customerEmail = emailTextBox.Text.Trim()
                    if String.IsNullOrWhiteSpace customerName then
                        showMessage "Customer name cannot be empty." true
                    elif String.IsNullOrWhiteSpace customerEmail then
                        showMessage "Customer email cannot be empty." true
                    else
                        let validEmail =
                            try
                                let parsed = MailAddress(customerEmail)
                                String.Equals(parsed.Address, customerEmail, StringComparison.OrdinalIgnoreCase)
                            with _ -> false
                        if not validEmail then
                            showMessage "Enter a valid email address." true
                        else
                            match CsvCustomerStorage.getOrCreate customerPath customerName customerEmail with
                            | Error error -> showMessage error true
                            | Ok customer ->
                                let baseRequest =
                                    { ShowtimeId = selectedShowtimeId
                                      Showtime = selectedShowtime
                                      Row = row - 1
                                      Col = col - 1
                                      CustomerId = customer.Id
                                      CustomerName = customer.Name
                                      CustomerEmail = customer.Email }
                                let requests =
                                    if List.isEmpty selectedSeats then [ baseRequest ]
                                    else
                                        selectedSeats
                                        |> List.map (fun (r, c) -> { baseRequest with Row = r; Col = c })
                                showMessage $"Customer ID: {customer.Id}. Confirming booking..." false
                                bookSeatsRequestedEvent.Trigger requests
                                if requests.Length = 1 then bookRequestedEvent.Trigger requests.Head
    do
        this.BackColor <- Color.White
        this.BorderStyle <- BorderStyle.None
        this.Size <- Size(340, 650)

        bookButton.FlatAppearance.BorderSize <- 0
        bookButton.FlatAppearance.MouseOverBackColor <- Color.FromArgb(39, 94, 205)

        selectionPanel.Controls.Add(selectedSeatsLabel)

        showtimeCombo.SelectedIndexChanged.Add(fun _ ->
            match showtimeCombo.SelectedItem with
            | :? ShowtimeChoice as choice -> showtimeChangedEvent.Trigger(choice.Id)
            | _ -> ())

        bookButton.Click.Add(fun _ -> validateAndSubmit())

        this.Controls.AddRange(
            [| heading :> Control
               subtitle :> Control
               divider :> Control
               showtimeLabel :> Control
               showtimeCombo :> Control
               customerLabel :> Control
               nameTextBox :> Control
               emailLabel :> Control
               emailTextBox :> Control
               seatsHeading :> Control
               rowLabel :> Control
               colLabel :> Control
               rowTextBox :> Control
               colTextBox :> Control
               selectionPanel :> Control
               selectedTitle :> Control
               messageLabel :> Control
               bookButton :> Control |]
        )

    member _.CustomerEmail = emailTextBox.Text.Trim()
    member _.CustomerName = nameTextBox.Text.Trim()

    member _.FocusCustomerInfo() =
        nameTextBox.Focus() |> ignore

    member _.SetShowtimes(showtimes: (string * string) list) =
        showtimeCombo.BeginUpdate()
        showtimeCombo.Items.Clear()
        for id, label in showtimes do
            showtimeCombo.Items.Add({ Id = id; Label = label } :> obj) |> ignore
        showtimeCombo.EndUpdate()
        if showtimeCombo.Items.Count > 0 then showtimeCombo.SelectedIndex <- 0

    member _.SetMovieTitle(title: string) =
        showtimeLabel.Text <- if String.IsNullOrWhiteSpace title then "SHOWTIME" else $"SHOWTIME • {title}"

    [<CLIEvent>]
    member _.BookRequested : IEvent<BookingRequest> =
        bookRequestedEvent.Publish

    [<CLIEvent>]
    member _.BookSeatsRequested : IEvent<MultiSeatBookingRequest> =
        bookSeatsRequestedEvent.Publish

    [<CLIEvent>]
    member _.ShowtimeChanged : IEvent<string> =
        showtimeChangedEvent.Publish

    member _.ShowMessage(text: string, isError: bool) : unit =
        showMessage text isError

    member _.ClearInputs() : unit =
        selectedSeats <- []
        rowTextBox.Text <- ""
        colTextBox.Text <- ""
        nameTextBox.Text <- ""
        updateSelectedSeatsDisplay ()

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

        updateSelectedSeatsDisplay ()
