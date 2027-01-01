using System.Globalization;
using System.Windows;
using JandaliCnc4Axis.Core.Settings;

namespace JandaliCnc4Axis.Application.MotionPlannerSettingsWindow;

public partial class MotionPlannerSettingsWindow : Window
{
    private readonly MotionPlannerSettings _settings;
    private readonly bool _arabic;

    public MotionPlannerSettingsWindow(MotionPlannerSettings settings, bool arabic)
    {
        InitializeComponent();
        _settings = settings;
        _arabic = arabic;
        LoadValues();
        ApplyLanguage();
    }

    public MotionPlannerSettings? UpdatedSettings { get; private set; }

    private void LoadValues()
    {
        FourAxisCheck.IsChecked = _settings.FourAxisEnabled;
        AAxisCheck.IsChecked = _settings.AAxisEnabled;
        CurveCombo.SelectedIndex = string.Equals(_settings.CurveType, "SCurve", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        RadiusBox.Text = Format(_settings.RotaryRadiusMm);
        JunctionBox.Text = Format(_settings.JunctionDeviationMm);
        SampleBox.Text = Format(_settings.SamplePeriodSeconds);
        LoadAxis("X", _settings.X); LoadAxis("Y", _settings.Y); LoadAxis("Z", _settings.Z); LoadAxis("A", _settings.A);
    }

    private static string Format(double? value) => value?.ToString("G", CultureInfo.InvariantCulture) ?? string.Empty;
    private static double? ParseOptional(string value) =>
        string.IsNullOrWhiteSpace(value) ? null :
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) && double.IsFinite(parsed) ? parsed : double.NaN;

    private void LoadAxis(string axis, AxisMotionLimitSettings value)
    {
        var boxes = Boxes(axis);
        boxes.V.Text = Format(value.MaximumVelocity);
        boxes.Acc.Text = Format(value.MaximumAcceleration);
        boxes.J.Text = Format(value.MaximumJerk);
        boxes.Min.Text = Format(value.Minimum);
        boxes.Max.Text = Format(value.Maximum);
    }

    private (System.Windows.Controls.TextBox V, System.Windows.Controls.TextBox Acc,
        System.Windows.Controls.TextBox J, System.Windows.Controls.TextBox Min,
        System.Windows.Controls.TextBox Max) Boxes(string axis) => axis switch
    {
        "X" => (XVelocity, XAcceleration, XJerk, XMinimum, XMaximum),
        "Y" => (YVelocity, YAcceleration, YJerk, YMinimum, YMaximum),
        "Z" => (ZVelocity, ZAcceleration, ZJerk, ZMinimum, ZMaximum),
        _ => (AVelocity, AAcceleration, AJerk, AMinimum, AMaximum)
    };

    private AxisMotionLimitSettings ReadAxis(string axis, bool required = true)
    {
        var b = Boxes(axis);
        static bool Unset(string text) => string.IsNullOrWhiteSpace(text) ||
            (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && value == 0);
        if (!required && Unset(b.V.Text) && Unset(b.Acc.Text) && Unset(b.J.Text))
            return new AxisMotionLimitSettings();
        if (!TryPositive(b.V.Text, out var velocity) || !TryPositive(b.Acc.Text, out var acceleration) ||
            !TryPositive(b.J.Text, out var jerk))
            throw new InvalidOperationException($"{axis}: velocity, acceleration and jerk must be positive finite values.");
        var min = ParseOptional(b.Min.Text); var max = ParseOptional(b.Max.Text);
        if ((min.HasValue && !double.IsFinite(min.Value)) || (max.HasValue && !double.IsFinite(max.Value)) ||
            (min.HasValue && max.HasValue && min.Value > max.Value))
            throw new InvalidOperationException($"{axis}: travel bounds are invalid.");
        return new AxisMotionLimitSettings { MaximumVelocity = velocity, MaximumAcceleration = acceleration,
            MaximumJerk = jerk, Minimum = min, Maximum = max };
    }

    private static bool TryPositive(string text, out double value) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
        double.IsFinite(value) && value > 0;

    private void ApplyButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var radius = ParseOptional(RadiusBox.Text);
            var junction = ParseOptional(JunctionBox.Text);
            var sample = ParseOptional(SampleBox.Text);
            if ((radius.HasValue && (!double.IsFinite(radius.Value) || radius.Value <= 0)) ||
                !junction.HasValue || !double.IsFinite(junction.Value) || junction.Value <= 0 ||
                !sample.HasValue || !double.IsFinite(sample.Value) || sample.Value <= 0 || sample.Value > 1)
                throw new InvalidOperationException(_arabic
                    ? "تحقق من نصف القطر والانحراف وزمن العينة. القيم يجب أن تكون موجبة وصالحة."
                    : "Radius, junction deviation and sample period must be valid positive values.");
            if (AAxisCheck.IsChecked == true && FourAxisCheck.IsChecked != true)
                throw new InvalidOperationException(_arabic
                    ? "لا يمكن تفعيل A دون تفعيل وضع أربعة محاور."
                    : "A axis cannot be enabled unless four-axis mode is enabled.");
            UpdatedSettings = new MotionPlannerSettings
            {
                CurveType = CurveCombo.SelectedIndex == 1 ? "SCurve" : "Trapezoidal",
                FourAxisEnabled = FourAxisCheck.IsChecked == true,
                AAxisEnabled = AAxisCheck.IsChecked == true,
                RotaryRadiusMm = radius,
                JunctionDeviationMm = junction.Value,
                SamplePeriodSeconds = sample.Value,
                X = ReadAxis("X"), Y = ReadAxis("Y"), Z = ReadAxis("Z"), A = ReadAxis("A", AAxisCheck.IsChecked == true)
            };
            DialogResult = true;
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(this, ex.Message, _arabic ? "إعدادات مخطط الحركة" : "Motion planner settings",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ApplyLanguage()
    {
        FlowDirection = _arabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        Title = Heading.Text = _arabic ? "إعدادات مخطط الحركة — حدود الماكينة المقاسة" : "MOTION PLANNER — measured machine limits";
        FourAxisCheck.Content = _arabic ? "تفعيل التخطيط رباعي المحاور" : "Enable four-axis planning";
        AAxisCheck.Content = _arabic ? "تفعيل المحور A" : "Enable A axis";
        CurveLabel.Text = _arabic ? "منحنى الحركة" : "Curve";
        CurveCombo.Items[0] = new System.Windows.Controls.ComboBoxItem { Content = _arabic ? "شبه منحرف" : "Trapezoidal" };
        CurveCombo.Items[1] = new System.Windows.Controls.ComboBoxItem { Content = _arabic ? "منحنى S سباعي المراحل" : "S-Curve (7 phase)" };
        VelocityHeader.Text = _arabic ? "السرعة القصوى" : "Max velocity";
        AccelerationHeader.Text = _arabic ? "التسارع الأقصى" : "Max acceleration";
        JerkHeader.Text = _arabic ? "الـJerk الأقصى" : "Max jerk";
        MinimumHeader.Text = _arabic ? "الحد الأدنى" : "Minimum";
        MaximumHeader.Text = _arabic ? "الحد الأقصى" : "Maximum";
        RadiusLabel.Text = _arabic ? "نصف قطر الدوران (مم)" : "Rotary radius (mm)";
        JunctionLabel.Text = _arabic ? "انحراف الوصلة (مم)" : "Junction deviation (mm)";
        SampleLabel.Text = _arabic ? "زمن العينة (ث)" : "Sample period (s)";
        UnitsHint.Text = _arabic
            ? "X/Y/Z: مم/ث، مم/ث²، مم/ث³. A: درجة/ث، درجة/ث²، درجة/ث³. أدخل قياسات فعلية؛ الصفر يمنع التخطيط عمداً."
            : "X/Y/Z: mm/s, mm/s², mm/s³. A: deg/s, deg/s², deg/s³. Enter measured values; zero values intentionally block planning.";
        CancelButton.Content = _arabic ? "إلغاء" : "Cancel";
        ApplyButton.Content = _arabic ? "تطبيق" : "Apply";
    }
}