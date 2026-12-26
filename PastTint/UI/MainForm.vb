Imports System.Drawing
Imports System.IO
Imports System.Threading
Imports System.Threading.Tasks
Imports System.Windows.Forms

Public Class MainForm
    Inherits Form

    Private ReadOnly _set As AppSettings
    Private ReadOnly _photos As List(Of Photo)
    Private _photo As Photo
    Private _job As CancellationTokenSource
    Private _closeAfter As Boolean
    Private _filling As Boolean
    Private _loading As Integer
    Private _ready As Boolean
    Private _took As New Dictionary(Of Photo, String)
    Public Property Rebuild As Boolean

    Private ReadOnly _side As New Panel, _open As Btn, _settings As Btn, _list As New PhotoList, _card As New JobCard, _count As New Label, _allBox As New Panel, _all As Btn
    Private ReadOnly _main As New Panel, _view As New Panel, _empty As New EmptyView, _canvas As New Canvas, _bar As New Panel, _strip As New Panel, _status As New Label, _memory As New Label
    Private ReadOnly _tools As New Dictionary(Of Tool, Btn)
    Private ReadOnly _undo As Btn, _redo As Btn, _left As Btn, _right As Btn, _compare As Btn, _fit As Btn
    Private ReadOnly _size As New Slider, _swatches As New SwatchBar, _smart As Btn, _eraser As Btn, _hint As New Label, _autoCrop As Btn, _doCrop As Btn, _noCrop As Btn
    Private ReadOnly _panel As New Panel, _steps As New Panel, _go As Btn, _save As Btn
    Private ReadOnly _colour As StepCard, _sizes As StepCard, _note As New Label
    Private ReadOnly _scale As New Choice, _sat As New Slider, _warm As New Slider
    Private ReadOnly _tips As New ToolTip With {.InitialDelay = 500, .ReshowDelay = 100}

    Private ReadOnly _memTimer As New System.Windows.Forms.Timer With {.Interval = 500}
    Private _memBusy As Boolean, _peak As MemoryUse

    Public Sub New(settings As AppSettings, Optional photos As List(Of Photo) = Nothing)
        _set = settings
        _photos = If(photos, New List(Of Photo))
        AutoScaleMode = AutoScaleMode.None
        Text = "PastTint"
        Icon = Theme.AppIcon()
        Font = Theme.F(9.5F)
        BackColor = Theme.Back
        ForeColor = Theme.Ink
        KeyPreview = True
        AllowDrop = True
        DoubleBuffered = True
        Dim area = Screen.PrimaryScreen.WorkingArea
        MinimumSize = New Size(Math.Min(Dip(1200), area.Width), Math.Min(Dip(680), area.Height))
        Size = New Size(Math.Min(area.Width, Math.Max(MinimumSize.Width, If(settings.WindowW > 0, settings.WindowW, Dip(1360)))),
                        Math.Min(area.Height, Math.Max(MinimumSize.Height, If(settings.WindowH > 0, settings.WindowH, Dip(840)))))
        StartPosition = FormStartPosition.CenterScreen
        If settings.Maximized Then WindowState = FormWindowState.Maximized

        ' ---------- left: photos ----------
        _side.Dock = DockStyle.Left
        _side.Width = Dip(240)
        _side.BackColor = Theme.Panel
        Dim brand As New Panel With {.Dock = DockStyle.Top, .Height = Dip(62), .BackColor = Theme.Panel}
        Dim logo = Theme.Logo(Dip(34))
        AddHandler brand.Paint, Sub(s, e)
                                    e.Graphics.DrawImage(logo, Dip(14), Dip(14))
                                    Theme.Text(e.Graphics, "PastTint", Theme.F(14, True), New Rectangle(Dip(56), Dip(10), Dip(130), Dip(42)), Theme.Ink, LeftText)
                                End Sub
        _settings = New Btn("", "gear", Look.Ghost) With {.Width = Dip(36)}
        _settings.Location = New Point(_side.Width - Dip(46), Dip(13))
        brand.Controls.Add(_settings)
        Dim openBox As New Panel With {.Dock = DockStyle.Top, .Height = Dip(52), .BackColor = Theme.Panel, .Padding = New Padding(Dip(14), Dip(4), Dip(14), Dip(10))}
        _open = New Btn(Lang.T("Άνοιγμα φωτογραφιών", "Open photos"), "plus") With {.Dock = DockStyle.Fill}
        openBox.Controls.Add(_open)
        _count.Dock = DockStyle.Top
        _count.Height = Dip(28)
        _count.Font = Theme.F(8.5F, True)
        _count.ForeColor = Theme.Dim_
        _count.Padding = New Padding(Dip(16), Dip(6), 0, 0)
        _list.Dock = DockStyle.Fill
        _list.BackColor = Theme.Panel
        _card.Dock = DockStyle.Bottom
        _card.Visible = False
        _allBox.Dock = DockStyle.Bottom
        _allBox.Height = Dip(56)
        _allBox.BackColor = Theme.Panel
        _allBox.Padding = New Padding(Dip(14), Dip(8), Dip(14), Dip(12))
        _all = New Btn(Lang.T("Όλες μαζί", "All at once"), "photos") With {.Dock = DockStyle.Fill}
        _allBox.Controls.Add(_all)
        _side.Controls.Add(_list)
        _side.Controls.Add(_allBox)
        _side.Controls.Add(_card)
        _side.Controls.Add(_count)
        _side.Controls.Add(openBox)
        _side.Controls.Add(brand)

        ' ---------- top: tools ----------
        _bar.Dock = DockStyle.Top
        _bar.Height = Dip(54)
        _bar.BackColor = Theme.Back
        For Each tl In {(Tool.Move, "move"), (Tool.Original, "patch"), (Tool.Paint, "brush"), (Tool.Crop, "crop")}
            _tools(tl.Item1) = New Btn("", tl.Item2) With {.Width = Dip(40)}
        Next
        _undo = New Btn("", "undo") : _redo = New Btn("", "redo") : _left = New Btn("", "left") : _right = New Btn("", "right")
        _compare = New Btn(Lang.T("Πριν / μετά", "Before / after"), "compare") With {.Checked = True}
        _fit = New Btn("100%", "fit")
        _fit.Width = Dip(86)
        Dim x = Dip(16)
        For Each b In {_tools(Tool.Move), _tools(Tool.Original), _tools(Tool.Paint), Nothing, _tools(Tool.Crop), _left, _right, Nothing, _undo, _redo, Nothing, _compare, _fit}
            If b Is Nothing Then x += Dip(8) : Continue For
            If b.Text = "" Then b.Width = Dip(38)
            b.Location = New Point(x, Dip(9))
            _bar.Controls.Add(b)
            x = b.Right + Dip(3)
        Next

        ' ---------- below: settings of the tool ----------
        _strip.Dock = DockStyle.Top
        _strip.BackColor = Theme.Panel
        _strip.Visible = False
        _size.Caption = Lang.T("Μέγεθος", "Size") : _size.Minimum = 6 : _size.Maximum = 200 : _size.StepSize = 2 : _size.DefaultValue = 40
        _size.Format = Function(v) CInt(v).ToString()
        _size.Value = 40
        _smart = New Btn(Lang.T("Μένει στο ίδιο αντικείμενο", "Stay on the object")) With {.Checked = True}
        _eraser = New Btn(Lang.T("Γόμα", "Eraser"), "eraser")
        _autoCrop = New Btn(Lang.T("Χωρίς περιθώρια", "Remove borders"), "magic")
        _doCrop = New Btn(Lang.T("Περικοπή", "Crop"), "check", Look.Primary)
        _noCrop = New Btn(Lang.T("Άκυρο", "Cancel"))
        _hint.AutoSize = False
        _hint.UseMnemonic = False
        _hint.ForeColor = Theme.Dim_
        _hint.TextAlign = ContentAlignment.MiddleLeft
        _hint.AutoEllipsis = True
        For Each c In New Control() {_size, _swatches, _smart, _eraser, _autoCrop, _doCrop, _noCrop, _hint}
            _strip.Controls.Add(c)
        Next
        AddHandler _strip.Resize, Sub() LayoutStrip()

        ' ---------- middle ----------
        _main.Dock = DockStyle.Fill
        _main.BackColor = Theme.Back
        _canvas.Dock = DockStyle.Fill
        _status.Dock = DockStyle.Bottom
        _status.Height = Dip(28)
        _status.ForeColor = Theme.Dim_
        _status.Font = Theme.F(8.5F)
        _status.TextAlign = ContentAlignment.MiddleLeft
        _status.Padding = New Padding(Dip(16), 0, Dip(8), 0)
        _status.UseMnemonic = False
        _status.AutoEllipsis = True
        _memory.ForeColor = Theme.Dim_
        _memory.Font = Theme.F(8.5F)
        _memory.TextAlign = ContentAlignment.MiddleRight
        _memory.Padding = New Padding(0, 0, Dip(12), 0)
        _memory.UseMnemonic = False
        _memory.AutoEllipsis = True
        AddHandler _memTimer.Tick, Sub() ReadMemory()
        _empty.Dock = DockStyle.Fill
        _view.Dock = DockStyle.Fill
        _view.BackColor = Theme.Back
        _view.Visible = False
        For Each c In New Control() {_bar, _strip, _canvas, _status, _memory}
            c.Dock = DockStyle.None
            _view.Controls.Add(c)
        Next
        AddHandler _view.Resize, Sub() LayoutView()
        _main.Controls.Add(_view)
        _main.Controls.Add(_empty)

        ' ---------- right: steps ----------
        _panel.Dock = DockStyle.Right
        _panel.Width = Dip(296)
        _panel.BackColor = Theme.Panel
        _steps.Dock = DockStyle.Fill
        _steps.AutoScroll = True
        _steps.BackColor = Theme.Panel
        AddHandler _steps.HandleCreated, Sub() Theme.Native(_steps)
        Dim percent As Func(Of Double, String) = Function(v) CInt(v * 100) & "%"
        ' room for the scroll bar on small screens
        Dim cw = _panel.Width - SystemInformation.VerticalScrollBarWidth
        _colour = New StepCard(Lang.T("Χρώμα", "Colour"), "drop", cw)
        Prepare(_sat, Lang.T("Ένταση χρώματος", "Colour strength"), 0, 1.6, 1, percent)
        Prepare(_warm, Lang.T("Ψυχρό – θερμό", "Cool – warm"), -1, 1, 0, Function(v) If(v > 0.004, "+", "") & CInt(v * 100))
        _colour.AddRow(_sat, 40) : _colour.AddRow(_warm, 40)
        _sizes = New StepCard(Lang.T("Μέγεθος", "Size"), "zoom", cw, False)
        _scale.Add("1", Lang.T("Αρχικό μέγεθος", "Original size")) : _scale.Add("2", Lang.T("Διπλάσιο (2×)", "Double (2×)")) : _scale.Add("4", Lang.T("Τετραπλάσιο (4×)", "Four times (4×)"))
        _sizes.AddRow(_scale, 32)
        Dim y = 0
        For Each c In {_colour, _sizes}
            c.Location = New Point(0, y)
            _steps.Controls.Add(c)
            y += c.Height
        Next
        _note.Text = Lang.T("Το AI ξανασχεδιάζει ολόκληρη τη φωτογραφία. Σύγκρινε πρόσωπα και λεπτομέρειες με το πρωτότυπο. Ό,τι άλλαξε, το φέρνεις πίσω με το πινέλο επαναφοράς.", "The AI redraws the whole photo. Compare faces and details with the original. Whatever it changed, you can bring back with the original brush.")
        _note.Font = Theme.F(8.5F)
        _note.ForeColor = Theme.Dim_
        _note.UseMnemonic = False
        _note.Bounds = New Rectangle(Dip(16), y + Dip(14), cw - Dip(32), Dip(110))
        _steps.Controls.Add(_note)
        Dim foot As New Panel With {.Dock = DockStyle.Bottom, .Height = Dip(110), .BackColor = Theme.Panel}
        _go = New Btn(Lang.T("Αποκατάσταση", "Restore"), "magic", Look.Primary) With {.Bounds = New Rectangle(Dip(16), Dip(10), _panel.Width - Dip(32), Dip(42))}
        _save = New Btn(Lang.T("Αποθήκευση", "Save"), "export") With {.Bounds = New Rectangle(Dip(16), Dip(60), _panel.Width - Dip(32), Dip(38))}
        foot.Controls.Add(_go)
        foot.Controls.Add(_save)
        _panel.Controls.Add(_steps)
        _panel.Controls.Add(foot)

        Controls.Add(_main)
        Controls.Add(_panel)
        Controls.Add(_side)

        ' ---------- events ----------
        AddHandler _open.Click, Sub() PickFiles()
        AddHandler _empty.Click, Sub() PickFiles()
        AddHandler _settings.Click, Sub() ShowSettings()
        AddHandler _list.SelectedIndexChanged, Sub()
                                                    Dim p = TryCast(_list.SelectedItem, Photo)
                                                    If p IsNot Nothing AndAlso p IsNot _photo Then ShowPhoto(p)
                                                    _list.Invalidate()
                                                End Sub
        AddHandler _list.MouseUp, AddressOf ListMenu
        AddHandler _card.CancelClicked, Sub() _job?.Cancel()
        AddHandler _all.Click, Sub() RunAll()
        For Each tl In _tools
            Dim k = tl.Key
            AddHandler tl.Value.Click, Sub() SetTool(k)
        Next
        AddHandler _undo.Click, Sub() StepBack(True)
        AddHandler _redo.Click, Sub() StepBack(False)
        AddHandler _left.Click, Sub() Turn(3)
        AddHandler _right.Click, Sub() Turn(1)
        AddHandler _compare.Click, Sub()
                                       _compare.Checked = Not _compare.Checked
                                       _canvas.Compare = _compare.Checked
                                   End Sub
        AddHandler _fit.Click, Sub() _canvas.FitView()
        AddHandler _canvas.ViewChanged, Sub() UpdateZoom()
        AddHandler _size.Moved, Sub()
                                    _canvas.BrushSize = Dip(_size.Value)
                                    _canvas.Invalidate()
                                End Sub
        AddHandler _swatches.Picked, Sub()
                                         _canvas.BrushColor = _swatches.Value
                                         SetEraser(False)
                                     End Sub
        AddHandler _canvas.ColorPicked, Sub()
                                            _swatches.Value = _canvas.BrushColor
                                            SetEraser(False)
                                        End Sub
        AddHandler _smart.Click, Sub()
                                     _smart.Checked = Not _smart.Checked
                                     _canvas.Smart = _smart.Checked
                                 End Sub
        AddHandler _eraser.Click, Sub() SetEraser(Not _eraser.Checked)
        AddHandler _autoCrop.Click, Sub() AutoCrop()
        AddHandler _doCrop.Click, Sub() DoCrop()
        AddHandler _noCrop.Click, Sub() SetTool(Tool.Move)
        AddHandler _canvas.StrokeStarting, Sub() _photo.History.Begin(_photo.Work, _canvas.Tool = Tool.Original, _canvas.Tool = Tool.Paint)
        AddHandler _canvas.StrokeDone, Sub()
                                           _photo.History.Commit(_photo.Work)
                                           Changed()
                                       End Sub
        For Each s In {_sat, _warm}
            AddHandler s.Moved, Sub() ReadControls()
            AddHandler s.Released, Sub() _set.Save()
        Next
        AddHandler _colour.Switch.Toggled, Sub() ReadControls()
        AddHandler _scale.Changed, Sub() ReadControls()
        AddHandler _go.Click, Sub() RunOne()
        AddHandler _save.Click, Sub() SaveOne()
        For Each tp In {(DirectCast(_tools(Tool.Move), Control), Lang.T("Μετακίνηση. Ροδέλα: ζουμ, διπλό κλικ: όλη η φωτογραφία.", "Move. Wheel: zoom, double click: whole photo.")),
                       (_tools(Tool.Original), Lang.T("Επαναφορά του πρωτοτύπου: βάψε ό,τι άλλαξε το AI ενώ δεν έπρεπε", "Bring back the original: paint what the AI should not have changed")),
                       (_tools(Tool.Paint), Lang.T("Πινέλο χρώματος", "Colour brush")), (_tools(Tool.Crop), Lang.T("Περικοπή", "Crop")),
                       (_left, Lang.T("Στροφή αριστερά", "Turn left")), (_right, Lang.T("Στροφή δεξιά", "Turn right")),
                       (_undo, Lang.T("Αναίρεση (Ctrl+Z)", "Undo (Ctrl+Z)")), (_redo, Lang.T("Επανάληψη (Ctrl+Y)", "Redo (Ctrl+Y)")),
                       (_compare, Lang.T("Σύρε τη γραμμή για σύγκριση. Κράτα πατημένο το Space για το πρωτότυπο.", "Drag the line to compare. Hold Space to see the original.")),
                       (_fit, Lang.T("Όλη η φωτογραφία στο παράθυρο", "Fit the photo in the window")), (_settings, Lang.T("Ρυθμίσεις", "Settings")),
                       (_smart, Lang.T("Το χρώμα πιάνει μόνο σε σημεία με παρόμοια φωτεινότητα", "Only parts of similar brightness take the colour")),
                       (_swatches, Lang.T("Δεξί κλικ στη φωτογραφία: παίρνει το χρώμα από εκεί", "Right click on the photo picks the colour there")),
                       (_all, Lang.T("Αποκατάσταση και αποθήκευση όλων των φωτογραφιών της λίστας", "Restore and save every photo in the list"))}
            _tips.SetToolTip(tp.Item1, tp.Item2)
            If tp.Item1.Text = "" Then tp.Item1.AccessibleName = tp.Item2
        Next
        _canvas.BrushSize = Dip(40)
        _canvas.BrushColor = _swatches.Value
        _canvas.Compare = True
        SetTool(Tool.Move)
        For Each p In _photos : _list.Items.Add(p) : Next
        ShowRecipe(_set.Recipe)
        If _photos.Count > 0 Then _list.SelectedIndex = 0
        UpdateAll()
        _ready = True
    End Sub

    Public ReadOnly Property Photos As List(Of Photo)
        Get
            Return _photos
        End Get
    End Property

    Private Sub Prepare(s As Slider, caption As String, lo As Double, hi As Double, def As Double, format As Func(Of Double, String))
        s.Caption = caption : s.Minimum = lo : s.Maximum = hi : s.DefaultValue = def : s.Format = format
        s.StepSize = 0.05
    End Sub

    Private ReadOnly Property Busy As Boolean
        Get
            Return _job IsNot Nothing
        End Get
    End Property

    Private Function CurrentWork() As Work
        Return _photo?.Work
    End Function

    ' ---------- opening ----------

    Private Sub PickFiles()
        If Busy Then Return
        Using d As New OpenFileDialog With {.Multiselect = True, .Title = Lang.T("Άνοιγμα φωτογραφιών", "Open photos"),
                                            .Filter = Lang.T("Φωτογραφίες", "Photos") & "|" & String.Join(";", PhotoFiles.Extensions.Select(Function(e) "*" & e)) & "|" & Lang.T("Όλα τα αρχεία", "All files") & "|*.*"}
            If d.ShowDialog(Me) = DialogResult.OK Then AddFiles(d.FileNames)
        End Using
    End Sub

    Public Sub AddFiles(files As String())
        If Busy Then Return
        Dim all As New List(Of String)
        For Each f In files
            If Directory.Exists(f) Then
                Try
                    all.AddRange(Directory.GetFiles(f).Where(Function(n) PhotoFiles.Extensions.Contains(Path.GetExtension(n).ToLowerInvariant())).OrderBy(Function(n) n, StringComparer.CurrentCultureIgnoreCase))
                Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
                    Log.Write("Folder " & f, ex)
                End Try
            ElseIf File.Exists(f) Then
                all.Add(f)
            End If
        Next
        Dim first As Photo = Nothing
        For Each f In all
            Dim known = _photos.FirstOrDefault(Function(p) p.File.Equals(f, StringComparison.OrdinalIgnoreCase))
            If known Is Nothing Then
                known = New Photo With {.File = f}
                _photos.Add(known)
                _list.Items.Add(known)
            End If
            If first Is Nothing Then first = known
        Next
        If first IsNot Nothing Then _list.SelectedItem = first
        If files.Length > 0 AndAlso all.Count = 0 Then MsgDialog.Info(Me, Lang.T("Δεν βρέθηκαν φωτογραφίες", "No photos found"), Lang.T("Ανοίγουν αρχεία JPG, PNG, TIFF, BMP και GIF.", "JPG, PNG, TIFF, BMP and GIF files can be opened."))
        UpdateAll()
        LoadThumbs()
    End Sub

    Private Async Sub LoadThumbs()
        If _loading > 0 Then _loading = 2 : Return
        Do
            _loading = 1
            For Each p In _photos.ToList()
                If p.Thumb IsNot Nothing OrElse p.State = PhotoState.Failed Then Continue For
                Dim size = Dip(46)
                Try
                    p.Thumb = Await Task.Run(Function() PhotoFiles.MakeThumb(PhotoFiles.Load(p.File), size))
                Catch ex As Exception
                    p.State = PhotoState.Failed
                    Log.Write("Could not open " & Path.GetFileName(p.File), ex)
                End Try
                If IsDisposed Then Return
                _list.Invalidate()
            Next
        Loop While _loading = 2
        _loading = 0
    End Sub

    Private Sub ShowPhoto(p As Photo)
        If p.Work Is Nothing Then
            Cursor = Cursors.WaitCursor
            Try
                Dim pic = PhotoFiles.Load(p.File)
                p.Work = New Work(pic, _set.Recipe)
                If p.Thumb Is Nothing Then p.Thumb = PhotoFiles.MakeThumb(pic, Dip(46))
                If p.State = PhotoState.Failed Then p.State = PhotoState.Waiting
            Catch ex As Exception
                p.State = PhotoState.Failed
                Log.Write("Could not open " & Path.GetFileName(p.File), ex)
            Finally
                Cursor = Cursors.Default
            End Try
        End If
        _photo = p
        ' results of photos seen long ago are freed; what was painted stays
        Dim heavy = _photos.Where(Function(q) q IsNot p AndAlso q.Work IsNot Nothing AndAlso q.Work.HasResult AndAlso q.State = PhotoState.Saved).ToList()
        For i = 0 To heavy.Count - 4 : heavy(i).Work.Drop() : Next
        _canvas.Work = p.Work
        SetTool(If(_canvas.Tool = Tool.Crop, Tool.Move, _canvas.Tool))
        If p.Work IsNot Nothing Then ShowRecipe(p.Work.Recipe)
        UpdateAll()
    End Sub

    Private Sub ListMenu(sender As Object, e As MouseEventArgs)
        If e.Button <> MouseButtons.Right OrElse Busy Then Return
        Dim i = _list.IndexFromPoint(e.Location)
        If i < 0 OrElse i >= _list.Items.Count Then Return
        _list.SelectedIndex = i
        Dim m As New ContextMenuStrip With {.ShowImageMargin = False}
        m.Items.Add(Lang.T("Άνοιγμα φακέλου", "Open folder"), Nothing, Sub() Shell_.Open(Path.GetDirectoryName(_photo.File)))
        m.Items.Add(Lang.T("Από την αρχή", "Start over"), Nothing, Sub() StartOver())
        m.Items.Add(Lang.T("Αφαίρεση από τη λίστα", "Remove from the list"), Nothing, Sub() RemovePhoto())
        Theme.StyleMenu(m)
        AddHandler m.Closed, Sub() BeginInvoke(Sub() m.Dispose())
        m.Show(_list, e.Location)
    End Sub

    Private Function MayLose(p As Photo) As Boolean
        If p.State <> PhotoState.Restored AndAlso Not p.Touched Then Return True
        Return MsgDialog.Ask(Me, Lang.T("Οι αλλαγές δεν έχουν αποθηκευτεί", "The changes are not saved"), Lang.T("Αν συνεχίσεις, θα χαθούν: ", "If you continue they are lost: ") & p.Name, Lang.T("Συνέχεια", "Continue"), True)
    End Function

    Private Sub StartOver()
        Dim p = _photo
        If p Is Nothing OrElse Not MayLose(p) Then Return
        Dim i = _photos.IndexOf(p)
        Dim fresh As New Photo With {.File = p.File, .Thumb = p.Thumb}
        _photos(i) = fresh
        _photo = Nothing
        _list.Items(i) = fresh
        _list.SelectedIndex = -1
        _list.SelectedIndex = i
    End Sub

    Private Sub RemovePhoto()
        Dim p = _photo
        If p Is Nothing OrElse Busy OrElse Not MayLose(p) Then Return
        Dim i = _photos.IndexOf(p)
        _photo = Nothing
        _photos.RemoveAt(i)
        _list.Items.RemoveAt(i)
        If _photos.Count > 0 Then
            _list.SelectedIndex = Math.Min(i, _photos.Count - 1)
        Else
            _canvas.Work = Nothing
        End If
        UpdateAll()
    End Sub

    ' ---------- settings of the steps ----------

    Private Sub ShowRecipe(r As Recipe)
        _filling = True
        _scale.Value = r.Scale.ToString()
        _colour.Switch.IsOn = r.Colorize : _sat.Value = r.Saturation : _warm.Value = r.Warmth
        _filling = False
    End Sub

    Private Sub ReadControls()
        If _filling Then Return
        Dim w = CurrentWork()
        Dim r = If(w Is Nothing, _set.Recipe, w.Recipe)
        If w IsNot Nothing AndAlso _scale.Value <> "1" Then
            Dim k = CLng(Integer.Parse(_scale.Value))
            If k * k * w.Source.W * w.Source.H > 100000000L Then
                MsgDialog.Info(Me, Lang.T("Πολύ μεγάλο αποτέλεσμα", "The result would be too large"), Lang.T($"Η φωτογραφία είναι ήδη {w.Source.W} × {w.Source.H}. Διάλεξε μικρότερη μεγέθυνση.", $"The photo already has {w.Source.W} × {w.Source.H} pixels. Choose a smaller size."))
                _scale.Value = r.Scale.ToString()
            End If
        End If
        r.Scale = Integer.Parse(_scale.Value)
        r.Colorize = _colour.Switch.IsOn : r.Saturation = _sat.Value : r.Warmth = _warm.Value
        If r IsNot _set.Recipe Then
            ' the next photos start with the same settings
            Dim old = _set.Recipe
            _set.Recipe = r.Copy()
            If w.OwnColours Then _set.Recipe.Colorize = old.Colorize
            If w.Small Then _set.Recipe.Scale = old.Scale
        End If
        If _photo IsNot Nothing AndAlso _photo.State = PhotoState.Saved Then _photo.State = PhotoState.Restored
        _canvas.Redraw()
        UpdateAll()
    End Sub

    ' ---------- tools ----------

    Private Sub SetTool(tl As Tool)
        If CurrentWork() Is Nothing OrElse Busy OrElse (tl = Tool.Original AndAlso Not CurrentWork().HasResult) Then tl = Tool.Move
        _canvas.Tool = tl
        For Each b In _tools : b.Value.Checked = (b.Key = tl) : Next
        _size.Visible = tl = Tool.Original OrElse tl = Tool.Paint
        _swatches.Visible = tl = Tool.Paint : _smart.Visible = tl = Tool.Paint : _eraser.Visible = tl = Tool.Original OrElse tl = Tool.Paint
        _autoCrop.Visible = tl = Tool.Crop : _doCrop.Visible = tl = Tool.Crop : _noCrop.Visible = tl = Tool.Crop
        _hint.Visible = tl <> Tool.Paint
        _hint.Text = If(tl = Tool.Original, Lang.T("Βάψε για να επιστρέψει η αρχική φωτογραφία σε εκείνο το σημείο.", "Paint to bring back the original photo in that place."), Lang.T("Σύρε τις άκρες.", "Drag the edges."))
        If tl = Tool.Original OrElse tl = Tool.Paint Then SetEraser(False)
        _strip.Height = Dip(If(tl = Tool.Paint, 88, 52))
        _strip.Visible = tl <> Tool.Move
        LayoutView()
        LayoutStrip()
        _canvas.Focus()
    End Sub

    ''' <summary>Tools, settings of the tool, photo and status line, from top to bottom.</summary>
    Private Sub LayoutView()
        Dim w = _view.ClientSize.Width, h = _view.ClientSize.Height
        If w < 50 OrElse h < 150 Then Return
        _bar.SetBounds(0, 0, w, Dip(54))
        Dim y = _bar.Bottom
        If _canvas.Tool <> Tool.Move Then
            _strip.SetBounds(0, y, w, _strip.Height)
            y = _strip.Bottom
        End If
        ' the memory at the right, as wide as its text; the rest is for the status
        Dim mw = If(_memory.Text = "", 0, Math.Min(w * 2 \ 3, TextRenderer.MeasureText(_memory.Text, _memory.Font).Width + Dip(20)))
        _status.SetBounds(0, h - Dip(28), w - mw, Dip(28))
        _memory.SetBounds(w - mw, h - Dip(28), mw, Dip(28))
        _canvas.SetBounds(0, y, w, h - Dip(28) - y)
    End Sub

    ''' <summary>Twice a second: what the PC uses now, and the most since the last restoration began.</summary>
    Private Async Sub ReadMemory()
        If _memBusy OrElse IsDisposed Then Return
        _memBusy = True
        Try
            Dim peak = _peak
            Dim now_ = Await Task.Run(Function() MemoryInfo.Now(Gpu.Best()))
            If IsDisposed Then Return
            If peak IsNot Nothing AndAlso peak Is _peak AndAlso _job IsNot Nothing Then peak.Raise(now_)
            ' small windows: the highest values are only in the tip
            Dim t = MemoryInfo.Summary(now_, If(_view.Width < Dip(780), Nothing, _peak))
            If t = _memory.Text Then Return
            _memory.Text = t
            _tips.SetToolTip(_memory, Lang.T("Μνήμη που χρησιμοποιεί τώρα όλος ο υπολογιστής, όχι μόνο το PastTint.", "Memory that the whole PC uses now, not only PastTint.") &
                If(_peak Is Nothing, "", vbCrLf & Lang.T("Το περισσότερο στην τελευταία αποκατάσταση: ", "The most during the last restoration: ") & MemoryInfo.Summary(_peak)))
            LayoutView()
        Catch ex As Exception
            _memTimer.Stop()
            Log.Write("Could not read the memory", ex)
        Finally
            _memBusy = False
        End Try
    End Sub

    Protected Overrides Sub Dispose(disposing As Boolean)
        If disposing Then _memTimer.Dispose()
        MyBase.Dispose(disposing)
    End Sub

    Private Sub LayoutStrip()
        Dim x = Dip(16)
        If _canvas.Tool = Tool.Paint Then
            _swatches.Location = New Point(Dip(12), Dip(6))
            _size.Bounds = New Rectangle(x, Dip(40), Dip(150), Dip(40))
            _smart.Location = New Point(_size.Right + Dip(14), Dip(42))
            _eraser.Location = New Point(_smart.Right + Dip(8), Dip(42))
        ElseIf _canvas.Tool = Tool.Crop Then
            _doCrop.Location = New Point(x, Dip(8))
            _noCrop.Location = New Point(_doCrop.Right + Dip(8), Dip(8))
            _autoCrop.Location = New Point(_noCrop.Right + Dip(8), Dip(8))
            _hint.Bounds = New Rectangle(_autoCrop.Right + Dip(14), Dip(8), Math.Max(Dip(10), _strip.Width - _autoCrop.Right - Dip(24)), Dip(36))
        Else
            _size.Bounds = New Rectangle(x, Dip(6), Dip(170), Dip(40))
            _eraser.Location = New Point(_size.Right + Dip(14), Dip(8))
            _hint.Bounds = New Rectangle(_eraser.Right + Dip(18), Dip(8), Math.Max(Dip(10), _strip.Width - _eraser.Right - Dip(28)), Dip(36))
        End If
    End Sub

    Private Sub SetEraser(on_ As Boolean)
        _eraser.Checked = on_
        _canvas.Erasing = on_
        _canvas.Invalidate()
    End Sub

    Private Sub AutoCrop()
        Dim r = CurrentWork().Source.InnerPart()
        If r.W = CurrentWork().Source.W AndAlso r.H = CurrentWork().Source.H Then
            _hint.Text = Lang.T("Δεν βρέθηκαν περιθώρια.", "No borders were found.")
        End If
        _canvas.Crop = New RectangleF(r.X, r.Y, r.W, r.H)
        _canvas.Invalidate()
    End Sub

    Private Sub DoCrop()
        Dim w = CurrentWork()
        If w Is Nothing OrElse Busy Then Return
        Dim c = _canvas.Crop
        Dim x = Math.Clamp(CInt(c.X), 0, w.Source.W - 1), y = Math.Clamp(CInt(c.Y), 0, w.Source.H - 1)
        Dim cw = Math.Clamp(CInt(c.Width), 1, w.Source.W - x), ch = Math.Clamp(CInt(c.Height), 1, w.Source.H - y)
        SetTool(Tool.Move)
        If cw = w.Source.W AndAlso ch = w.Source.H Then Return
        _photo.History.Begin(w, False, False)
        w.Crop(x, y, cw, ch)
        _photo.History.Commit(w)
        Changed()
        _canvas.FitView()
    End Sub

    Private Sub Turn(quarters As Integer)
        Dim w = CurrentWork()
        If w Is Nothing OrElse Busy Then Return
        SetTool(If(_canvas.Tool = Tool.Crop, Tool.Move, _canvas.Tool))
        _photo.History.Begin(w, False, False)
        w.Rotate(quarters)
        _photo.History.Commit(w)
        Changed()
        _canvas.FitView()
    End Sub

    Private Sub StepBack(undo As Boolean)
        Dim w = CurrentWork()
        If w Is Nothing OrElse Busy Then Return
        Dim s = w.Source
        If undo Then _photo.History.Undo(w) Else _photo.History.Redo(w)
        Changed()
        If s IsNot w.Source Then _canvas.FitView()
    End Sub

    Private Sub Changed()
        _photo.Touched = True
        If _photo.State = PhotoState.Saved Then _photo.State = PhotoState.Restored
        If Not _photo.Work.HasResult Then _photo.State = PhotoState.Waiting
        _canvas.Redraw()
        UpdateAll()
    End Sub

    ' ---------- running ----------

    ''' <summary>True when this PC can run the model and all files are here. Tells the user what is missing.</summary>
    Private Function Prepared(g As GpuInfo, detail As Boolean) As Boolean
        Dim needs = SdEngine.Needs(g, detail)
        If needs.Length = 0 Then
            MsgDialog.Info(Me, Lang.T("Χρειάζεται πιο δυνατή κάρτα γραφικών", "A stronger graphics card is needed"),
                           Lang.T("Το μοντέλο που ξανασχεδιάζει τις φωτογραφίες θέλει κάρτα με τουλάχιστον 6 GB μνήμη. Αυτός ο υπολογιστής έχει: ", "The model that redraws the photos needs a card with at least 6 GB of memory. This PC has: ") & If(g Is Nothing, Lang.T("καμία κάρτα", "no card"), $"{g.Name}, {g.VramGb:0.#} GB"))
            Return False
        End If
        Return DownloadDialog.Ensure(Me, needs, Lang.T("Η αποκατάσταση χρειάζεται μοντέλα AI. Κατεβαίνουν μία φορά και μετά όλα γίνονται στον υπολογιστή σου, χωρίς internet. Αν έχεις το LocalMind ή το ZoomClear και δεν βρέθηκαν, δείξε τον φάκελό τους στις ρυθμίσεις για να μην κατέβουν ξανά.", "Restoring needs AI models. They are downloaded once; after that everything runs on your computer, without internet. If you have LocalMind or ZoomClear and they were not found, choose their folder in the settings so that they are not downloaded again."))
    End Function

    Private Async Sub RunOne()
        Dim p = _photo
        If p Is Nothing OrElse p.Work Is Nothing OrElse Busy Then Return
        Dim g = Gpu.Best()
        If Not Prepared(g, p.Work.NeedsDetail(p.Work.Recipe)) Then Return
        SetTool(Tool.Move)
        Dim seed = p.Work.Seed
        ' nothing left to do: the same photo once more, drawn differently
        If Not p.Work.NeedsRun() Then p.Work.Seed += 1
        Dim failure As Exception = Nothing
        If Not Await RunAsync(p, g, 0, Sub(ex) failure = ex) Then p.Work.Seed = seed
        UpdateAll()
        If TryCast(failure, EngineException)?.Memory AndAlso Not _closeAfter AndAlso SdEngine.IsEdit(New SdEngine(g).DrawModel) Then
            Log.Write("Not enough memory for Qwen-Image Edit 2511: Qwen-Image 2.1 until PastTint is closed")
            SdEngine.TooLarge = True
            RunOne()
            Return
        End If
        If failure IsNot Nothing Then ShowFailure(failure)
        If _closeAfter Then Close()
    End Sub

    ''' <summary>Restores one photo. Returns True when it is finished.</summary>
    Private Async Function RunAsync(p As Photo, g As GpuInfo, waiting As Integer, failed As Action(Of Exception)) As Task(Of Boolean)
        Dim own = _job Is Nothing
        If own Then _job = New CancellationTokenSource
        Dim ct = _job.Token
        _card.Title = p.Name : _card.Detail = Lang.T("Ξεκινά…", "Starting…") : _card.Fraction = 0 : _card.Waiting = waiting
        UpdateAll()
        Dim ok = False
        Dim most As New MemoryUse
        _peak = most
        ReadMemory()
        Dim clock = Stopwatch.StartNew()
        Try
            ' the bar covers all steps; the order is the one of Work.Run
            Dim names As New List(Of String)
            Dim report As IProgress(Of StepReport) = New Progress(Of StepReport)(
                Sub(s)
                    If _job Is Nothing OrElse s.Text = "" Then Return
                    If Not names.Contains(s.Text) Then names.Add(s.Text)
                    _card.Detail = s.Text
                    _card.Fraction = Math.Min(0.99, If(names.Count = 1, s.Fraction * 0.7, 0.7 + s.Fraction * 0.3))
                    _card.Invalidate()
                End Sub)
            Dim last = 0L, times As New List(Of String)
            ' looked up every time: LocalMind may have been updated or removed
            Dim engine As New SdEngine(g)
            Await Task.Run(Sub()
                               Dim step_ = "", from = 0.0
                               p.Work.Run(engine, Sub(s)
                                                 If s.Text <> step_ Then
                                                     If step_ <> "" Then times.Add($"{step_} {clock.Elapsed.TotalSeconds - from:0.0}")
                                                     step_ = s.Text : from = clock.Elapsed.TotalSeconds
                                                 End If
                                                 If s.Fraction > 0 AndAlso s.Fraction < 1 AndAlso clock.ElapsedMilliseconds - last < 80 Then Return
                                                 last = clock.ElapsedMilliseconds
                                                 report.Report(s)
                                             End Sub, ct)
                           End Sub)
            ok = True
            p.State = PhotoState.Restored
            Log.Write($"Restored {p.Work.Source.W} x {p.Work.Source.H} with {engine.DrawModel} in {clock.Elapsed.TotalSeconds:0.0} s on " & If(g Is Nothing, "the processor", g.Name) & ": " & String.Join(", ", times))
            _took(p) = $" · {clock.Elapsed.TotalSeconds:0.0} " & Lang.T("δευτ. σε ", "s on ") & If(g Is Nothing, Lang.T("επεξεργαστή", "the processor"), g.Name)
        Catch ex As OperationCanceledException
        Catch ex As Exception
            Log.Write("Restoring failed", ex)
            failed(ex)
        End Try
        If most.RamTotal > 0 Then Log.Write("Most memory in use on the PC: " & MemoryInfo.Summary(most))
        If own Then
            _job.Dispose()
            _job = Nothing
        End If
        _canvas.Redraw()
        UpdateAll()
        Return ok
    End Function

    Private Sub ShowFailure(ex As Exception)
        Dim t = ex.Message
        If TypeOf ex Is OutOfMemoryException OrElse t.Contains("bad allocation") Then t = Lang.T("Δεν φτάνει η μνήμη. Κλείσε άλλα προγράμματα ή διάλεξε μικρότερη μεγέθυνση.", "There is not enough memory. Close other programs or choose a smaller size.")
        MsgDialog.Fail(Me, Lang.T("Η αποκατάσταση δεν ολοκληρώθηκε", "The photo was not restored"), t)
    End Sub

    Private Async Sub RunAll()
        If Busy OrElse _photos.Count = 0 Then Return
        Dim todo = _photos.ToList()
        Dim folder As String
        Using d As New BatchDialog(todo.Count, Path.GetDirectoryName(todo(0).File), _set)
            If d.ShowDialog(Me) <> DialogResult.OK Then Return
            d.Apply()
            folder = d.Folder
        End Using
        Dim g = Gpu.Best()
        ' photos that are not open yet may be large ones
        If Not Prepared(g, todo.Any(Function(p) p.Work Is Nothing OrElse p.Work.NeedsDetail(p.Work.Recipe))) Then Return
        Await BatchAsync(todo, folder, g, True)
    End Sub

    ''' <summary>Restores and saves the photos one after the other. Returns how many were saved.</summary>
    Private Async Function BatchAsync(todo As List(Of Photo), folder As String, g As GpuInfo, tell As Boolean) As Task(Of Integer)
        SetTool(Tool.Move)
        _job = New CancellationTokenSource
        Dim job = _job, bad As New List(Of String), done = 0
        Dim recipe = _set.Recipe.Copy()
        Try
            Directory.CreateDirectory(folder)
            For i = 0 To todo.Count - 1
                If job.IsCancellationRequested Then Exit For
                Dim p = todo(i)
                Dim opened = p.Work Is Nothing
                If opened Then
                    Try
                        p.Work = Await Task.Run(Function() New Work(PhotoFiles.Load(p.File), recipe))
                    Catch ex As Exception
                        Log.Write("Could not open " & Path.GetFileName(p.File), ex)
                        p.State = PhotoState.Failed
                        bad.Add(p.Name)
                        Continue For
                    End Try
                End If
                _list.SelectedItem = p
                Dim ok = Not p.Work.NeedsRun()
                If Not ok Then ok = Await RunAsync(p, g, todo.Count - 1 - i, Sub(ex) bad.Add(p.Name))
                If ok Then
                    Try
                        Await WriteAsync(p, PhotoFiles.FreeName(folder, NewName(p), _set.SaveFormat))
                        done += 1
                    Catch ex As Exception
                        Log.Write("Could not save " & p.Name, ex)
                        bad.Add(p.Name)
                    End Try
                End If
                ' the next photo needs the memory
                If p IsNot _photo OrElse i < todo.Count - 1 Then p.Work.Drop()
            Next
        Catch ex As Exception
            Log.Write("Batch", ex)
            bad.Add(ex.Message)
        End Try
        Dim stopped = job.IsCancellationRequested
        _job = Nothing
        job.Dispose()
        _canvas.Redraw()
        UpdateAll()
        If _closeAfter Then
            Close()
            Return done
        End If
        If Not tell Then Return done
        Dim text = Lang.T($"Αποθηκεύτηκαν {done} από {todo.Count} φωτογραφίες στον φάκελο:", $"{done} of {todo.Count} photos were saved in the folder:") & vbCrLf & folder
        If bad.Count > 0 Then text &= vbCrLf & vbCrLf & Lang.T("Δεν ολοκληρώθηκαν: ", "Not finished: ") & String.Join(", ", bad.Take(8)) & If(bad.Count > 8, "…", "")
        If MsgDialog.Ask(Me, If(stopped, Lang.T("Σταμάτησε", "Stopped"), Lang.T("Έτοιμο", "Done")), text, Lang.T("Άνοιγμα φακέλου", "Open folder")) Then Shell_.Open(folder)
        Return done
    End Function

    ' ---------- saving ----------

    Private Shared Function NewName(p As Photo) As String
        Return p.Name & " - PastTint"
    End Function

    Private Async Function WriteAsync(p As Photo, target As String) As Task
        Dim w = p.Work
        Await Task.Run(Sub() PhotoFiles.Save(w.Result(), target, p.File, w.ResultScale))
        p.State = PhotoState.Saved
        p.Touched = False
        _list.Invalidate()
    End Function

    Private Async Sub SaveOne()
        Dim p = _photo
        If p Is Nothing OrElse p.Work Is Nothing OrElse Busy Then Return
        Dim target As String
        Using d As New SaveFileDialog With {.Title = Lang.T("Αποθήκευση φωτογραφίας", "Save photo"), .FileName = NewName(p), .Filter = "JPG|*.jpg|PNG|*.png|TIFF|*.tif",
                                            .FilterIndex = Array.IndexOf({"jpg", "png", "tif"}, _set.SaveFormat) + 1, .InitialDirectory = Path.GetDirectoryName(p.File), .AddExtension = True}
            If d.ShowDialog(Me) <> DialogResult.OK Then Return
            target = d.FileName
            _set.SaveFormat = {"jpg", "png", "tif"}(d.FilterIndex - 1)
            _set.Save()
        End Using
        If Not {".jpg", ".jpeg", ".png", ".tif", ".tiff"}.Contains(Path.GetExtension(target).ToLowerInvariant()) Then target &= "." & _set.SaveFormat
        If target.Equals(p.File, StringComparison.OrdinalIgnoreCase) Then
            MsgDialog.Info(Me, Lang.T("Το πρωτότυπο δεν αλλάζει", "The original is kept"), Lang.T("Δώσε άλλο όνομα στο αρχείο.", "Choose another file name."))
            Return
        End If
        _job = New CancellationTokenSource
        UpdateAll()
        Dim failure As Exception = Nothing
        Try
            Await WriteAsync(p, target)
            _status.Text = Lang.T("Αποθηκεύτηκε: ", "Saved: ") & target
        Catch ex As Exception
            Log.Write("Saving", ex)
            failure = ex
        End Try
        _job.Dispose()
        _job = Nothing
        UpdateAll(failure Is Nothing)
        If failure IsNot Nothing Then MsgDialog.Fail(Me, Lang.T("Η φωτογραφία δεν αποθηκεύτηκε", "The photo was not saved"), failure.Message)
        If _closeAfter Then Close()
    End Sub

    ' ---------- state of the window ----------

    Private Sub UpdateZoom()
        _fit.Text = CInt(_canvas.Zoom * 100) & "%"
        _fit.Invalidate()
    End Sub

    Private Sub UpdateAll(Optional keepStatus As Boolean = False)
        Dim w = CurrentWork(), has = w IsNot Nothing
        _empty.Visible = _photos.Count = 0
        _view.Visible = _photos.Count > 0
        _canvas.Locked = Busy
        For Each b In _tools.Values : b.Enabled = has AndAlso Not Busy : Next
        _tools(Tool.Original).Enabled = has AndAlso Not Busy AndAlso w.HasResult
        _left.Enabled = has AndAlso Not Busy : _right.Enabled = has AndAlso Not Busy
        _undo.Enabled = has AndAlso Not Busy AndAlso _photo.History.CanUndo
        _redo.Enabled = has AndAlso Not Busy AndAlso _photo.History.CanRedo
        _compare.Enabled = has AndAlso w.HasResult
        _fit.Enabled = has
        _steps.Enabled = Not Busy
        _open.Enabled = Not Busy : _settings.Enabled = Not Busy : _list.Enabled = Not Busy
        Dim need = has AndAlso w.NeedsRun()
        _go.Text = If(has AndAlso w.HasResult, If(need, Lang.T("Εφαρμογή αλλαγών", "Apply changes"), Lang.T("Άλλη εκδοχή", "Another version")), Lang.T("Αποκατάσταση", "Restore"))
        _go.Enabled = has AndAlso Not Busy
        _save.Enabled = has AndAlso Not Busy AndAlso (w.HasResult OrElse _photo.Touched)
        _all.Enabled = Not Busy
        _allBox.Visible = _photos.Count > 1 AndAlso Not Busy
        _card.Visible = Busy AndAlso _card.Title <> ""
        _count.Text = If(_photos.Count = 0, "", If(_photos.Count = 1, Lang.T("1 ΦΩΤΟΓΡΑΦΙΑ", "1 PHOTO"), _photos.Count & Lang.T(" ΦΩΤΟΓΡΑΦΙΕΣ", " PHOTOS")))
        If Not keepStatus Then _status.Text = StatusText(w)
        _go.Invalidate() : _list.Invalidate()
    End Sub

    Private Function StatusText(w As Work) As String
        If _photo Is Nothing Then Return ""
        If w Is Nothing Then Return Lang.T("Αυτό το αρχείο δεν ανοίγει ως φωτογραφία.", "This file can't be opened as a photo.")
        Dim t = $"{w.Source.W} × {w.Source.H}"
        If Not w.HasResult Then Return t & If(w.Mono, "", If(w.Faded, Lang.T(" · Τα χρώματα έχουν ξεθωριάσει, οπότε η φωτογραφία θα χρωματιστεί από την αρχή.", " · The colours have faded, so the photo will be coloured anew."), Lang.T(" · Έχει ήδη χρώμα, οπότε ο χρωματισμός ξεκινά κλειστός.", " · Already in colour, so colouring starts switched off.")))
        If w.ResultScale > 1 Then t &= $" → {w.Base.W} × {w.Base.H}"
        Dim took As String = Nothing
        If _took.TryGetValue(_photo, took) Then t &= took
        Return t
    End Function

    Private Sub ShowSettings()
        If Busy Then Return
        Using d As New SettingsDialog(_set)
            If d.ShowDialog(Me) <> DialogResult.OK Then Return
            If d.Apply() Then
                Rebuild = True
                Close()
            End If
        End Using
    End Sub

    ' ---------- window ----------

    Protected Overrides Sub OnHandleCreated(e As EventArgs)
        MyBase.OnHandleCreated(e)
        Theme.TitleBar(Me)
    End Sub

    Protected Overrides Async Sub OnShown(e As EventArgs)
        MyBase.OnShown(e)
        LoadThumbs()
        ReadMemory()
        _memTimer.Start()
        If Program.SelfTest IsNot Nothing Then Return
        If Paths.IsFallback Then Log.Write("The program folder is read-only, using " & Paths.BaseDir)
        Updater.RemoveOld()
        Try
            Await OldFilesDialog.OfferAsync(Me)
            If IsDisposed Then Return
            Dim u = Await Updater.CheckAsync()
            If u Is Nothing OrElse IsDisposed OrElse Busy Then Return
            If Not MsgDialog.Ask(Me, Lang.T("Νέα έκδοση ", "New version ") & u.Version.ToString(3), u.Notes, Lang.T("Ενημέρωση", "Update")) Then Return
            If _photos.Any(Function(p) p.State = PhotoState.Restored OrElse p.Touched) AndAlso Not MsgDialog.Ask(Me, Lang.T("Υπάρχουν φωτογραφίες που δεν αποθηκεύτηκαν", "Some photos are not saved"), Lang.T("Η ενημέρωση θα κλείσει την εφαρμογή.", "The update closes the app."), Lang.T("Ενημέρωση", "Update"), True) Then Return
            _job = New CancellationTokenSource
            _card.Title = Lang.T("Λήψη ενημέρωσης", "Downloading the update") : _card.Detail = u.Version.ToString(3) : _card.Fraction = 0 : _card.Waiting = 0
            UpdateAll()
            Try
                Await Updater.InstallAsync(u)
                For Each p In _photos : p.State = PhotoState.Saved : p.Touched = False : Next
                Program.RestartAfterExit = True
            Finally
                _job.Dispose()
                _job = Nothing
                UpdateAll()
            End Try
            Close()
        Catch ex As Exception
            Log.Write("Update", ex)
        End Try
    End Sub

    Protected Overrides Sub OnDragEnter(e As DragEventArgs)
        MyBase.OnDragEnter(e)
        If Not Busy AndAlso e.Data.GetDataPresent(DataFormats.FileDrop) Then
            e.Effect = DragDropEffects.Copy
            _empty.Dropping = True : _empty.Invalidate()
        End If
    End Sub

    Protected Overrides Sub OnDragLeave(e As EventArgs)
        MyBase.OnDragLeave(e)
        _empty.Dropping = False : _empty.Invalidate()
    End Sub

    Protected Overrides Sub OnDragDrop(e As DragEventArgs)
        MyBase.OnDragDrop(e)
        _empty.Dropping = False : _empty.Invalidate()
        Dim f = TryCast(e.Data.GetData(DataFormats.FileDrop), String())
        ' let the other program finish its drag first
        If f IsNot Nothing Then BeginInvoke(Sub() AddFiles(f))
    End Sub

    Protected Overrides Function ProcessCmdKey(ByRef msg As Message, k As Keys) As Boolean
        Select Case k
            Case Keys.Control Or Keys.O : PickFiles() : Return True
            Case Keys.Control Or Keys.S : If _save.Enabled Then SaveOne()
                Return True
            Case Keys.Control Or Keys.Z : StepBack(True) : Return True
            Case Keys.Control Or Keys.Y, Keys.Control Or Keys.Shift Or Keys.Z : StepBack(False) : Return True
            Case Keys.Control Or Keys.D0 : _canvas.FitView() : Return True
            Case Keys.Control Or Keys.D1 : _canvas.ZoomTo(1, New Point(_canvas.Width \ 2, _canvas.Height \ 2)) : Return True
            Case Keys.F5 : If _go.Enabled Then RunOne()
                Return True
            Case Keys.Escape : If _canvas.Tool <> Tool.Move Then SetTool(Tool.Move)
                Return True
            Case Keys.Enter
                If _canvas.Tool = Tool.Crop AndAlso _canvas.Focused Then DoCrop() : Return True
            Case Keys.Delete
                If _list.Focused Then RemovePhoto() : Return True
            Case Keys.Space
                If CurrentWork() IsNot Nothing Then _canvas.ShowOriginal = True : Return True
        End Select
        Return MyBase.ProcessCmdKey(msg, k)
    End Function

    Protected Overrides Sub OnKeyUp(e As KeyEventArgs)
        If e.KeyCode = Keys.Space Then _canvas.ShowOriginal = False
        MyBase.OnKeyUp(e)
    End Sub

    Protected Overrides Sub OnDeactivate(e As EventArgs)
        MyBase.OnDeactivate(e)
        If _ready Then _canvas.ShowOriginal = False
    End Sub

    Protected Overrides Sub OnFormClosing(e As FormClosingEventArgs)
        If Busy Then
            ' stop first, close when the current step has ended
            _closeAfter = True
            _job.Cancel()
            _card.Detail = Lang.T("Σταματά…", "Stopping…")
            _card.Invalidate()
            e.Cancel = True
        ElseIf Not Rebuild AndAlso Program.SelfTest Is Nothing AndAlso e.CloseReason = CloseReason.UserClosing Then
            Dim n = _photos.Where(Function(p) p.State = PhotoState.Restored OrElse p.Touched).Count()
            If n > 0 AndAlso Not MsgDialog.Ask(Me, Lang.T("Κλείσιμο χωρίς αποθήκευση;", "Close without saving?"), If(n = 1, Lang.T("1 φωτογραφία δεν έχει αποθηκευτεί.", "1 photo is not saved."), n & Lang.T(" φωτογραφίες δεν έχουν αποθηκευτεί.", " photos are not saved.")), Lang.T("Κλείσιμο", "Close"), True) Then e.Cancel = True
        End If
        _closeAfter = _closeAfter AndAlso e.Cancel
        If Not e.Cancel AndAlso Program.SelfTest Is Nothing Then
            _set.Maximized = WindowState = FormWindowState.Maximized
            Dim b = If(WindowState = FormWindowState.Normal, Size, RestoreBounds.Size)
            _set.WindowW = b.Width : _set.WindowH = b.Height
            _set.Save()
        End If
        MyBase.OnFormClosing(e)
    End Sub

    ' ---------- for the self-test ----------

    Friend ReadOnly Property TestMemory As String
        Get
            Return _memory.Text
        End Get
    End Property
    ''' <summary>The time of a pretended run does not belong in a screenshot.</summary>
    Friend Sub TestForgetTime()
        _took.Clear()
        UpdateAll()
    End Sub
    Friend ReadOnly Property TestCanvas As Canvas
        Get
            Return _canvas
        End Get
    End Property
    Friend Sub TestTool(t As Tool)
        SetTool(t)
    End Sub
    Friend Sub TestSelect(i As Integer)
        _list.SelectedIndex = i
        UpdateAll()
    End Sub
    Friend Function TestRun(g As GpuInfo, failed As Action(Of Exception)) As Task(Of Boolean)
        Return RunAsync(_photo, g, 2, failed)
    End Function
    Friend Function TestSave(target As String) As Task
        Return WriteAsync(_photo, target)
    End Function
    Friend Function TestBatch(folder As String) As Task(Of Integer)
        Return BatchAsync(_photos.ToList(), folder, Nothing, False)
    End Function
    Friend Sub TestCropBorders()
        SetTool(Tool.Crop) : AutoCrop() : DoCrop()
    End Sub
    Friend Sub TestUndo(undo As Boolean)
        StepBack(undo)
    End Sub
End Class
