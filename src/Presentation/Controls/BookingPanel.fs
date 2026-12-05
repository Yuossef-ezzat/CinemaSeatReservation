namespace CinemaSeatReservation.Presentation

open System
open System.Drawing
open System.Windows.Forms
open Types

module BookingPanel =

    open BookingInput

    let private titleColor = Color.FromArgb(15, 23, 42)
    let private textColor = Color.FromArgb(51, 65, 85)
    let private mutedColor = Color.FromArgb(100, 116, 139)
    let private primaryColor = Color.FromArgb(37, 99, 235)
    let private primaryHoverColor = Color.FromArgb(29, 78, 216)
    let private errorColor = Color.FromArgb(185, 28, 28)
    let private successColor = Color.FromArgb(21, 128, 61)
    let private panelBgColor = Color.FromArgb(248, 250, 252)

    type BookingPanel() as this =
        inherit Panel()

        let bookRequested = Event<Types.BookingRequest>()
        let showtimeChanged = Event<string>()

        let mutable errorShown = false

        let titleFont = new Font("Segoe UI", 13.0f, FontStyle.Bold)
        let labelFont = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        let inputFont = new Font("Segoe UI", 10.0f)
        let buttonFont = new Font("Segoe UI", 10.0f, FontStyle.Bold)
        let messageFont = new Font("Segoe UI", 9.0f, FontStyle.Bold)

        let mkLabel (text: string) =
            new Label(
                Text = text,
                Font = labelFont,
                ForeColor = textColor,
                AutoSize = true,
                Margin = Padding(3, 10, 3, 2)
            )

        let titleLabel =
            new Label(
                Text = "Seat Booking",
                Font = titleFont,
                ForeColor = titleColor,
                AutoSize = true,
                Margin = Padding(3, 2, 3, 6)
            )

        let showtimeComboBox =
            let cb =
                new ComboBox(
                    DropDownStyle = ComboBoxStyle.DropDownList,
                    Font = inputFont,
                    Dock = DockStyle.Fill
                )
            for st in SeatLayout.Showtimes do
                cb.Items.Add st |> ignore
            if cb.Items.Count > 0 then
                cb.SelectedIndex <- 0
            cb

        let mkNumeric (maxValue: int) =
            new NumericUpDown(
                Minimum = 1m,
                Maximum = decimal maxValue,
                Value = 1m,
                Font = inputFont,
                TextAlign = HorizontalAlignment.Center,
                Dock = DockStyle.Fill
            )

        let rowNumeric = mkNumeric SeatLayout.Rows
        let colNumeric = mkNumeric SeatLayout.Cols

        let customerTextBox =
            new TextBox(
                Font = inputFont,
                PlaceholderText = "Enter customer full name",
                MaxLength = MaxNameLength,
                Dock = DockStyle.Fill
            )

        let bookButton =
            new Button(
                Text = "Book",
                Font = buttonFont,
                BackColor = primaryColor,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Dock = DockStyle.Fill,
                MinimumSize = Size(0, 38),
                Margin = Padding(3, 14, 3, 4)
            )

        let messageLabel =
            new Label(
                Text = "",
                Font = messageFont,
                ForeColor = mutedColor,
                AutoSize = false,
                Dock = DockStyle.Fill,
                MinimumSize = Size(0, 48)
            )

        let layout =
            new TableLayoutPanel(
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 9,
                Padding = Padding(14)
            )

        let place (ctrl: Control) (col: int) (row: int) (colSpan: int) =
            layout.Controls.Add(ctrl, col, row)
            if colSpan > 1 then
                layout.SetColumnSpan(ctrl, colSpan)

        let selectedShowtime () =
            match showtimeComboBox.SelectedItem with
            | :? string as s -> s
            | _ -> ""

        let focusField (field: Field) =
            match field with
            | ShowtimeField ->
                showtimeComboBox.Focus() |> ignore
            | RowField ->
                rowNumeric.Focus() |> ignore
                rowNumeric.Select(0, rowNumeric.Text.Length)
            | ColField ->
                colNumeric.Focus() |> ignore
                colNumeric.Select(0, colNumeric.Text.Length)
            | NameField ->
                customerTextBox.Focus() |> ignore
                customerTextBox.SelectAll()

        let clearErrorIfAny () =
            if errorShown then
                messageLabel.Text <- ""
                errorShown <- false

        let submit () =
            match validate (selectedShowtime ()) rowNumeric.Text colNumeric.Text customerTextBox.Text with
            | Error err ->
                this.ShowMessage(err.Message, true)
                focusField err.Field
            | Ok request ->
                this.ShowMessage("", false)
                bookRequested.Trigger request

        let onEnter (e: KeyEventArgs) =
            if e.KeyCode = Keys.Enter then
                e.SuppressKeyPress <- true
                e.Handled <- true
                submit ()

        do
            this.Size <- Size(300, 380)
            this.MinimumSize <- Size(280, 360)
            this.BackColor <- panelBgColor

            bookButton.FlatAppearance.BorderSize <- 0
            bookButton.FlatAppearance.MouseOverBackColor <- primaryHoverColor

            layout.ColumnStyles.Add(ColumnStyle(SizeType.Percent, 50.0f)) |> ignore
            layout.ColumnStyles.Add(ColumnStyle(SizeType.Percent, 50.0f)) |> ignore
            for _ in 1..8 do
                layout.RowStyles.Add(RowStyle(SizeType.AutoSize)) |> ignore
            layout.RowStyles.Add(RowStyle(SizeType.Percent, 100.0f)) |> ignore

            place titleLabel 0 0 2
            place (mkLabel "Showtime:") 0 1 2
            place showtimeComboBox 0 2 2
            place (mkLabel (sprintf "Row (1 - %d):" SeatLayout.Rows)) 0 3 1
            place (mkLabel (sprintf "Column (1 - %d):" SeatLayout.Cols)) 1 3 1
            place rowNumeric 0 4 1
            place colNumeric 1 4 1
            place (mkLabel "Customer Name:") 0 5 2
            place customerTextBox 0 6 2
            place bookButton 0 7 2
            place messageLabel 0 8 2

            this.Controls.Add layout

            showtimeComboBox.SelectedIndexChanged.Add(fun _ ->
                clearErrorIfAny ()
                match selectedShowtime () with
                | "" -> ()
                | st -> showtimeChanged.Trigger st)

            bookButton.Click.Add(fun _ -> submit ())
            customerTextBox.KeyDown.Add onEnter
            rowNumeric.KeyDown.Add onEnter
            colNumeric.KeyDown.Add onEnter

            customerTextBox.TextChanged.Add(fun _ -> clearErrorIfAny ())
            rowNumeric.ValueChanged.Add(fun _ -> clearErrorIfAny ())
            colNumeric.ValueChanged.Add(fun _ -> clearErrorIfAny ())

        [<CLIEvent>]
        member _.BookRequested: IEvent<Types.BookingRequest> = bookRequested.Publish

        [<CLIEvent>]
        member _.ShowtimeChanged: IEvent<string> = showtimeChanged.Publish

        member _.ShowMessage(text: string, isError: bool) : unit =
            errorShown <- isError && not (String.IsNullOrEmpty text)
            messageLabel.ForeColor <- if isError then errorColor else successColor
            messageLabel.Text <- text

        member _.ClearInputs() : unit =
            customerTextBox.Clear()
            rowNumeric.Value <- 1m
            colNumeric.Value <- 1m
            customerTextBox.Focus() |> ignore

        member _.SetSeat(row: int, col: int) : unit =
            if row >= 0 && row < SeatLayout.Rows then
                rowNumeric.Value <- decimal (row + 1)
            if col >= 0 && col < SeatLayout.Cols then
                colNumeric.Value <- decimal (col + 1)

        member _.SelectedShowtime: string = selectedShowtime ()

        member _.SetShowtime(showtime: string) : unit =
            let idx = showtimeComboBox.Items.IndexOf showtime
            if idx >= 0 then
                showtimeComboBox.SelectedIndex <- idx

        override _.Dispose(disposing: bool) =
            base.Dispose disposing
            if disposing then
                for font in [ titleFont; labelFont; inputFont; buttonFont; messageFont ] do
                    font.Dispose()
