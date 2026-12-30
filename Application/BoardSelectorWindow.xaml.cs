using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using JandaliCnc4Axis.Core.Controllers;

namespace JandaliCnc4Axis.Application.BoardSelectorWindow;

public partial class BoardSelectorWindow : Window
{
    private sealed record BoardCard(string FileName, string DisplayName, string Subtitle,
        string Summary, string Readiness, string VisualLabel, string ConnectorLabel, Brush BoardBrush);

    private readonly bool _arabic;
    public string? SelectedProfileFile { get; private set; }

    public BoardSelectorWindow(bool arabic)
    {
        InitializeComponent();
        _arabic = arabic;
        ApplyLanguage();
        LoadCards();
    }

    private void LoadCards()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "BoardProfiles");
        var preferred = new[]
        {
            "USB-RnR-Red.json", "LPT-Green-5Axis.json", "LPT-Blue.json",
            "USB-AKZ250.json", "GRBL.json", "FluidNC.json", "grblHAL.json", "Custom.json"
        };
        var cards = new List<BoardCard>();
        foreach (var file in preferred)
        {
            var path = Path.Combine(directory, file);
            if (!File.Exists(path)) continue;
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                var root = doc.RootElement;
                var names = root.GetProperty("displayName");
                var displayName = names.GetProperty(_arabic ? "ar" : "en").GetString() ?? file;
                var connection = root.GetProperty("connection");
                var controller = root.GetProperty("controller");
                var axes = controller.GetProperty("supportedAxes").EnumerateArray()
                    .Select(x => x.GetString()).Where(x => !string.IsNullOrWhiteSpace(x)).ToArray();
                var status = connection.TryGetProperty("status", out var st) ? st.GetString() ?? "unverified" : "unverified";
                var pinSummary = BuildPinSummary(root);
                var type = connection.TryGetProperty("type", out var ct) ? ct.GetString() ?? "Unknown" : "Unknown";
                var subtitle = $"{type}  •  {string.Join("/", axes)}";
                var readiness = _arabic ? $"حالة الملف: {ArabicStatus(status)}" : $"Profile: {status}";
                var summary = _arabic
                    ? $"المداخل/المخارج: {pinSummary}. لا توجد مصادقة كهربائية."
                    : $"Pin data: {pinSummary}. No electrical verification.";
                var (brush, visual, connector) = file switch
                {
                    "USB-RnR-Red.json" => (new SolidColorBrush(Color.FromRgb(153, 27, 27)), "RnR", "USB"),
                    "LPT-Green-5Axis.json" => (new SolidColorBrush(Color.FromRgb(22, 101, 52)), "5 AXIS", "DB25"),
                    "LPT-Blue.json" => (new SolidColorBrush(Color.FromRgb(30, 64, 130)), "LPT", "DB25"),
                    "USB-AKZ250.json" => (new SolidColorBrush(Color.FromRgb(71, 85, 105)), "AKZ250", "USB"),
                    "GRBL.json" => (new SolidColorBrush(Color.FromRgb(30, 64, 90)), "GRBL", "COM"),
                    "FluidNC.json" => (new SolidColorBrush(Color.FromRgb(13, 105, 105)), "FluidNC", "Wi-Fi/USB"),
                    "grblHAL.json" => (new SolidColorBrush(Color.FromRgb(67, 56, 120)), "grblHAL", "USB/COM"),
                    _ => (new SolidColorBrush(Color.FromRgb(71, 85, 105)), "CUSTOM", "Manual")
                };
                cards.Add(new BoardCard(file, displayName, subtitle, summary, readiness, visual, connector, brush));
            }
            catch (Exception ex) when (ex is IOException or JsonException or KeyNotFoundException)
            {
                // Invalid profiles are omitted; the main profile validator remains authoritative.
            }
        }
        BoardCards.ItemsSource = cards;
    }

    private static string BuildPinSummary(JsonElement root)
    {
        if (!root.TryGetProperty("pins", out var pins) || !pins.TryGetProperty("axes", out var axes))
            return "not defined";
        var assigned = 0;
        var total = 0;
        foreach (var axis in axes.EnumerateObject())
        {
            foreach (var key in new[] { "step", "dir" })
            {
                total++;
                if (axis.Value.TryGetProperty(key, out var value) &&
                    value.ValueKind != JsonValueKind.Null &&
                    (value.ValueKind != JsonValueKind.String || !string.IsNullOrWhiteSpace(value.GetString())))
                    assigned++;
            }
        }
        return $"{assigned}/{total} axis Step/Dir fields assigned";
    }

    private static string ArabicStatus(string status) => status switch
    {
        "profile_only_no_plugin" => "ملف فقط؛ إضافة الشركة مطلوبة",
        "profile_only_unverified" => "غير متحقق",
        "profile_template_unverified" => "قالب غير متحقق",
        "profile_only_not_connected" => "ملف فقط؛ غير متصل",
        "profile_template_requires_firmware_validation" => "قالب؛ يتطلب تحقق البرنامج الثابت",
        "requires_user_configuration" => "يتطلب إعداداً يدوياً",
        _ => status
    };

    private void SelectBoard_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string file } && !string.IsNullOrWhiteSpace(file))
        {
            SelectedProfileFile = file;
            DialogResult = true;
            Close();
        }
    }

    private void AutoDetect_Click(object sender, RoutedEventArgs e)
    {
        var scan = ControllerDiscovery.ScanReadOnly();
        var ports = scan.ComPorts.Count == 0
            ? (_arabic ? "لا توجد منافذ COM نشطة." : "No active COM ports found.")
            : string.Join(Environment.NewLine, scan.ComPorts.Select(p => $"• {p}"));
        var ids = scan.RegisteredUsbIds.Count == 0
            ? (_arabic ? "لم تُقرأ أي معرفات USB من سجل Windows." : "No USB VID/PID entries could be read from the Windows device registry.")
            : string.Join(Environment.NewLine, scan.RegisteredUsbIds.Take(12).Select(id => $"• {id}"));
        var explanation = _arabic
            ? string.Join(Environment.NewLine, new[]
            {
                "نتيجة الفحص للقراءة فقط:",
                "",
                "منافذ COM:",
                ports,
                "",
                "معرفات USB المسجلة في Windows (قد تشمل أجهزة غير متصلة حالياً):",
                ids,
                "",
                "لم تتضمن ملفات البورد الحالية بصمات VID/PID موثقة، لذلك لم يتم اختيار بورد تلقائياً. يلزم تعريف الشركة أو مصافحة بروتوكول موثوقة. لم يتم فتح أي منفذ ولم تُرسل أوامر."
            })
            : string.Join(Environment.NewLine, new[]
            {
                "Read-only scan result:",
                "",
                "Active COM ports:",
                ports,
                "",
                "USB IDs recorded in Windows (may include devices not currently connected):",
                ids,
                "",
                "The current board profiles do not contain verified VID/PID fingerprints, so no board was auto-selected. A vendor driver or trusted protocol handshake is required. No port was opened and no commands were sent."
            });
        MessageBox.Show(this, explanation, _arabic ? "فحص اللوحات" : "Controller auto-detect",
            MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void ApplyLanguage()
    {
        HeadingText.Text = _arabic ? "اختيار لوحة التحكم" : "SELECT CONTROLLER BOARD";
        SafetyText.Text = _arabic
            ? "اختيار الملف يحمّل بياناته المرجعية فقط. تبقى حركة العتاد معطلة حتى التحقق من الطراز والأسلاك والبرنامج الثابت وسلسلة الأمان المستقلة."
            : "Selecting a profile loads its reference data only. Hardware motion remains disabled until exact model, wiring, firmware and independent safety are verified.";
        AutoDetectButton.Content = _arabic ? "فحص تلقائي USB / COM" : "AUTO-DETECT USB / COM";
        FooterText.Text = _arabic
            ? "لوحات LPT تحتاج اختياراً يدوياً. الفحص لا يفتح قناة حركة ولا يرسل أوامر."
            : "LPT boards require manual selection. Detection never opens a motion channel or sends commands.";
        FlowDirection = _arabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
    }
}