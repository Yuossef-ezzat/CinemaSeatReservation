module SeatGridView

open System
open System.Drawing
open System.Drawing.Drawing2D
open System.Windows.Forms
open Types

type SeatGridView(rows: int, cols: int) as this =
    inherit Panel()

    // ── Palette ────────────────────────────────────────────────
    let availableColor  = Color.FromArgb(34,  197, 118)   // emerald
    let availableBorder = Color.FromArgb(22,  163,  95)
    let reservedColor   = Color.FromArgb(239,  68,  68)   // red
    let reservedBorder  = Color.FromArgb(185,  28,  28)
    let selectedColor   = Color.FromArgb(251, 191,  36)   // amber
    let selectedBorder  = Color.FromArgb(217, 119,   6)
    let screenNavy      = Color.FromArgb( 15,  23,  42)
    let screenBlue      = Color.FromArgb( 56, 112, 230)
    let headerText      = Color.FromArgb( 71,  85, 105)
    let legendText      = Color.FromArgb( 71,  85, 105)

    // ── Layout constants ───────────────────────────────────────
    let padX     = 24
    let rowHdr   = 52
    let scrTop   = 20
    let gridTop  = 100
    let legendH  = 42

    // unscaled (design-time) metrics
    let baseBtnW = 46
    let baseBtnH = 38
    let baseGap  = 7
    let baseScrH = 36
    let baseGridW = cols * baseBtnW + (cols - 1) * baseGap
    let baseGridH = rows * baseBtnH + (rows - 1) * baseGap

    // current (possibly scaled) metrics
    let mutable btnW = baseBtnW
    let mutable btnH = baseBtnH
    let mutable gap  = baseGap
    let mutable scrH = baseScrH

    // ── Fonts (two density tiers, created once) ────────────────
    let seatFontBig   = new Font("Segoe UI", 7.5f, FontStyle.Bold)
    let seatFontSmall = new Font("Segoe UI", 6.0f, FontStyle.Bold)
    let lblFontBig    = new Font("Segoe UI", 9.5f, FontStyle.Bold)
    let lblFontSmall  = new Font("Segoe UI", 7.0f, FontStyle.Bold)
    let colFontBig    = new Font("Segoe UI", 8.0f, FontStyle.Bold)
    let colFontSmall  = new Font("Segoe UI", 6.5f, FontStyle.Bold)
    let legFont       = new Font("Segoe UI", 8.5f)

    let seatClickedEvent  = Event<int * int>()
    let seatButtons       = Array2D.zeroCreate<Button> rows cols
    let mutable lastGrid  : SeatGrid option = None
    let mutable selectedSeats : Set<int * int> = Set.empty

    // ── Button appearance ──────────────────────────────────────
    let styleButton (btn: Button) (bg: Color) (border: Color) (fg: Color) (enabled: bool) =
        btn.BackColor <- bg
        btn.ForeColor <- fg
        btn.FlatAppearance.BorderColor <- border
        btn.FlatAppearance.BorderSize  <- 1
        btn.Enabled <- enabled
        btn.Cursor  <- if enabled then Cursors.Hand else Cursors.Default

    let seatState r c =
        let status =
            match lastGrid with
            | Some grid
                when r < Array2D.length1 grid && c < Array2D.length2 grid -> grid.[r, c]
            | _ -> Available
        status, Set.contains (r, c) selectedSeats

    let updateButtonAppearance r c =
        let btn = seatButtons.[r, c]
        let status, isSel = seatState r c
        match status, isSel with
        | Reserved, _       -> styleButton btn reservedColor   reservedBorder   Color.White                 false
        | Available, true   -> styleButton btn selectedColor   selectedBorder   (Color.FromArgb(40, 48, 65)) true
        | Available, false  -> styleButton btn availableColor  availableBorder  Color.White                 true

    let repaintAll () =
        for r in 0 .. rows - 1 do
            for c in 0 .. cols - 1 do
                updateButtonAppearance r c

    // ── Construction ───────────────────────────────────────────
    do
        this.BackColor   <- Color.White
        this.BorderStyle <- BorderStyle.None
        this.AutoScroll  <- false
        this.DoubleBuffered <- true
        this.Size        <- Size(720, 540)

        // ── Cinema screen ──
        let screenPanel =
            new Panel(
                Location  = Point(padX + rowHdr, scrTop),
                Size      = Size(baseGridW, baseScrH),
                BackColor = screenNavy
            )
        screenPanel.Paint.Add(fun e ->
            e.Graphics.SmoothingMode <- SmoothingMode.AntiAlias
            use br = new LinearGradientBrush(
                            screenPanel.ClientRectangle,
                            Color.FromArgb(24, 35, 58),
                            Color.FromArgb(32, 52, 90),
                            LinearGradientMode.Horizontal)
            e.Graphics.FillRectangle(br, screenPanel.ClientRectangle)
            use sf = new StringFormat(Alignment = StringAlignment.Center,
                                      LineAlignment = StringAlignment.Center)
            use font = new Font("Segoe UI", max 6.0f (float32 screenPanel.Height * 0.30f), FontStyle.Bold)
            use brush = new SolidBrush(Color.White)
            e.Graphics.DrawString("C I N E M A   S C R E E N",
                                   font, brush,
                                   RectangleF(0.0f, 0.0f,
                                              float32 screenPanel.Width,
                                              float32 screenPanel.Height),
                                   sf)
        )
        this.Controls.Add screenPanel

        // screen glow underline
        let glow =
            new Panel(
                Location  = Point(padX + rowHdr + 30, scrTop + baseScrH),
                Size      = Size(baseGridW - 60, 3),
                BackColor = screenBlue
            )
        this.Controls.Add glow

        // ── Column numbers ──
        let colLabels =
            Array.init cols (fun c ->
                let lbl =
                    new Label(
                        Text      = string (c + 1),
                        Location  = Point(0, 0),
                        Size      = Size(baseBtnW, 20),
                        TextAlign = ContentAlignment.MiddleCenter,
                        Font      = colFontBig,
                        ForeColor = Color.FromArgb(148, 163, 184)
                    )
                this.Controls.Add lbl
                lbl)

        // ── Row labels + seat buttons ──
        let rowLabels =
            Array.init rows (fun r ->
                let lbl =
                    new Label(
                        Text      = string (char (int 'A' + r)),
                        Location  = Point(padX, 0),
                        Size      = Size(rowHdr - 6, baseBtnH),
                        TextAlign = ContentAlignment.MiddleCenter,
                        Font      = lblFontBig,
                        ForeColor = Color.FromArgb(100, 116, 139)
                    )
                this.Controls.Add lbl
                lbl)

        for r in 0 .. rows - 1 do
            for c in 0 .. cols - 1 do
                let x = padX + rowHdr + c * (baseBtnW + baseGap)
                let y = gridTop + r * (baseBtnH + baseGap)
                let rowLetter = char (int 'A' + r)
                let btn =
                    new Button(
                        Text      = $"{rowLetter}{c + 1}",
                        Location  = Point(x, y),
                        Size      = Size(baseBtnW, baseBtnH),
                        FlatStyle = FlatStyle.Flat,
                        Font      = seatFontBig,
                        Cursor    = Cursors.Hand,
                        TabStop   = false,
                        BackColor = availableColor,
                        ForeColor = Color.White
                    )
                btn.FlatAppearance.BorderSize  <- 1
                btn.FlatAppearance.BorderColor <- availableBorder
                let ri = r
                let ci = c
                btn.Click.Add(fun _ -> seatClickedEvent.Trigger(ri, ci))
                btn.MouseEnter.Add(fun _ ->
                    let status, isSel = seatState ri ci
                    match status, isSel with
                    | Available, false -> btn.BackColor <- Color.FromArgb(167, 243, 208)
                    | Available, true  -> btn.BackColor <- Color.FromArgb(253, 224,  71)
                    | _ -> ())
                btn.MouseLeave.Add(fun _ -> updateButtonAppearance ri ci)
                seatButtons.[r, c] <- btn
                this.Controls.Add btn

        // ── Legend (docked at bottom, never scrolls) ──
        let legend =
            new FlowLayoutPanel(
                Dock          = DockStyle.Bottom,
                Height        = legendH,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents  = true,
                Padding       = Padding(padX + rowHdr + 4, 8, 0, 0),
                BackColor     = Color.White
            )

        let makeLegendItem caption color =
            let swatch =
                new Panel(
                    Location  = Point(0, 6),
                    Size      = Size(14, 14),
                    BackColor = Color.Transparent
                )
            swatch.Paint.Add(fun e ->
                e.Graphics.SmoothingMode <- SmoothingMode.AntiAlias
                use br = new SolidBrush(color)
                e.Graphics.FillEllipse(br, 0, 0, 13, 13)
            )
            let lbl =
                new Label(
                    Text      = caption,
                    Location  = Point(20, 3),
                    AutoSize  = true,
                    Font      = legFont,
                    ForeColor = legendText
                )
            let item =
                new Panel(
                    Size      = Size(20 + lbl.PreferredWidth + 20, 26),
                    BackColor = Color.Transparent
                )
            item.Controls.AddRange([| swatch :> Control; lbl :> Control |])
            item

        legend.Controls.Add(makeLegendItem "Available" availableColor)
        legend.Controls.Add(makeLegendItem "Reserved"  reservedColor)
        legend.Controls.Add(makeLegendItem "Selected"  selectedColor)
        this.Controls.Add legend

        // ── Responsive layout: scale seats to fit, no scrollbars ──
        let layout () =
            let availW = max 240 (this.ClientSize.Width  - padX * 2 - rowHdr - 8)
            let availH = max 140 (this.ClientSize.Height - gridTop - legendH - 14)
            let scale =
                min 1.0 (min (float availW / float baseGridW)
                             (float availH / float baseGridH))
            btnW <- max 22 (int (float baseBtnW * scale))
            btnH <- max 18 (int (float baseBtnH * scale))
            gap  <- max 3  (int (float baseGap  * scale))
            scrH <- max 22 (int (float baseScrH * scale))

            let gw = cols * btnW + (cols - 1) * gap
            let gh = rows * btnH + (rows - 1) * gap
            let dense = btnW < 38
            let sf    = if dense then seatFontSmall else seatFontBig
            let rf    = if dense then lblFontSmall  else lblFontBig
            let cf    = if dense then colFontSmall  else colFontBig

            // center the whole grid block (row labels + seats + screen) horizontally
            let blockW = rowHdr + gw
            let originX =
                padX + max 0 ((this.ClientSize.Width - padX * 2 - blockW) / 2)

            screenPanel.SetBounds(originX + rowHdr, scrTop, gw, scrH)
            screenPanel.Invalidate()
            let glowInset = max 10 (gw / 12)
            glow.SetBounds(originX + rowHdr + glowInset, scrTop + scrH,
                           max 20 (gw - 2 * glowInset), 3)

            for c in 0 .. cols - 1 do
                let x = originX + rowHdr + c * (btnW + gap)
                colLabels.[c].SetBounds(x, gridTop - max 24 (int (26.0 * scale)),
                                        btnW, max 14 (int (20.0 * scale)))
                colLabels.[c].Font <- cf

            for r in 0 .. rows - 1 do
                let y = gridTop + r * (btnH + gap)
                rowLabels.[r].SetBounds(originX, y, rowHdr - 6, btnH)
                rowLabels.[r].Font <- rf
                for c in 0 .. cols - 1 do
                    let x = originX + rowHdr + c * (btnW + gap)
                    seatButtons.[r, c].SetBounds(x, y, btnW, btnH)
                    seatButtons.[r, c].Font <- sf

        this.Resize.Add(fun _ -> layout())
        layout()
        repaintAll ()

    // ── Public API (logic unchanged) ──────────────────────────
    member _.Refresh(grid: SeatGrid) =
        lastGrid <- Some grid
        selectedSeats <-
            selectedSeats
            |> Set.filter (fun (r, c) ->
                r < Array2D.length1 grid &&
                c < Array2D.length2 grid &&
                grid.[r, c] = Available)
        repaintAll ()

    member _.SelectSeat(row, col) =
        if row >= 0 && row < rows && col >= 0 && col < cols then
            selectedSeats <- Set.singleton (row, col)
            repaintAll ()

    member _.SelectSeats(seats: (int * int) list) =
        selectedSeats <-
            seats
            |> Set.ofList
            |> Set.filter (fun (r, c) -> r >= 0 && r < rows && c >= 0 && c < cols)
        repaintAll ()

    member _.ClearSelection() =
        selectedSeats <- Set.empty
        repaintAll ()

    [<CLIEvent>]
    member _.SeatClicked : IEvent<int * int> = seatClickedEvent.Publish
