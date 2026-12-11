module SeatGridView

open System
open System.Drawing
open System.Windows.Forms
open Types

/// Visual seat map displaying Available (green), Reserved (red), and Selected (yellow) seats.
/// Contains no booking or persistence logic.
type SeatGridView(rows: int, cols: int) as this =
    inherit Panel()

    let availableColor = Color.FromArgb(46, 160, 67)
    let reservedColor = Color.FromArgb(218, 54, 51)
    let selectedColor = Color.FromArgb(245, 196, 48)
    let screenBackColor = Color.FromArgb(40, 44, 52)
    let headerForeColor = Color.FromArgb(60, 64, 67)

    let seatClickedEvent = Event<int * int>()
    let seatButtons : Button[,] = Array2D.zeroCreate rows cols
    let mutable lastGrid : SeatGrid option = None
    let mutable selectedSeats : Set<int * int> = Set.empty

    let buttonWidth = 44
    let buttonHeight = 36
    let gap = 5
    let rowHeaderWidth = 48
    let colHeaderHeight = 26
    let paddingX = 20
    let screenTop = 14
    let screenHeight = 30
    let gridTop = screenTop + screenHeight + 16

    let updateButtonAppearance (r: int) (c: int) =
        let btn = seatButtons.[r, c]
        let isSelected = Set.contains (r, c) selectedSeats
        let status =
            match lastGrid with
            | Some grid when r < Array2D.length1 grid && c < Array2D.length2 grid -> grid.[r, c]
            | _ -> Available

        match status, isSelected with
        | Reserved, _ ->
            btn.BackColor <- reservedColor
            btn.ForeColor <- Color.White
            btn.FlatAppearance.BorderSize <- 1
            btn.FlatAppearance.BorderColor <- Color.FromArgb(165, 35, 35)
        | Available, true ->
            btn.BackColor <- selectedColor
            btn.ForeColor <- Color.FromArgb(33, 37, 41)
            btn.FlatAppearance.BorderSize <- 2
            btn.FlatAppearance.BorderColor <- Color.FromArgb(180, 130, 0)
        | Available, false ->
            btn.BackColor <- availableColor
            btn.ForeColor <- Color.White
            btn.FlatAppearance.BorderSize <- 1
            btn.FlatAppearance.BorderColor <- Color.FromArgb(32, 120, 48)

    let repaintAll () =
        for r in 0 .. rows - 1 do
            for c in 0 .. cols - 1 do
                updateButtonAppearance r c

    let buildLegendItem (x: int) (y: int) (color: Color) (caption: string) =
        let swatch =
            new Panel(
                Location = Point(x, y + 2),
                Size = Size(16, 16),
                BackColor = color,
                BorderStyle = BorderStyle.FixedSingle
            )

        let lbl =
            new Label(
                Text = caption,
                Location = Point(x + 22, y),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.0f, FontStyle.Regular),
                ForeColor = headerForeColor
            )

        this.Controls.Add(swatch)
        this.Controls.Add(lbl)
        x + 22 + lbl.PreferredWidth + 24

    do
        this.BackColor <- Color.White
        this.BorderStyle <- BorderStyle.FixedSingle
        this.AutoScroll <- true

        let gridWidth = cols * buttonWidth + max 0 (cols - 1) * gap
        let totalGridWidth = rowHeaderWidth + gridWidth

        // SCREEN banner
        let screenLabel =
            new Label(
                Text = "SCREEN",
                Location = Point(paddingX + rowHeaderWidth, screenTop),
                Size = Size(gridWidth, screenHeight),
                BackColor = screenBackColor,
                ForeColor = Color.White,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold)
            )
        this.Controls.Add(screenLabel)

        // Column headers (1-based)
        for c in 0 .. cols - 1 do
            let x = paddingX + rowHeaderWidth + c * (buttonWidth + gap)
            let colLbl =
                new Label(
                    Text = string (c + 1),
                    Location = Point(x, gridTop),
                    Size = Size(buttonWidth, colHeaderHeight),
                    TextAlign = ContentAlignment.MiddleCenter,
                    Font = new Font("Segoe UI", 9.0f, FontStyle.Bold),
                    ForeColor = headerForeColor
                )
            this.Controls.Add(colLbl)

        // Row headers (1-based + letter) and seat buttons
        for r in 0 .. rows - 1 do
            let y = gridTop + colHeaderHeight + r * (buttonHeight + gap)
            let rowLetter = char (int 'A' + r)
            let rowLbl =
                new Label(
                    Text = $"{r + 1} ({rowLetter})",
                    Location = Point(paddingX, y),
                    Size = Size(rowHeaderWidth - 6, buttonHeight),
                    TextAlign = ContentAlignment.MiddleRight,
                    Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                    ForeColor = headerForeColor
                )
            this.Controls.Add(rowLbl)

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
                        TabStop = false
                    )
                let rowIdx = r
                let colIdx = c
                btn.Click.Add(fun _ -> seatClickedEvent.Trigger(rowIdx, colIdx))
                seatButtons.[r, c] <- btn
                this.Controls.Add(btn)

        // Legend below the grid
        let legendY = gridTop + colHeaderHeight + rows * (buttonHeight + gap) + 16
        let legendStartX = paddingX + rowHeaderWidth
        let x1 = buildLegendItem legendStartX legendY availableColor "Available"
        let x2 = buildLegendItem x1 legendY reservedColor "Reserved"
        buildLegendItem x2 legendY selectedColor "Selected" |> ignore

        this.MinimumSize <- Size(paddingX * 2 + totalGridWidth, legendY + 36)
        repaintAll ()

    /// Updates button colors to match the supplied SeatGrid without recreating controls.
    member _.Refresh(grid: SeatGrid) : unit =
        lastGrid <- Some grid
        selectedSeats <- selectedSeats |> Set.filter (fun (r,c) -> r < Array2D.length1 grid && c < Array2D.length2 grid && grid.[r,c] = Available)
        repaintAll ()

    /// Highlights a zero-based seat in yellow as the currently selected seat.
    member _.SelectSeat(row: int, col: int) : unit =
        if row >= 0 && row < rows && col >= 0 && col < cols then
            selectedSeats <- Set.singleton (row, col)
            repaintAll ()

    member _.SelectSeats(seats: (int * int) list) : unit =
        selectedSeats <- seats |> Set.ofList |> Set.filter (fun (row,col) -> row >= 0 && row < rows && col >= 0 && col < cols)
        repaintAll ()

    /// Clears the highlighted seat selection.
    member _.ClearSelection() : unit =
        selectedSeats <- Set.empty
        repaintAll ()

    /// Raised when the user clicks a seat button, providing zero-based (row, col).
    [<CLIEvent>]
    member _.SeatClicked : IEvent<int * int> = seatClickedEvent.Publish
