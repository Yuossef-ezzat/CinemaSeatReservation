module SeatGridView

open System.Drawing
open System.Windows.Forms
open Types

type SeatGridView(rows: int, cols: int) as this =
    inherit Panel()

    let mutable grid: SeatGrid = Array2D.create rows cols Available
    let mutable selected = None
    let seatClicked = Event<int * int>()
    let seats = Array2D.init rows cols (fun _ _ -> new Button())

    let repaint () =
        for row in 0 .. rows - 1 do
            for col in 0 .. cols - 1 do
                let seat = seats.[row, col]
                seat.BackColor <-
                    if grid.[row, col] = Reserved then Color.IndianRed
                    elif selected = Some(row, col) then Color.Gold
                    else Color.LightGreen
                seat.FlatAppearance.BorderColor <-
                    if selected = Some(row, col) then Color.Gold else Color.Gray
                seat.FlatAppearance.BorderSize <-
                    if selected = Some(row, col) then 3 else 1

    let addLabel text x y width height color =
        let label = new Label(Text = text, Location = Point(x, y),
                              Size = Size(width, height), BackColor = color,
                              TextAlign = ContentAlignment.MiddleCenter)
        this.Controls.Add(label)

    do
        let width = max 300 (32 + cols * 42)
        this.Size <- Size(width, 110 + rows * 36)
        addLabel "SCREEN" 32 8 (cols * 42 - 4) 24 Color.LightGray

        for col in 0 .. cols - 1 do
            addLabel (string (col + 1)) (32 + col * 42) 38 38 20 Color.Transparent

        for row in 0 .. rows - 1 do
            addLabel (string (row + 1)) 0 (62 + row * 36) 28 32 Color.Transparent
            for col in 0 .. cols - 1 do
                let seat = seats.[row, col]
                seat.Name <- sprintf "Seat_%d_%d" row col
                seat.Location <- Point(32 + col * 42, 62 + row * 36)
                seat.Size <- Size(38, 32)
                seat.FlatStyle <- FlatStyle.Flat
                seat.UseVisualStyleBackColor <- false
                seat.Click.Add(fun _ ->
                    this.SelectSeat(row, col)
                    seatClicked.Trigger((row, col)))
                this.Controls.Add(seat)

        let y = 72 + rows * 36
        addLabel "Available" 0 y 96 26 Color.LightGreen
        addLabel "Reserved" 100 y 96 26 Color.IndianRed
        addLabel "Selected" 200 y 96 26 Color.Gold
        repaint ()

    member _.Refresh(newGrid: SeatGrid) =
        if Array2D.length1 newGrid <> rows || Array2D.length2 newGrid <> cols then
            invalidArg "newGrid" "Grid size must match the view."
        grid <- newGrid
        repaint ()

    member _.SelectSeat(row: int, col: int) =
        if row >= 0 && row < rows && col >= 0 && col < cols then
            selected <- Some(row, col)
            repaint ()

    member _.ClearSelection() =
        selected <- None
        repaint ()

    [<CLIEvent>]
    member _.SeatClicked = seatClicked.Publish
