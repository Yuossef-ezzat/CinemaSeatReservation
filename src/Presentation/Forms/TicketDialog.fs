module TicketDialog

open System
open System.Drawing
open System.Windows.Forms
open Types

/// Displays a modal confirmation dialog with the formatted ticket receipt.
let show (ticket: Ticket) : unit =
    use dialog =
        new Form(
            Text = "Ticket Confirmation",
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            ClientSize = Size(440, 310),
            BackColor = Color.White
        )

    let banner =
        new Label(
            Text = "Booking Confirmed!",
            Dock = DockStyle.Top,
            Height = 44,
            BackColor = Color.FromArgb(25, 135, 84),
            ForeColor = Color.White,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 12.0f, FontStyle.Bold)
        )

    let receiptBox =
        new TextBox(
            Location = Point(20, 60),
            Size = Size(400, 185),
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Font = new Font("Consolas", 10.0f),
            BackColor = Color.FromArgb(248, 249, 250),
            BorderStyle = BorderStyle.FixedSingle,
            Text = TicketFactory.formatTicket ticket,
            TabStop = false
        )

    let closeButton =
        new Button(
            Text = "Close",
            Location = Point(160, 258),
            Size = Size(120, 36),
            DialogResult = DialogResult.OK,
            BackColor = Color.FromArgb(13, 110, 253),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 10.0f, FontStyle.Bold),
            Cursor = Cursors.Hand
        )

    closeButton.FlatAppearance.BorderSize <- 0
    dialog.AcceptButton <- closeButton
    dialog.CancelButton <- closeButton

    dialog.Controls.Add(receiptBox)
    dialog.Controls.Add(closeButton)
    dialog.Controls.Add(banner)

    dialog.ShowDialog() |> ignore

/// Displays all tickets from one multi-seat booking in a single confirmation window.
let showMany (tickets: Ticket list) : unit =
    match tickets with
    | [] -> ()
    | [ ticket ] -> show ticket
    | _ ->
        use dialog =
            new Form(
                Text = "Booking Confirmation",
                StartPosition = FormStartPosition.CenterScreen,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                ClientSize = Size(520, 460),
                BackColor = Color.White
            )
        let banner =
            new Label(
                Text = $"Booking Confirmed — {tickets.Length} seats",
                Dock = DockStyle.Top,
                Height = 44,
                BackColor = Color.FromArgb(25, 135, 84),
                ForeColor = Color.White,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 12.0f, FontStyle.Bold)
            )
        let receiptBox =
            new TextBox(
                Location = Point(20, 60),
                Size = Size(480, 330),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Font = new Font("Consolas", 9.5f),
                BackColor = Color.FromArgb(248, 249, 250),
                BorderStyle = BorderStyle.FixedSingle,
                Text = (tickets |> List.map TicketFactory.formatTicket |> String.concat (Environment.NewLine + Environment.NewLine)),
                TabStop = false
            )
        let closeButton =
            new Button(
                Text = "Close",
                Location = Point(200, 405),
                Size = Size(120, 36),
                DialogResult = DialogResult.OK,
                BackColor = Color.FromArgb(13, 110, 253),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10.0f, FontStyle.Bold),
                Cursor = Cursors.Hand
            )
        closeButton.FlatAppearance.BorderSize <- 0
        dialog.AcceptButton <- closeButton
        dialog.CancelButton <- closeButton
        dialog.Controls.Add(receiptBox)
        dialog.Controls.Add(closeButton)
        dialog.Controls.Add(banner)
        dialog.ShowDialog() |> ignore
