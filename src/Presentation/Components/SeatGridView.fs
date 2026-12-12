
module SeatGridView

open System
open System.Drawing
open System.Windows.Forms
open Types

type SeatGridView(rows: int, cols: int) as this =
    inherit Panel()

    let availableColor = Color.FromArgb(37, 170, 115)
    let reservedColor = Color.FromArgb(220, 75, 83)
    let selectedColor = Color.FromArgb(255, 190, 65)

    let seatClickedEvent = Event<int * int>()
    let seatButtons : Button[,] = Array2D.zeroCreate rows cols
    let mutable lastGrid : SeatGrid option = None
    let mutable selectedSeats : Set<int * int> = Set.empty

    let buttonWidth = 48
    let buttonHeight = 40
    let gap = 8
    let rowHeaderWidth = 55
    let paddingX = 22
    let screenTop = 24
    let screenHeight = 38
    let gridTop = 104

    let updateButtonAppearance r c =
        let btn = seatButtons.[r, c]

        let status =
            match lastGrid with
            | Some grid
                when r < Array2D.length1 grid &&
                     c < Array2D.length2 grid ->
                grid.[r, c]
            | _ -> Available

        let isSelected = Set.contains (r, c) selectedSeats

        match status, isSelected with
        | Reserved, _ ->
            btn.BackColor <- reservedColor
            btn.ForeColor <- Color.White
            btn.FlatAppearance.BorderColor <- reservedColor
            btn.FlatAppearance.BorderSize <- 1
            btn.Enabled <- false
            btn.Cursor <- Cursors.Default

        | Available, true ->
            btn.BackColor <- selectedColor
            btn.ForeColor <- Color.FromArgb(40, 48, 65)
            btn.FlatAppearance.BorderColor <- Color.FromArgb(220, 150, 35)
            btn.FlatAppearance.BorderSize <- 2
            btn.Enabled <- true
            btn.Cursor <- Cursors.Hand

        | Available, false ->
            btn.BackColor <- availableColor
            btn.ForeColor <- Color.White
            btn.FlatAppearance.BorderColor <- Color.FromArgb(30, 145, 95)
            btn.FlatAppearance.BorderSize <- 1
            btn.Enabled <- true
            btn.Cursor <- Cursors.Hand

    let repaintAll () =
        for r in 0 .. rows - 1 do
            for c in 0 .. cols - 1 do
                updateButtonAppearance r c

    let addLegendItem x y color caption =
        let swatch =
            new Panel(
                Location = Point(x, y + 3),
                Size = Size(13, 13),
                BackColor = color
            )

        let label =
            new Label(
                Text = caption,
                Location = Point(x + 20, y),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.0f),
                ForeColor = Color.FromArgb(105, 117, 138)
            )

        this.Controls.Add(swatch)
        this.Controls.Add(label)

        x + 20 + label.PreferredWidth + 28

    do
        this.BackColor <- Color.White
        this.BorderStyle <- BorderStyle.None
        this.AutoScroll <- true

        let gridWidth = cols * buttonWidth + (cols - 1) * gap

        let screenLabel =
            new Label(
                Text = "C I N E M A   S C R E E N",
                Location = Point(paddingX + rowHeaderWidth, screenTop),
                Size = Size(gridWidth, screenHeight),
                BackColor = Color.FromArgb(32, 45, 69),
                ForeColor = Color.White,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 10.0f, FontStyle.Bold)
            )

        this.Controls.Add(screenLabel)

        let screenUnderline =
            new Panel(
                Location = Point(paddingX + rowHeaderWidth + 35, screenTop + screenHeight),
                Size = Size(gridWidth - 70, 3),
                BackColor = Color.FromArgb(80, 145, 245)
            )

        this.Controls.Add(screenUnderline)

        for c in 0 .. cols - 1 do
            let x = paddingX + rowHeaderWidth + c * (buttonWidth + gap)

            let label =
                new Label(
                    Text = string (c + 1),
                    Location = Point(x, gridTop - 27),
                    Size = Size(buttonWidth, 22),
                    TextAlign = ContentAlignment.MiddleCenter,
                    Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                    ForeColor = Color.FromArgb(135, 145, 162)
                )

            this.Controls.Add(label)

        for r in 0 .. rows - 1 do
            let y = gridTop + r * (buttonHeight + gap)
            let rowLetter = char (int 'A' + r)

            let rowLabel =
                new Label(
                    Text = string rowLetter,
                    Location = Point(paddingX, y),
                    Size = Size(rowHeaderWidth - 8, buttonHeight),
                    TextAlign = ContentAlignment.MiddleCenter,
                    Font = new Font("Segoe UI", 10.0f, FontStyle.Bold),
                    ForeColor = Color.FromArgb(75, 90, 115)
                )

            this.Controls.Add(rowLabel)

            for c in 0 .. cols - 1 do
                let x = paddingX + rowHeaderWidth + c * (buttonWidth + gap)

                let btn =
                    new Button(
                        Text = $"{rowLetter}{c + 1}",
                        Location = Point(x, y),
                        Size = Size(buttonWidth, buttonHeight),
                        FlatStyle = FlatStyle.Flat,
                        Font = new Font("Segoe UI", 8.0f, FontStyle.Bold),
                        Cursor = Cursors.Hand,
                        TabStop = false,
                        BackColor = availableColor,
                        ForeColor = Color.White
                    )

                btn.FlatAppearance.BorderSize <- 1
                btn.FlatAppearance.BorderColor <- availableColor

                let rowIndex = r
                let colIndex = c

                btn.Click.Add(fun _ ->
                    seatClickedEvent.Trigger(rowIndex, colIndex)
                )

                seatButtons.[r, c] <- btn
                this.Controls.Add(btn)

        let legendY = gridTop + rows * (buttonHeight + gap) + 28
        let legendStart = paddingX + rowHeaderWidth

        let x1 = addLegendItem legendStart legendY availableColor "Available"
        let x2 = addLegendItem x1 legendY reservedColor "Reserved"
        addLegendItem x2 legendY selectedColor "Selected" |> ignore

        this.MinimumSize <-
            Size(
                paddingX * 2 + rowHeaderWidth + gridWidth,
                legendY + 40
            )

        repaintAll ()

    member _.Refresh(grid: SeatGrid) : unit =
        lastGrid <- Some grid

        selectedSeats <-
            selectedSeats
            |> Set.filter (fun (r, c) ->
                r < Array2D.length1 grid &&
                c < Array2D.length2 grid &&
                grid.[r, c] = Available
            )

        repaintAll ()

    member _.SelectSeat(row: int, col: int) : unit =
        if row >= 0 && row < rows && col >= 0 && col < cols then
            selectedSeats <- Set.singleton (row, col)
            repaintAll ()

    member _.SelectSeats(seats: (int * int) list) : unit =
        selectedSeats <-
            seats
            |> Set.ofList
            |> Set.filter (fun (r, c) ->
                r >= 0 && r < rows && c >= 0 && c < cols
            )

        repaintAll ()

    member _.ClearSelection() : unit =
        selectedSeats <- Set.empty
        repaintAll ()

    [<CLIEvent>]
    member _.SeatClicked : IEvent<int * int> =
        seatClickedEvent.Publish
