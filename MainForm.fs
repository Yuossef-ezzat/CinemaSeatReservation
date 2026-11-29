namespace CinemaSeatReservation

open System.Drawing
open System.Windows.Forms

type MainForm() as this =
    inherit Form()

    do
        this.Text <- "Cinema Seat Reservation"
        this.StartPosition <- FormStartPosition.CenterScreen
        this.ClientSize <- Size(800, 450)
        this.MinimumSize <- Size(640, 360)

        let heading =
            new Label(
                Text = "Cinema Seat Reservation",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 20.0f, FontStyle.Bold)
            )

        this.Controls.Add(heading)
