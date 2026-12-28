using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using JandaliCnc4Axis.Core.Models;
using JandaliCnc4Axis.Core.Profiles;
using JandaliCnc4Axis.Core.Settings;

namespace JandaliCnc4Axis.Application.MainWindow;

public partial class MainWindow : Window
{
    private sealed record BoardItem(string FileName, BoardProfile Profile);

    private readonly List<BoardItem> _boards = new();
    private ApplicationSettings _settings = new();
    private MachineState _machineState = MachineState.CreateFourAxisSimulation();
    private bool _arabic;
    private bool _updatingBoardList;
    private bool _settingsLoaded;

    private string UserSettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "JandaliCnc4Axis", "Settings.json");

    private string BundledSettingsPath => Path.Combine(
        AppContext.BaseDirectory, "Application", "Settings", "Settings.json");

    public MainWindow()
    {
        InitializeComponent();

        var sourcePath = File.Exists(UserSettingsPath) ? UserSettingsPath : BundledSettingsPath;
        var settingsResult = SettingsLoader.LoadFromFile(sourcePath);
        _settingsLoaded = settingsResult.IsSuccess;
        _settings = settingsResult.Settings ?? CreateSafeSimulationSettings();
        _arabic = _settings.Ui.Language == "ar";
        _machineState = CreateSimulationState(_settings);

        ConfigureJogStep(_settings.Simulation.JogStepMm);
        LoadBoardProfiles();
        RefreshBoardList();
        ApplyLanguage();

        if (!_settingsLoaded)
            SetStatus((_arabic ? "تعذر تحميل الإعدادات؛ تعمل الواجهة بإعدادات محاكاة آمنة مؤقتة: " : "Settings could not be loaded; safe in-memory simulation settings are active: ")
                + string.Join(" | ", settingsResult.Errors));
        else
            SetStatus(_arabic ? "جاهز — وضع المحاكاة" : "Ready — simulation mode");
    }

    private static ApplicationSettings CreateSafeSimulationSettings() => new()
    {
        SchemaVersion = 1,
        Ui = new UiSettings { Language = "en", Theme = "dark" },
        Machine = new MachineSettings
        {
            Units = "mm",
            ActiveAxes = new() { "X", "Y", "Z", "A" },
            PreparedAxes = new() { "X", "Y", "Z", "A", "B" }
        },
        Controller = new ControllerSettings
        {
            SelectedProfile = "GRBL.json",
            HardwareMotionEnabled = false
        },
        Simulation = new SimulationSettings
        {
            Enabled = true,
            JogStepMm = 1.0,
            SoftLimitsMm = new SoftLimitSettings { Minimum = -1000, Maximum = 1000 }
        },
        Safety = new SafetySettings
        {
            RequireExternalHardwiredEStop = true,
            AllowMotionWithoutVerifiedProfile = false
        }
    };

    private static MachineState CreateSimulationState(ApplicationSettings settings)
    {
        var limits = settings.Simulation.SoftLimitsMm;
        var axes = settings.Machine.ActiveAxes
            .Select(name => Enum.Parse<AxisId>(name, ignoreCase: true))
            .Select(axis => new AxisState(axis,
                minimum: limits.Minimum,
                maximum: limits.Maximum));
        return new MachineState(axes, isSimulation: true);
    }

    private double JogStep
    {
        get
        {
            if (JogStepCombo.SelectedItem is ComboBoxItem item &&
                double.TryParse(item.Content?.ToString(), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out var value) &&
                double.IsFinite(value) && value > 0)
                return value;
            return _settings.Simulation.JogStepMm;
        }
    }

    private void ConfigureJogStep(double value)
    {
        var item = JogStepCombo.Items.OfType<ComboBoxItem>().FirstOrDefault(candidate =>
            double.TryParse(candidate.Content?.ToString(), NumberStyles.Float,
                CultureInfo.InvariantCulture, out var candidateValue) &&
            Math.Abs(candidateValue - value) < 0.0000001);

        if (item is null)
        {
            item = new ComboBoxItem { Content = value.ToString("0.###", CultureInfo.InvariantCulture) };
            JogStepCombo.Items.Add(item);
        }

        JogStepCombo.SelectedItem = item;
    }

    private void LoadBoardProfiles()
    {
        _boards.Clear();
        var directory = Path.Combine(AppContext.BaseDirectory, "BoardProfiles");
        if (!Directory.Exists(directory))
            return;

        foreach (var path in Directory.GetFiles(directory, "*.json").OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase))
        {
            var result = BoardProfileLoader.LoadFromFile(path);
            if (result.IsValid && result.Profile is not null)
                _boards.Add(new BoardItem(Path.GetFileName(path), result.Profile));
        }
    }

    private void RefreshBoardList()
    {
        var selectedFile = BoardCombo.SelectedIndex >= 0 && BoardCombo.SelectedIndex < _boards.Count
            ? _boards[BoardCombo.SelectedIndex].FileName
            : _settings.Controller.SelectedProfile;

        _updatingBoardList = true;
        BoardCombo.ItemsSource = _boards
            .Select(board => _arabic ? board.Profile.ArabicName : board.Profile.EnglishName)
            .ToList();

        var selectedIndex = _boards.FindIndex(board =>
            string.Equals(board.FileName, selectedFile, StringComparison.OrdinalIgnoreCase));
        BoardCombo.SelectedIndex = selectedIndex >= 0 ? selectedIndex : (_boards.Count > 0 ? 0 : -1);
        _updatingBoardList = false;
        LoadSelectedBoardProfile();
    }

    private void JogButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not string tag)
            return;

        var parts = tag.Split(',');
        if (parts.Length != 2 ||
            !Enum.TryParse<AxisId>(parts[0], ignoreCase: true, out var axis) ||
            !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var direction) ||
            direction is not (-1 or 1))
            return;

        if (!_machineState.TryJog(axis, JogStep * direction, out var next))
        {
            var message = _machineState.IsEmergencyStopActive
                ? (_arabic ? "إيقاف الطوارئ الافتراضي مفعل. أعد الضبط أولاً." : "Simulated E-STOP is active. Reset it first.")
                : (_arabic ? "تم منع الحركة: المحور أو حد المحاكاة." : "Jog blocked: axis unavailable or simulation soft limit reached.");
            SetStatus(message);
            return;
        }

        _machineState = next;
        UpdateDro();
        SetStatus(_arabic ? "تم تحديث إحداثيات المحاكاة فقط." : "Simulation coordinates updated only.");
    }

    private void EStopButton_Click(object sender, RoutedEventArgs e)
    {
        _machineState = _machineState.SetEmergencyStop(true);
        SetStatus(_arabic ? "إيقاف الطوارئ الافتراضي مفعل." : "Simulated E-STOP is active.");
    }

    private void ResetEStopButton_Click(object sender, RoutedEventArgs e)
    {
        _machineState = _machineState.SetEmergencyStop(false);
        SetStatus(_arabic ? "تمت إعادة ضبط إيقاف المحاكاة." : "Simulation E-STOP reset.");
    }

    private void ZeroButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _machineState = _machineState.ZeroAll();
            UpdateDro();
            SetStatus(_arabic ? "تم تصفير إحداثيات المحاكاة." : "Simulated coordinates zeroed.");
        }
        catch (InvalidOperationException)
        {
            SetStatus(_arabic ? "لا يمكن التصفير: الصفر خارج حدود أحد المحاور." : "Zero rejected: zero is outside an axis soft limit.");
        }
    }

    private void SaveSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        _settings.Ui.Language = _arabic ? "ar" : "en";
        _settings.Simulation.JogStepMm = JogStep;
        if (BoardCombo.SelectedIndex >= 0 && BoardCombo.SelectedIndex < _boards.Count)
            _settings.Controller.SelectedProfile = _boards[BoardCombo.SelectedIndex].FileName;

        // This phase must never persist an enabled hardware-motion setting.
        _settings.Controller.HardwareMotionEnabled = false;
        _settings.Safety.RequireExternalHardwiredEStop = true;
        _settings.Safety.AllowMotionWithoutVerifiedProfile = false;

        var result = SettingsStore.SaveToFile(UserSettingsPath, _settings);
        if (!result.IsSuccess)
        {
            SetStatus((_arabic ? "فشل حفظ الإعدادات: " : "Settings save failed: ")
                + string.Join(" | ", result.Errors));
            return;
        }

        _settingsLoaded = true;
        SetStatus(result.BackupPath is null
            ? (_arabic ? "تم حفظ الإعدادات في ملف المستخدم." : "Settings saved to your user profile.")
            : (_arabic ? "تم حفظ الإعدادات وإنشاء نسخة احتياطية." : "Settings saved; previous settings were backed up."));
    }

    private void LanguageButton_Click(object sender, RoutedEventArgs e)
    {
        _arabic = !_arabic;
        ApplyLanguage();
    }

    private void BoardCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_updatingBoardList)
            LoadSelectedBoardProfile();
    }

    private void LoadSelectedBoardProfile()
    {
        if (BoardCombo.SelectedIndex < 0 || BoardCombo.SelectedIndex >= _boards.Count)
        {
            BoardStatus.Text = _arabic ? "لا توجد ملفات تعريف صالحة" : "No valid board profiles found";
            return;
        }

        var profile = _boards[BoardCombo.SelectedIndex].Profile;
        var readiness = profile.Readiness == BoardProfileReadiness.Incomplete
            ? (_arabic ? "غير مكتمل" : "Incomplete")
            : (_arabic ? "غير متحقق عتادياً" : "Hardware unverified");

        BoardStatus.Text = _arabic
            ? $"{profile.ConnectionType} — {readiness} — محاكاة فقط"
            : $"{profile.ConnectionType} — {readiness} — simulation only";
    }

    private void UpdateDro()
    {
        XValue.Text = ReadAxis(AxisId.X);
        YValue.Text = ReadAxis(AxisId.Y);
        ZValue.Text = ReadAxis(AxisId.Z);
        AValue.Text = ReadAxis(AxisId.A);
    }

    private string ReadAxis(AxisId axis) =>
        _machineState.Axes.TryGetValue(axis, out var state)
            ? state.Position.ToString("F3", CultureInfo.InvariantCulture)
            : "—";

    private void SetStatus(string message) => StatusText.Text = message;

    private void ApplyLanguage()
    {
        FlowDirection = _arabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        LanguageButton.Content = _arabic ? "English" : "العربية";
        EStopButton.Content = _arabic ? "إيقاف طارئ" : "E-STOP";
        Title = _arabic ? "جندالي CNC أربعة محاور" : "JANDALI CNC 4 AXIS";
        AppTitle.Text = Title;
        ModeLabel.Text = _arabic ? "محاكاة فقط — التحكم الحقيقي معطل" : "SIMULATION ONLY — HARDWARE MOTION DISABLED";
        BoardLabel.Text = _arabic ? "لوحة التحكم" : "Control board";
        DroHeading.Text = _arabic ? "قراءة الإحداثيات الرقمية" : "Digital Readout (DRO)";
        ControlHeading.Text = _arabic ? "أدوات التحكم" : "Machine controls";
        JogStepLabel.Text = _arabic ? "خطوة التحريك (مم)" : "Jog step (mm)";
        ZeroButton.Content = _arabic ? "تصفير إحداثيات المحاكاة" : "Zero simulated coordinates";
        ResetEStopButton.Content = _arabic ? "إعادة ضبط الطوارئ (محاكاة)" : "Reset E-STOP (simulation)";
        SaveSettingsButton.Content = _arabic ? "حفظ الإعدادات" : "Save settings";
        StatusHeading.Text = _arabic ? "الحالة" : "Status";
        SafetyNote.Text = _arabic
            ? "لا يوجد اتصال عتادي أو إرسال نبضات للمحركات في هذه النسخة."
            : "No hardware connection or motor pulses are possible in this build.";
        SimulationReadout.Text = _arabic
            ? $"خطوة التحريك: {JogStep:F3} مم | إحداثيات محاكاة فقط"
            : $"Jog step: {JogStep:F3} mm | Simulated coordinates only";
        FooterText.Text = _arabic
            ? "JANDALI CNC 4 AXIS | الإصدار التأسيسي 0.1.0 | محاكاة فقط"
            : "JANDALI CNC 4 AXIS | Foundation build 0.1.0 | Simulation only";
        RefreshBoardList();
    }
}