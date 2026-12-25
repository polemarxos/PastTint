Imports System.Drawing
Imports System.IO
Imports System.Windows.Forms

Public Class SettingsDialog
    Inherits DialogBase

    Private ReadOnly _lang As New Choice, _theme As New Choice, _model As New Choice
    Private ReadOnly _mind As Label
    Private _folder As String
    Private ReadOnly _set As AppSettings

    Public Sub New(settings As AppSettings)
        MyBase.New(Lang.T("Ρυθμίσεις", "Settings"), 560, 480)
        _set = settings
        Row(20, Lang.T("Μοντέλο AI", "AI model"), _model)
        _model.Add("auto", Lang.T("Αυτόματα, ανάλογα με την κάρτα", "Automatic, by graphics card"))
        _model.Add("2511", Lang.T("Qwen Edit 2511 (καλύτερο, 12 GB+)", "Qwen Edit 2511 (best, 12 GB+)"))
        _model.Add("2.1", Lang.T("Qwen 2.1 (πιο ελαφρύ, 6 GB+)", "Qwen 2.1 (lighter, 6 GB+)"))
        _model.Value = settings.Model
        Row(72, Lang.T("Γλώσσα", "Language"), _lang)
        _lang.Add("el", "Ελληνικά") : _lang.Add("en", "English")
        _lang.Value = If(Lang.Greek, "el", "en")
        Row(124, Lang.T("Εμφάνιση", "Appearance"), _theme)
        _theme.Add("dark", Lang.T("Σκούρα", "Dark")) : _theme.Add("light", Lang.T("Φωτεινή", "Light"))
        _theme.Value = If(settings.Dark, "dark", "light")
        _folder = LocalMindModels.Folder
        AddLabel("LocalMind", 24, 183, 170, 24, False, 9.5F, True)
        _mind = AddLabel("", 200, 184, 200, 22, True, 9)
        _mind.AutoEllipsis = True
        Dim pick As New Btn(Lang.T("Φάκελος", "Folder"), "folder") With {.Top = Dip(176)}
        pick.Left = Dip(536) - pick.Width
        _mind.Width = pick.Left - Dip(210)
        AddHandler pick.Click, Sub() ChooseMind()
        Body.Controls.Add(pick)
        AddLabel(Lang.T("Μοντέλα και μηχανή AI που έχει ήδη το LocalMind χρησιμοποιούνται από εκεί.", "Models and the AI engine that LocalMind already has are used from there."), 200, 214, 336, 40, True, 8.5F)
        ShowMind()
        AddLabel(Lang.T("Χώρος στον δίσκο", "Disk space"), 24, 266, 170, 24, False, 9.5F, True)
        Dim tools = Directory.GetFiles(Paths.Tools, "*", SearchOption.AllDirectories).Sum(Function(f) New FileInfo(f).Length)
        AddLabel(Lang.T($"Μοντέλα και εργαλεία: {Fmt.Bytes(tools)}", $"Models and tools: {Fmt.Bytes(tools)}"), 200, 267, 336, 24, True, 9)
        Dim open As New Btn(Lang.T("Άνοιγμα φακέλου", "Open folder"), "folder") With {.Top = Dip(300)}
        AddHandler open.Click, Sub() Shell_.Open(Paths.BaseDir)
        Body.Controls.Add(open)
        Dim logBtn As New Btn(Lang.T("Αρχείο καταγραφής", "Log file"), "info") With {.Top = Dip(300)}
        logBtn.Left = Dip(536) - logBtn.Width
        open.Left = logBtn.Left - Dip(8) - open.Width
        AddHandler logBtn.Click, Sub() If File.Exists(Log.FilePath) Then Shell_.Open(Log.FilePath)
        Body.Controls.Add(logBtn)
        AddLabel("PastTint " & GetType(SettingsDialog).Assembly.GetName().Version.ToString(3) & Lang.T(" · όλα γίνονται στον υπολογιστή σου", " · everything runs on your computer"), 24, 372, 512, 22, True, 9)
        AddButton(Lang.T("Αποθήκευση", "Save"), Look.Primary, DialogResult.OK)
        AddButton(Lang.T("Άκυρο", "Cancel"), Look.Normal, DialogResult.Cancel)
    End Sub

    Private Sub ShowMind()
        Dim r = If(_folder <> "", LocalMindModels.RootsOf(_folder), LocalMindModels.Roots())
        Dim engine = LocalMindEngine.Find(Gpu.Best())
        _mind.Text = If(r.Count = 0, Lang.T("Δεν βρέθηκε", "Not found"), If(engine Is Nothing, "", engine.Title & " · ") & r(0))
    End Sub

    Private Sub ChooseMind()
        Using d As New FolderBrowserDialog With {.UseDescriptionForTitle = True, .Description = Lang.T("Ο φάκελος του LocalMind ή ο φάκελος με τα μοντέλα του", "LocalMind's folder, or the folder with its models")}
            Dim now = LocalMindModels.Roots().FirstOrDefault()
            If now IsNot Nothing Then d.InitialDirectory = now
            If d.ShowDialog(Me) <> DialogResult.OK Then Return
            If LocalMindModels.RootsOf(d.SelectedPath).Count > 0 OrElse Directory.Exists(Path.Combine(d.SelectedPath, "Engine")) Then
                _folder = d.SelectedPath
                ShowMind()
                Return
            End If
        End Using
        MsgDialog.Info(Me, Lang.T("Δεν βρέθηκαν μοντέλα εκεί", "No models were found there"), Lang.T("Διάλεξε τον φάκελο που περιέχει το LocalMind.exe ή τον φάκελο όπου αποθηκεύει τα μοντέλα του.", "Choose the folder that contains LocalMind.exe, or the folder where it stores its models."))
    End Sub

    Private Sub Row(y As Integer, caption As String, c As Choice)
        AddLabel(caption, 24, y + 7, 172, 24, False, 9.5F, True)
        c.Bounds = New Rectangle(Dip(200), Dip(y), Dip(336), Dip(36))
        Body.Controls.Add(c)
    End Sub

    ''' <summary>True when the window has to be rebuilt (language or theme).</summary>
    Public Function Apply() As Boolean
        Dim rebuild = (_lang.Value = "el") <> Lang.Greek OrElse (_theme.Value = "dark") <> Theme.Dark
        _set.Model = _model.Value
        SdEngine.Choice = _set.Model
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
