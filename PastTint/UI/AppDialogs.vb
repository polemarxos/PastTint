Imports System.Drawing
Imports System.IO
Imports System.Windows.Forms

Public Class SettingsDialog
    Inherits DialogBase

    Private ReadOnly _lang As New Choice, _theme As New Choice, _device As New Choice
    Private ReadOnly _set As AppSettings

    Public Sub New(settings As AppSettings)
        MyBase.New(Lang.T("Ρυθμίσεις", "Settings"), 560, 400)
        _set = settings
        Row(20, Lang.T("Συσκευή", "Device"), _device)
        _device.Add("auto", Lang.T("Αυτόματα (προτείνεται)", "Automatic (recommended)"))
        For Each g In Gpu.List()
            _device.Add("gpu:" & g.Name, $"{g.Name} ({g.VramGb:0.#} GB)")
        Next
        _device.Add("cpu", Lang.T("Επεξεργαστής (αργό)", "Processor (slow)"))
        _device.Value = settings.Device
        Row(72, Lang.T("Γλώσσα", "Language"), _lang)
        _lang.Add("el", "Ελληνικά") : _lang.Add("en", "English")
        _lang.Value = If(Lang.Greek, "el", "en")
        Row(124, Lang.T("Εμφάνιση", "Appearance"), _theme)
        _theme.Add("dark", Lang.T("Σκούρα", "Dark")) : _theme.Add("light", Lang.T("Φωτεινή", "Light"))
        _theme.Value = If(settings.Dark, "dark", "light")
        AddLabel(Lang.T("Χώρος στον δίσκο", "Disk space"), 24, 186, 170, 24, False, 9.5F, True)
        Dim tools = Directory.GetFiles(Paths.Tools, "*", SearchOption.AllDirectories).Sum(Function(f) New FileInfo(f).Length)
        AddLabel(Lang.T($"Μοντέλα και εργαλεία: {Fmt.Bytes(tools)}", $"Models and tools: {Fmt.Bytes(tools)}"), 200, 187, 336, 24, True, 9)
        Dim open As New Btn(Lang.T("Άνοιγμα φακέλου", "Open folder"), "folder") With {.Top = Dip(220)}
        AddHandler open.Click, Sub() Shell_.Open(Paths.BaseDir)
        Body.Controls.Add(open)
        Dim logBtn As New Btn(Lang.T("Αρχείο καταγραφής", "Log file"), "info") With {.Top = Dip(220)}
        logBtn.Left = Dip(536) - logBtn.Width
        open.Left = logBtn.Left - Dip(8) - open.Width
        AddHandler logBtn.Click, Sub() If File.Exists(Log.FilePath) Then Shell_.Open(Log.FilePath)
        Body.Controls.Add(logBtn)
        AddLabel("PastTint " & GetType(SettingsDialog).Assembly.GetName().Version.ToString(3) & Lang.T(" · όλα γίνονται στον υπολογιστή σου", " · everything runs on your computer"), 24, 292, 512, 22, True, 9)
        AddButton(Lang.T("Αποθήκευση", "Save"), Look.Primary, DialogResult.OK)
        AddButton(Lang.T("Άκυρο", "Cancel"), Look.Normal, DialogResult.Cancel)
    End Sub

    Private Sub Row(y As Integer, caption As String, c As Choice)
        AddLabel(caption, 24, y + 7, 172, 24, False, 9.5F, True)
        c.Bounds = New Rectangle(Dip(200), Dip(y), Dip(336), Dip(36))
        Body.Controls.Add(c)
    End Sub

    ''' <summary>True when the window has to be rebuilt (language or theme).</summary>
    Public Function Apply() As Boolean
        Dim rebuild = (_lang.Value = "el") <> Lang.Greek OrElse (_theme.Value = "dark") <> Theme.Dark
        _set.Device = _device.Value
        _set.Language = _lang.Value
        _set.Dark = _theme.Value = "dark"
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
