namespace CinemaSeatReservation

open System
open System.Windows.Forms

module Program =

    [<EntryPoint; STAThread>]
    let main _argv =
        Application.EnableVisualStyles()
        Application.SetCompatibleTextRenderingDefault(false)
        Application.Run(MainForm.buildMainForm ())
        0
