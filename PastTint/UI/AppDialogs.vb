Imports System.Drawing
Imports System.IO
Imports System.Windows.Forms

Public Class SettingsDialog
    Inherits DialogBase

    Private ReadOnly _lang As New Choice, _theme As New Choice, _lora As New Choice, _model As New Choice
    Private ReadOnly _mind As Label
    Private ReadOnly _tip As New ToolTip
    Private _folder As String
    Private ReadOnly _set As AppSettings

    Private ReadOnly _gpu As GpuInfo
    Private ReadOnly _before As String
    Private ReadOnly _sum As Label
    Private _files As New List(Of SourceRow)

    ''' <param name="card">Only for the self-test: a PC with this graphics card.</param>
    Public Sub New(settings As AppSettings, Optional card As GpuInfo = Nothing)
        MyBase.New(Lang.T("Ρυθμίσεις", "Settings"), 984, 556)
        _set = settings
        _gpu = If(card, Gpu.Best())
        _before = LocalMindModels.Folder
        Row(20, Lang.T("Μοντέλο AI", "AI model"), _model)
        Dim usual = If(SdEngine.IsEdit(New SdEngine(_gpu).DefaultModel), "Qwen Edit 2511", "Qwen 2.1")
        _model.Add("auto", Lang.T($"Προεπιλογή ({usual})", $"Default ({usual})"))
        _model.Add("light", Lang.T("Qwen 2.1 (πιο ελαφρύ)", "Qwen 2.1 (lighter)"))
        _model.Value = If(settings.LightModel, "light", "auto")
        Row(72, "LoRA", _lora)
        _lora.Add("lightning", Lang.T("Lightning (γρήγορο)", "Lightning (fast)"))
        _lora.Add("none", Lang.T("Χωρίς LoRA (αργό, 20 βήματα)", "No LoRA (slow, 20 steps)"))
        _lora.Value = If(settings.Lightning, "lightning", "none")
        Row(124, Lang.T("Γλώσσα", "Language"), _lang)
        _lang.Add("el", "Ελληνικά") : _lang.Add("en", "English")
        _lang.Value = If(Lang.Greek, "el", "en")
        Row(176, Lang.T("Εμφάνιση", "Appearance"), _theme)
        _theme.Add("dark", Lang.T("Σκούρα", "Dark")) : _theme.Add("light", Lang.T("Φωτεινή", "Light"))
        _theme.Value = If(settings.Dark, "dark", "light")
        _folder = LocalMindModels.Folder
        AddLabel(Lang.T("Κοινά μοντέλα", "Shared models"), 24, 235, 170, 24, False, 9.5F, True)
        _mind = AddLabel("", 200, 236, 200, 22, True, 9)
        _mind.AutoEllipsis = True
        Dim pick As New Btn(Lang.T("Φάκελος", "Folder"), "folder") With {.Top = Dip(228)}
        pick.Left = Dip(536) - pick.Width
        _mind.Width = pick.Left - Dip(210)
        AddHandler pick.Click, Sub() ChooseMind()
        Body.Controls.Add(pick)
        AddLabel(Lang.T("Μοντέλα και μηχανή AI που έχουν ήδη το LocalMind ή το ZoomClear χρησιμοποιούνται από εκεί.", "Models and the AI engine that LocalMind or ZoomClear already have are used from there."), 200, 266, 336, 40, True, 8.5F)
        AddLabel(Lang.T("Αρχεία αυτής της επιλογής", "Files of this choice"), FilesX, 27, 408, 24, False, 9.5F, True)
        _sum = AddLabel("", FilesX, 50, 408, 22, True, 9)
        AddHandler Body.Paint, AddressOf PaintFiles
        AddHandler Body.MouseMove, AddressOf HoverFiles
        AddHandler _model.Changed, Sub() ShowFiles()
        AddHandler _lora.Changed, Sub() ShowFiles()
        AddHandler FormClosed, Sub() If DialogResult <> DialogResult.OK Then LocalMindModels.Folder = _before
        ShowMind()
        AddLabel(Lang.T("Χώρος στον δίσκο", "Disk space"), 24, 318, 170, 24, False, 9.5F, True)
        Dim tools = Directory.GetFiles(Paths.Tools, "*", SearchOption.AllDirectories).Sum(Function(f) New FileInfo(f).Length)
        AddLabel(Lang.T($"Μοντέλα και εργαλεία: {Fmt.Bytes(tools)}", $"Models and tools: {Fmt.Bytes(tools)}"), 200, 319, 336, 24, True, 9)
        Dim open As New Btn(Lang.T("Άνοιγμα φακέλου", "Open folder"), "folder") With {.Top = Dip(352)}
        AddHandler open.Click, Sub() Shell_.Open(Paths.BaseDir)
        Body.Controls.Add(open)
        Dim logBtn As New Btn(Lang.T("Αρχείο καταγραφής", "Log file"), "info") With {.Top = Dip(352)}
        logBtn.Left = Dip(536) - logBtn.Width
        open.Left = logBtn.Left - Dip(8) - open.Width
        AddHandler logBtn.Click, Sub() If File.Exists(Log.FilePath) Then Shell_.Open(Log.FilePath)
        Body.Controls.Add(logBtn)
        AddLabel("PastTint " & GetType(SettingsDialog).Assembly.GetName().Version.ToString(3) & Lang.T(" · όλα γίνονται στον υπολογιστή σου", " · everything runs on your computer"), 24, 424, 512, 22, True, 9)
        AddButton(Lang.T("Αποθήκευση", "Save"), Look.Primary, DialogResult.OK)
        AddButton(Lang.T("Άκυρο", "Cancel"), Look.Normal, DialogResult.Cancel)
    End Sub

    Private Sub ShowMind()
        ' the chosen folder first, then the ones PastTint finds by itself
        Dim r = LocalMindModels.RootsOf(_folder).Concat(LocalMindModels.Roots()).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
        Dim apps = {"LocalMind", "ZoomClear"}.Where(Function(n) r.Any(Function(x) x.Contains(n, StringComparison.OrdinalIgnoreCase))).ToList()
        Dim engine = LocalMindEngine.Find(_gpu)
        _mind.Text = If(r.Count = 0, Lang.T("Δεν βρέθηκαν", "Not found"), If(apps.Count = 0, r(0), String.Join(", ", apps)) & If(engine Is Nothing, "", " · " & engine.Title))
        _tip.SetToolTip(_mind, String.Join(vbCrLf, r))
        ShowFiles()
    End Sub

    Private Const FilesX As Integer = 552, FilesY As Integer = 80, FileH As Integer = 41

    ''' <summary>For the chosen model and LoRA: where each file is used from, or what has to be downloaded.</summary>
    Private Sub ShowFiles()
        _files = Sources.List(_gpu, _model.Value = "light", _lora.Value = "lightning")
        Dim miss = _files.Where(Function(f) f.Missing).ToList()
        If _files.Count = 0 Then
            _sum.Text = Lang.T("Χρειάζεται κάρτα γραφικών με τουλάχιστον 6 GB μνήμη.", "Needs a graphics card with at least 6 GB of memory.")
        ElseIf miss.Count = 0 Then
            _sum.Text = Lang.T("Υπάρχουν όλα. Δεν χρειάζεται λήψη.", "Everything is here. Nothing to download.")
        Else
            _sum.Text = Lang.T($"Λήψη {Fmt.Bytes(miss.Sum(Function(f) f.Size))} στην πρώτη χρήση", $"Downloads {Fmt.Bytes(miss.Sum(Function(f) f.Size))} at the first use")
        End If
        _sum.ForeColor = If(miss.Count > 0, Theme.Accent, Theme.Dim_)
        Body.Invalidate()
    End Sub

    Private Sub PaintFiles(sender As Object, e As PaintEventArgs)
        If _files.Count = 0 Then Return
        Dim box As New Rectangle(Dip(FilesX), Dip(FilesY), Dip(408), Dip(FileH * _files.Count + 12))
        Theme.Fill(e.Graphics, box, Dip(8), Theme.Back)
        For i = 0 To _files.Count - 1
            Dim f = _files(i), y = box.Y + Dip(6 + FileH * i)
            Dim from = If(f.Missing, Lang.T("Λήψη ", "Download ") & Fmt.Bytes(f.Size), If(f.From = "", Lang.T("Κοινός φάκελος", "Shared folder"), f.From))
            TextRenderer.DrawText(e.Graphics, f.Title, Theme.F(9), New Rectangle(box.X + Dip(12), y, Dip(230), Dip(21)), Theme.Ink, TextFormatFlags.VerticalCenter Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPrefix)
            TextRenderer.DrawText(e.Graphics, from, Theme.F(9, True), New Rectangle(box.Right - Dip(172), y, Dip(160), Dip(21)), If(f.Missing, Theme.Accent, Theme.Ink), TextFormatFlags.VerticalCenter Or TextFormatFlags.Right Or TextFormatFlags.NoPrefix)
            TextRenderer.DrawText(e.Graphics, If(f.Missing, Lang.T("θα αποθηκευτεί στο ", "will be saved in "), "") & f.Place, Theme.F(8), New Rectangle(box.X + Dip(12), y + Dip(19), box.Width - Dip(24), Dip(18)), Theme.Dim_, TextFormatFlags.VerticalCenter Or TextFormatFlags.PathEllipsis Or TextFormatFlags.NoPrefix)
        Next
    End Sub

    Private _tipRow As Integer = -1
    ''' <summary>The whole path, when it is too long for its row.</summary>
    Private Sub HoverFiles(sender As Object, e As MouseEventArgs)
        Dim i = If(e.X < Dip(FilesX) OrElse e.Y < Dip(FilesY + 6), -1, (e.Y - Dip(FilesY + 6)) \ Dip(FileH))
        If i >= _files.Count Then i = -1
        If i = _tipRow Then Return
        _tipRow = i
        _tip.SetToolTip(Body, If(i < 0, "", _files(i).Place))
    End Sub

    Private Sub ChooseMind()
        Using d As New FolderBrowserDialog With {.UseDescriptionForTitle = True, .Description = Lang.T("Ο φάκελος του LocalMind ή του ZoomClear, ή ο φάκελος με τα μοντέλα τους", "The folder of LocalMind or ZoomClear, or the folder with their models")}
            Dim now = LocalMindModels.Roots().FirstOrDefault()
            If now IsNot Nothing Then d.InitialDirectory = now
            If d.ShowDialog(Me) <> DialogResult.OK Then Return
            If LocalMindModels.RootsOf(d.SelectedPath).Count > 0 OrElse Directory.Exists(Path.Combine(d.SelectedPath, "Engine")) Then
                _folder = d.SelectedPath
                LocalMindModels.Folder = _folder
                ShowMind()
                Return
            End If
        End Using
        MsgDialog.Info(Me, Lang.T("Δεν βρέθηκαν μοντέλα εκεί", "No models were found there"), Lang.T("Διάλεξε τον φάκελο που περιέχει το LocalMind.exe ή το ZoomClear.exe, ή τον φάκελο με τα μοντέλα τους.", "Choose the folder that contains LocalMind.exe or ZoomClear.exe, or the folder with their models."))
    End Sub

    Private Sub Row(y As Integer, caption As String, c As Choice)
        AddLabel(caption, 24, y + 7, 172, 24, False, 9.5F, True)
        c.Bounds = New Rectangle(Dip(200), Dip(y), Dip(336), Dip(36))
        Body.Controls.Add(c)
    End Sub

    ''' <summary>True when the window has to be rebuilt (language or theme).</summary>
    Public Function Apply() As Boolean
        Dim rebuild = (_lang.Value = "el") <> Lang.Greek OrElse (_theme.Value = "dark") <> Theme.Dark
        _set.LightModel = _model.Value = "light"
        SdEngine.Light = _set.LightModel
        _set.Lightning = _lora.Value = "lightning"
        SdEngine.Lightning = _set.Lightning
        _set.Language = _lang.Value
        _set.Dark = _theme.Value = "dark"
        _set.LocalMindFolder = _folder
        LocalMindModels.Folder = _folder
        _set.Save()
        Return rebuild
    End Function
End Class

Public Module Shell_
    Public Sub Open(path As String)
        Try
            Process.Start(New ProcessStartInfo(path) With {.UseShellExecute = True})?.Dispose()
        Catch ex As Exception
            Log.Write("Could not open " & path, ex)
        End Try
    End Sub
End Module

''' <summary>Where to save all photos, and in which format.</summary>
Public Class BatchDialog
    Inherits DialogBase

    Private ReadOnly _format As New Choice, _folder As Label
    Private ReadOnly _set As AppSettings

    Public Sub New(count As Integer, firstFolder As String, settings As AppSettings)
        MyBase.New(Lang.T("Όλες οι φωτογραφίες", "All photos"), 540, 286)
        _set = settings
        AddLabel(Lang.T($"Αποκατάσταση και αποθήκευση {count} φωτογραφιών", $"Restore and save {count} photos"), 24, 18, 492, 28, False, 12, True)
        AddLabel(Lang.T("Όσες φωτογραφίες έχεις ήδη ανοίξει κρατούν τις δικές τους ρυθμίσεις. Οι υπόλοιπες παίρνουν τις τωρινές. Τα πρωτότυπα δεν αλλάζουν.", "Photos you have already opened keep their own settings, the others get the current ones. The originals are not changed."), 24, 50, 492, 60, True)
        AddLabel(Lang.T("Μορφή", "Format"), 24, 125, 90, 24, False, 9.5F, True)
        _format.Add("jpg", "JPG") : _format.Add("png", "PNG") : _format.Add("tif", "TIFF")
        _format.Value = settings.SaveFormat
        _format.Bounds = New Rectangle(Dip(120), Dip(118), Dip(160), Dip(36))
        Body.Controls.Add(_format)
        AddLabel(Lang.T("Φάκελος", "Folder"), 24, 173, 90, 24, False, 9.5F, True)
        _folder = AddLabel(If(settings.SaveFolder <> "" AndAlso Directory.Exists(settings.SaveFolder), settings.SaveFolder, Path.Combine(firstFolder, "PastTint")), 120, 173, 280, 24, True)
        _folder.AutoEllipsis = True
        Dim browse As New Btn(Lang.T("Αλλαγή", "Change"), "folder") With {.Top = Dip(166)}
        browse.Left = Dip(516) - browse.Width
        _folder.Width = browse.Left - Dip(130)
        AddHandler browse.Click, Sub()
                                     Using d As New FolderBrowserDialog With {.UseDescriptionForTitle = True, .Description = Lang.T("Πού να αποθηκευτούν οι φωτογραφίες;", "Where should the photos be saved?")}
                                         If Directory.Exists(_folder.Text) Then d.InitialDirectory = _folder.Text
                                         If d.ShowDialog(Me) = DialogResult.OK Then _folder.Text = d.SelectedPath
                                     End Using
                                 End Sub
        Body.Controls.Add(browse)
        AddButton(Lang.T("Έναρξη", "Start"), Look.Primary, DialogResult.OK)
        AddButton(Lang.T("Άκυρο", "Cancel"), Look.Normal, DialogResult.Cancel)
    End Sub

    Public ReadOnly Property Folder As String
        Get
            Return _folder.Text
        End Get
    End Property

    Public Sub Apply()
        _set.SaveFormat = _format.Value
        _set.SaveFolder = _folder.Text
        _set.Save()
    End Sub
End Class
