using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace JandaliCnc4Axis.Application.MainWindow;

public partial class MainWindow : Window
{
    private readonly Dictionary<string, double> _positions = new()
    {
        ["X"] = 0, ["Y"] = 0, ["Z"] = 0, ["A"] = 0
    };

    private bool _arabic;
    private bool _estop;
    private bool _updatingBoardList;
    private const double MinPosition = -1000;
    private const double MaxPosition = 1000;

    private sealed record BoardItem(string FileName, string EnglishName, string ArabicName);

    private readonly List<BoardItem> _boards = new()
    {
        new("GRBL.json", "GRBL Arduino Uno", "GRBL أردوينو أونو"),
        new("LPT-Green-5Axis.json", "LPT Green 5 Axis", "لوحة LPT خضراء - 5 محاور"),
        new("LPT-Blue.json", "LPT Blue", "لوحة LPT زرقاء"),
        new("USB-RnR-Red.json", "USB RnR Red", "لوحة USB الحمراء RnR"),
        new("USB-AKZ250.json", "USB AKZ250", "لوحة USB AKZ250"),
        new("Custom.json", "Custom", "تعريف مخصص")
    };

    public MainWindow()
    {
        InitializeComponent();
        RefreshBoardList();
        JogStepCombo.SelectedIndex = 1;
        UpdateDro();
        ApplyLanguage();
    }

    private double JogStep
    {
        get
        {
            if (JogStepCombo.SelectedItem is ComboBoxItem item &&
                double.TryParse(item.Content?.ToString(), CultureInfo.InvariantCulture, out var value))
                return value;
            return 1.0;
        }
    }

    private void RefreshBoardList()
    {
        var selectedIndex = BoardCombo.SelectedIndex;
        _updatingBoardList = true;
        BoardCombo.ItemsSource = _boards
            .Select(board => _arabic ? board.ArabicName : board.EnglishName)
            .ToList();
        BoardCombo.SelectedIndex = selectedIndex >= 0 ? selectedIndex : 0;
        _updatingBoardList = false;
        LoadSelectedBoardProfile();
    }

    private void JogButton_Click(object sender, RoutedEventArgs e)
    {
        if (_estop)
        {
            SetStatus(_arabic ? "إيقاف الطوارئ مفعل. أعد الضبط أولاً." : "E-STOP is active. Reset it first.");
            return;
        }

        if (sender is not Button button || button.Tag is not string tag) return;
        var parts = tag.Split(',');
        if (parts.Length != 2 || !_positions.ContainsKey(parts[0]) ||
            !int.TryParse(parts[1], out var direction)) return;

        var next = _positions[parts[0]] + (JogStep * direction);
        if (next < MinPosition || next > MaxPosition)
        {
            SetStatus(_arabic ? "تم منع الحركة: حد المحاكاة." : "Move blocked: simulation soft limit.");
            return;
        }

        _positions[parts[0]] = next;
        UpdateDro();
        SetStatus(_arabic ? "تم تحديث إحداثيات المحاكاة فقط." : "Simulation coordinates updated only.");
    }

    private void EStopButton_Click(object sender, RoutedEventArgs e)
    {
        _estop = true;
        SetStatus(_arabic ? "إيقاف الطوارئ الافتراضي مفعل." : "Simulated E-STOP is active.");
    }

    private void ResetEStopButton_Click(object sender, RoutedEventArgs e)
    {
        _estop = false;
        SetStatus(_arabic ? "تمت إعادة ضبط إيقاف المحاكاة." : "Simulation E-STOP reset.");
    }

    private void ZeroButton_Click(object sender, RoutedEventArgs e)
    {
        foreach (var axis in _positions.Keys.ToList()) _positions[axis] = 0;
        UpdateDro();
        SetStatus(_arabic ? "تم تصفير إحداثيات المحاكاة." : "Simulated coordinates zeroed.");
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
        if (BoardCombo.SelectedIndex < 0 || BoardCombo.SelectedIndex >= _boards.Count) return;

        var item = _boards[BoardCombo.SelectedIndex];
        var path = Path.Combine(AppContext.BaseDirectory, "BoardProfiles", item.FileName);
        if (!File.Exists(path))
        {
            BoardStatus.Text = _arabic ? "ملف التعريف غير موجود" : "Profile file not found";
            return;
        }

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            var connection = root.GetProperty("connection");
            var connectionType = connection.TryGetProperty("type", out var typeValue)
                ? typeValue.GetString() ?? "unknown"
                : "unknown";
            var status = connection.TryGetProperty("status", out var statusValue)
                ? statusValue.GetString() ?? "unknown"
                : "unknown";

            BoardStatus.Text = _arabic
                ? $"تم تحميل ملف التعريف: {connectionType} — {status} — محاكاة فقط"
                : $"Profile loaded: {connectionType} — {status} — simulation only";
        }
        catch (Exception ex)
        {
            BoardStatus.Text = (_arabic ? "خطأ في ملف التعريف: " : "Profile error: ") + ex.Message;
        }
    }

    private void UpdateDro()
    {
        XValue.Text = _positions["X"].ToString("F3", CultureInfo.InvariantCulture);
        YValue.Text = _positions["Y"].ToString("F3", CultureInfo.InvariantCulture);
        ZValue.Text = _positions["Z"].ToString("F3", CultureInfo.InvariantCulture);
        AValue.Text = _positions["A"].ToString("F3", CultureInfo.InvariantCulture);
    }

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
        SetStatus(_arabic ? "جاهز — وضع المحاكاة" : "Ready — simulation mode");
    }
}
