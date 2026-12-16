#r "C:/Program Files/dotnet/shared/Microsoft.WindowsDesktop.App/9.0.23/System.Windows.Forms.dll"
#r "C:/Program Files/dotnet/shared/Microsoft.WindowsDesktop.App/9.0.23/System.Drawing.Common.dll"
#r "../bin/Debug/net9.0-windows/CinemaSeatReservation.dll"

open System
open System.Drawing
open System.IO
open System.Threading
open System.Windows.Forms
open Types
open CinemaSeatReservation
open SeatGridView
open BookingPanel

let check name cond =
    if not cond then failwithf "FAILED: %s" name
    printfn "OK: %s" name

let runOnSta (action: unit -> unit) =
    let mutable caught : exn option = None
    let thread =
        Thread(ThreadStart(fun () ->
            try
                action ()
            with ex ->
                caught <- Some ex))
    thread.SetApartmentState(ApartmentState.STA)
    thread.Start()
    thread.Join()
    match caught with
    | Some ex -> raise ex
    | None -> ()

let rec allControls (control: Control) : seq<Control> =
    seq {
        yield control
        for child in Seq.cast<Control> control.Controls do
            yield! allControls child
    }

runOnSta (fun () ->
    let tempDir = Path.Combine(Path.GetTempPath(), "cinema_forms_test_" + Guid.NewGuid().ToString("N"))
    Directory.CreateDirectory tempDir |> ignore
    let csvPath = Path.Combine(tempDir, "tickets.csv")

    try
        let issuedTickets = ResizeArray<TicketDto>()
        use form = new MainForm((fun t -> issuedTickets.Add t), csvPath)
        form.ShowInTaskbar <- false
        form.Opacity <- 0.0
        form.Show()
        Application.DoEvents()
        let headerButtons =
            form.Controls
            |> Seq.cast<Control>
            |> Seq.collect (fun parent -> parent.Controls |> Seq.cast<Control>)
            |> Seq.choose (function :? Button as button -> Some button.Text | _ -> None)
            |> Set.ofSeq
        check "my bookings and my tickets buttons are visible" (Set.contains "MY BOOKINGS" headerButtons && Set.contains "MY TICKETS" headerButtons)

        let gridView = form.SeatGrid
        let panel = form.BookingInputPanel

        // Locate input controls inside BookingPanel (controls are nested in wrappers)
        let panelControls = allControls panel |> Seq.toList
        let textBoxes = panelControls |> Seq.choose (function :? TextBox as tb -> Some tb | _ -> None) |> Seq.toList
        let combo = panelControls |> Seq.pick (function :? ComboBox as cb -> Some cb | _ -> None)
        let bookBtn = panelControls |> Seq.pick (function :? Button as b -> Some b | _ -> None)
        let msgBar = panelControls |> Seq.pick (function :? Panel as p when p.Location.Y = 472 -> Some p | _ -> None)
        let msgLabel = msgBar.Controls |> Seq.cast<Control> |> Seq.pick (function :? Label as l -> Some l | _ -> None)

        let rowBox = textBoxes.[2]
        let colBox = textBoxes.[3]
        let nameBox = textBoxes.[0]
        let emailBox = textBoxes.[1]

        // 1) Invalid inputs do not issue a ticket and show red message
        rowBox.Text <- "abc"
        colBox.Text <- "1"
        nameBox.Text <- "User One"
        bookBtn.PerformClick()
        check "non-numeric row rejected" (issuedTickets.Count = 0 && msgLabel.ForeColor.R > msgLabel.ForeColor.G)

        rowBox.Text <- "9"
        colBox.Text <- "1"
        nameBox.Text <- "User One"
        bookBtn.PerformClick()
        check "out-of-range row rejected" (issuedTickets.Count = 0 && msgLabel.ForeColor.R > msgLabel.ForeColor.G)

        rowBox.Text <- "A"
        colBox.Text <- "1"
        nameBox.Text <- "   "
        bookBtn.PerformClick()
        check "empty name rejected" (issuedTickets.Count = 0 && msgLabel.ForeColor.R > msgLabel.ForeColor.G)

        // 2) Clicking seat A1 (row 0, col 0) populates 1-based inputs (1, 1) and turns seat yellow
        let seatButtons = gridView.Controls |> Seq.cast<Control> |> Seq.choose (function :? Button as b -> Some b | _ -> None) |> Seq.toList
        let a1Btn = seatButtons |> List.find (fun b -> b.Text = "A1")
        let initialColor = a1Btn.BackColor
        a1Btn.PerformClick()
        check "clicking A1 sets rowBox=A, colBox=1" (rowBox.Text = "A" && colBox.Text = "1")
        check "clicking A1 highlights seat yellow" (a1Btn.BackColor <> initialColor && a1Btn.BackColor.R > 200uy && a1Btn.BackColor.G > 180uy)

        // 3) Valid booking reserves A1, saves CSV, clears inputs, turns A1 red
        nameBox.Text <- "Ali, Jr."
        emailBox.Text <- "ali@example.com"
        bookBtn.PerformClick()
        let customerLines = File.ReadAllLines(Path.Combine(tempDir, "customer.csv"))
        let bookingLines = File.ReadAllLines(Path.Combine(tempDir, "bookings.csv"))
        check "customer saved with generated ID and email" (customerLines.Length = 2 && customerLines.[1].StartsWith("CUST-") && customerLines.[1].EndsWith(",ali@example.com"))
        check "booking saved and linked to customer" (bookingLines.Length = 2 && bookingLines.[1].Contains(customerLines.[1].Split(',').[0]))
        check "ticket saved in the requested CSV" (File.ReadAllLines(csvPath).Length = 2)
        check "valid booking issues 1 ticket" (issuedTickets.Count = 1)
        check "ticket has 0-based row=0, col=0" (issuedTickets.[0].Row = 0 && issuedTickets.[0].Col = 0)
        check "inputs cleared after booking" (rowBox.Text = "" && colBox.Text = "" && nameBox.Text = "")
        check "A1 button turns red after booking" (a1Btn.BackColor.R > 200uy && a1Btn.BackColor.G < 80uy)
        check "summary updated to 79 available / 1 reserved" (form.SummaryText.Contains("✓79") && form.SummaryText.Contains("✗1"))

        // 4) Double booking same seat fails with red error and issues no ticket
        rowBox.Text <- "A"
        colBox.Text <- "1"
        nameBox.Text <- "Second User"
        bookBtn.PerformClick()
        check "double booking rejected" (issuedTickets.Count = 1 && msgLabel.ForeColor.R > msgLabel.ForeColor.G)
        check "same email does not create another customer" (File.ReadAllLines(Path.Combine(tempDir, "customer.csv")).Length = 2)


        // 5) Switching showtime shows independent grid (A1 is still green/available in 03:00 PM)
        combo.SelectedIndex <- 1
        check "second showtime starts with 80 available" (form.SummaryText.Contains("✓80") && form.SummaryText.Contains("✗0"))
        check "A1 is green in second showtime" (a1Btn.BackColor.G > 140uy && a1Btn.BackColor.R < 80uy)

        // 6) Reopening MainForm restores reserved seat from CSV
        use reopened = new MainForm((fun _ -> ()), csvPath)
        reopened.ShowInTaskbar <- false
        reopened.Opacity <- 0.0
        reopened.Show()
        Application.DoEvents()
        let headerButtons =
            form.Controls
            |> Seq.cast<Control>
            |> Seq.collect (fun parent -> parent.Controls |> Seq.cast<Control>)
            |> Seq.choose (function :? Button as button -> Some button.Text | _ -> None)
            |> Set.ofSeq
        check "my bookings and my tickets buttons are visible" (Set.contains "MY BOOKINGS" headerButtons && Set.contains "MY TICKETS" headerButtons)
        let reopenedButtons = reopened.SeatGrid.Controls |> Seq.cast<Control> |> Seq.choose (function :? Button as b -> Some b | _ -> None) |> Seq.toList
        let reopenedA1 = reopenedButtons |> List.find (fun b -> b.Text = "A1")
        check "reopened form restores summary Reserved: 1" (reopened.SummaryText.Contains("✗1"))
        check "reopened form renders A1 in red" (reopenedA1.BackColor.R > 200uy && reopenedA1.BackColor.G < 80uy)

        printfn "Forms integration checks passed."
    finally
        if Directory.Exists tempDir then
            Directory.Delete(tempDir, true)
)
