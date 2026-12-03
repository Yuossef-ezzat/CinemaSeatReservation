module SeatGridDemo

open System
open System.Drawing
open System.Windows.Forms
open Types
open SeatGridView

[<EntryPoint; STAThread>]
let main _ =
    Application.EnableVisualStyles()
    let grid: SeatGrid = Array2D.create 8 10 Available
    let view = new SeatGridView(8, 10)
    let seat row col = view.Controls.[sprintf "Seat_%d_%d" row col] :?> Button
    let first = seat 0 0
    let check condition = if not condition then failwith "Seat grid check failed."

    grid.[0, 0] <- Reserved
    view.Refresh(grid)
    check (first.BackColor = Color.IndianRed)
    check ((seat 0 1).BackColor = Color.LightGreen)
    view.SelectSeat(0, 1)
    check ((seat 0 1).BackColor = Color.Gold)
    check (grid.[0, 1] = Available)
    view.ClearSelection()
    check ((seat 0 1).BackColor = Color.LightGreen)
    grid.[0, 0] <- Available
    grid.[2, 3] <- Reserved
    grid.[5, 6] <- Reserved
    view.Refresh(grid)
    view.Refresh(grid)
    check (Object.ReferenceEquals(first, seat 0 0))
    check (first.BackColor = Color.LightGreen)
    check ((seat 2 3).BackColor = Color.IndianRed)
    view.SelectSeat(1, 1)
    printfn "Task 2 checks passed."

    use form = new Form(Text = "Task 2 - Seat Grid", ClientSize = Size(470, 420))
    form.Controls.Add(view)
    view.SeatClicked.Add(fun (row, col) ->
        form.Text <- sprintf "Selected row %d, column %d" (row + 1) (col + 1))
    Application.Run(form)
    0
