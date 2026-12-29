using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using JandaliCnc4Axis.Core.Cam;
using JandaliCnc4Axis.Core.Projects;

namespace JandaliCnc4Axis.Application.DrawingWindow;

public partial class ToolpathSimulationWindow : Window
{
    private readonly ProjectDocument _project;
    private readonly IReadOnlyList<GeneratedOperationToolpath> _toolpaths;
    private readonly bool _arabic;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private ToolpathSimulationResult _result;
    private int _frameIndex;
    private bool _changingProgress;

    public event Action<Guid?, int>? FrameChanged;

    public ToolpathSimulationWindow(ProjectDocument project,
        IReadOnlyList<GeneratedOperationToolpath> toolpaths, bool arabic = false)
    {
        InitializeComponent();
        _project = project;
        _toolpaths = toolpaths;
        _arabic = arabic;
        _result = ToolpathSimulator.Simulate(_project, _toolpaths);
        _timer.Tick += Timer_Tick;
        ApplyLanguage();
        ProgressSlider.Maximum = Math.Max(0, _result.Frames.Count - 1);
        RenderPreview();
        UpdatePlaybackState();
    }

    private void ApplyLanguage()
    {
        FlowDirection = _arabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        Title = _arabic ? "جندالي — محاكاة مسارات القطع" : "JANDALI — Toolpath Simulation";
        PlayPauseButton.Content = _arabic ? "تشغيل" : "Play";
        BackButton.Content = _arabic ? "خطوة للخلف" : "Step Back";
        ForwardButton.Content = _arabic ? "خطوة للأمام" : "Step Forward";
        SpeedLabel.Text = _arabic ? "السرعة" : "Speed";
        ProgressLabel.Text = _arabic ? "التقدم" : "Progress";
        VerifyButton.Content = _arabic ? "تحقق" : "Verify";
        GCodeButton.Content = _arabic ? "معاينة وتصدير G-code" : "G-code Preview / Export";
        ArcOutputCheck.Content = _arabic ? "تفعيل الأقواس G2/G3" : "Enable G2/G3 arcs";
        LimitsLabel.Text = _arabic ? "حدود حركة الآلة X/Y/Z/A (الأدنى، الأعلى)" : "Machine limits X/Y/Z/A (min,max)";
        HolderLabel.Text = _arabic ? "قطر الحامل / طوله / الإزاحة بعد الحد القاطع" : "Holder diameter / length / tool stickout";
        RapidRateLabel.Text = _arabic ? "سرعة الحركة السريعة" : "Rapid mm/min";
        LegendText.Text = _arabic
            ? "السريعة/الرفع: أزرق   الدخول/الخروج: بنفسجي   القطع: برتقالي   نقطة الصفر: أخضر   الأداة: أصفر"
            : "Rapid / Retract: blue   Lead-in / Lead-out: purple   Cutting: orange   Origin: green   Tool: yellow";
    }

    private void PlayPause_Click(object sender, RoutedEventArgs e)
    {
        if (_result.Frames.Count == 0) return;
        if (_timer.IsEnabled) _timer.Stop(); else
        {
            if (_frameIndex >= _result.Frames.Count - 1) SetFrame(0);
            _timer.Start();
        }
        UpdatePlaybackState();
    }

    private void Back_Click(object sender, RoutedEventArgs e) { _timer.Stop(); SetFrame(_frameIndex - 1); UpdatePlaybackState(); }
    private void Forward_Click(object sender, RoutedEventArgs e) { _timer.Stop(); SetFrame(_frameIndex + 1); UpdatePlaybackState(); }

    private void Timer_Tick(object? sender, EventArgs e)
    {
        var increment = Math.Max(1, (int)Math.Round(SpeedSlider.Value));
        SetFrame(_frameIndex + increment);
        if (_frameIndex >= _result.Frames.Count - 1) _timer.Stop();
        UpdatePlaybackState();
    }

    private void ProgressSlider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_changingProgress || _result is null || _result.Frames.Count == 0) return;
        _timer.Stop();
        SetFrame((int)Math.Round(ProgressSlider.Value), false);
        UpdatePlaybackState();
    }

    private void SetFrame(int index, bool updateSlider = true)
    {
        if (_result.Frames.Count == 0) { _frameIndex = 0; return; }
        _frameIndex = Math.Clamp(index, 0, _result.Frames.Count - 1);
        if (updateSlider)
        {
            _changingProgress = true;
            ProgressSlider.Value = _frameIndex;
            _changingProgress = false;
        }
        var p = _result.Frames[_frameIndex].Position;
        CoordinateText.Text = $"X: {p.X:0.###}   Y: {p.Y:0.###}   Z: {p.Z:0.###}   A: {(p.A.HasValue ? p.A.Value.ToString("0.###", CultureInfo.InvariantCulture) : "—")}   |   {_frameIndex + 1}/{_result.Frames.Count}";
        RenderPreview();
        var frame = _result.Frames[_frameIndex];
        FrameChanged?.Invoke(frame.OperationId, frame.SegmentIndex);
    }

    private void UpdatePlaybackState()
    {
        PlayPauseButton.Content = _timer.IsEnabled
            ? (_arabic ? "إيقاف مؤقت" : "Pause")
            : (_arabic ? "تشغيل" : "Play");
        BackButton.IsEnabled = _result.Frames.Count > 0 && _frameIndex > 0;
        ForwardButton.IsEnabled = _result.Frames.Count > 0 && _frameIndex < _result.Frames.Count - 1;
    }


    private void GCode_Click(object sender, RoutedEventArgs e)
    {
        var angles = _toolpaths.SelectMany(path => path.Moves)
            .Where(move => move.Position.A.HasValue)
            .Select(move => move.Position.A!.Value).Distinct().ToArray();
        if (angles.Length > 1)
        {
            MessageBox.Show(this, _arabic ? "المسارات تحتوي زوايا A متعددة. يلزم تقسيمها إلى عمليات فهرسة مستقلة." :
                "Multiple A angles were found. Split them into separate indexed operations before export.",
                _arabic ? "محور A" : "A-axis", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var enableA = angles.Length == 1;
        var generated = GCodeGenerator.Generate(_project, _toolpaths, _result,
            new GCodeGenerationOptions
            {
                UseInches = string.Equals(_project.Units, "inch", StringComparison.OrdinalIgnoreCase),
                EnableA = enableA,
                ExplicitAAngleDegrees = enableA ? angles[0] : null,
                WorkCoordinateSystem = "G54",
                EnableArcs = ArcOutputCheck.IsChecked == true,
                SafeZ = null
            });
        if (!generated.IsValid)
        {
            MessageBox.Show(this, string.Join(Environment.NewLine, generated.Errors),
                _arabic ? "تعذر توليد G-code" : "G-code generation blocked",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        var preview = new GCodePreviewWindow(generated, _arabic,
            (operationId, moveIndex) => SelectFrameForMove(operationId, moveIndex));
        preview.Owner = this;
        FrameChanged += preview.SyncToFrame;
        preview.Closed += (_, _) => FrameChanged -= preview.SyncToFrame;
        preview.Show();
    }

    private void SelectFrameForMove(Guid? operationId, int? moveIndex)
    {
        if (moveIndex is not int segment) return;
        for (var i = 0; i < _result.Frames.Count; i++)
        {
            var frame = _result.Frames[i];
            if (frame.OperationId == operationId && frame.SegmentIndex == segment)
            {
                SetFrame(i);
                return;
            }
        }
    }

    private void Verify_Click(object sender, RoutedEventArgs e)
    {
        if (!TryLimits(XMinBox, XMaxBox, "X", out var x) ||
            !TryLimits(YMinBox, YMaxBox, "Y", out var y) ||
            !TryLimits(ZMinBox, ZMaxBox, "Z", out var z) ||
            !TryLimits(AMinBox, AMaxBox, "A", out var a) ||
            !TryOptional(HolderDiameterBox, out var holderDiameter) ||
            !TryOptional(HolderLengthBox, out var holderLength) ||
            !TryOptional(ToolStickoutBox, out var holderOffset) ||
            !TryPositive(RapidRateBox, out var rapidRate))
        {
            MessageBox.Show(this, _arabic ? "تحقق من القيم الرقمية. يجب إدخال الحدين معاً لكل محور." :
                "Check numeric values. Both minimum and maximum are required for each configured axis.",
                _arabic ? "قيم غير صالحة" : "Invalid values", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _result = ToolpathSimulator.Simulate(_project, _toolpaths, new ToolpathSimulationOptions
        {
            RapidRate = rapidRate, MaximumInterpolationStep = 1,
            XLimits = x, YLimits = y, ZLimits = z, ALimits = a,
            HolderDiameter = holderDiameter, HolderLength = holderLength, ToolStickout = holderOffset
        });
        _frameIndex = 0;
        ProgressSlider.Maximum = Math.Max(0, _result.Frames.Count - 1);
        ProgressSlider.Value = 0;
        RenderPreview();
        UpdatePlaybackState();
    }

    private bool TryLimits(TextBox minBox, TextBox maxBox, string axis, out SimulationAxisLimits? limits)
    {
        limits = null;
        var minText = minBox.Text.Trim();
        var maxText = maxBox.Text.Trim();
        if (minText.Length == 0 && maxText.Length == 0) return true;
        if (!double.TryParse(minText, NumberStyles.Float, CultureInfo.InvariantCulture, out var min) ||
            !double.TryParse(maxText, NumberStyles.Float, CultureInfo.InvariantCulture, out var max) ||
            !double.IsFinite(min) || !double.IsFinite(max) || min > max) return false;
        limits = new SimulationAxisLimits(min, max);
        return true;
    }

    private static bool TryOptional(TextBox box, out double? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(box.Text)) return true;
        if (!double.TryParse(box.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) || !double.IsFinite(parsed))
            return false;
        value = parsed;
        return true;
    }

    private static bool TryPositive(TextBox box, out double value) =>
        double.TryParse(box.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
        double.IsFinite(value) && value > 0;

    private void PreviewCanvas_SizeChanged(object sender, SizeChangedEventArgs e) => RenderPreview();

    private void RenderPreview()
    {
        if (PreviewCanvas is null) return;
        PreviewCanvas.Children.Clear();
        var stock = _project.Stock;
        var cam = _project.Cam;
        if (stock is null || stock.Length is not double length || stock.Width is not double width ||
            cam is null || cam.WorkOriginX is not double ox || cam.WorkOriginY is not double oy) return;
        var w = PreviewCanvas.ActualWidth;
        var h = PreviewCanvas.ActualHeight;
        if (w < 20 || h < 20 || length <= 0 || width <= 0) return;
        var scale = Math.Min((w - 48) / length, (h - 48) / width);
        var left = (w - length * scale) / 2;
        var top = (h - width * scale) / 2;
        Point Screen(ToolpathPosition p) => new(left + (p.X - ox) * scale, top + (width - (p.Y - oy)) * scale);

        var stockOutline = new Rectangle
        {
            Width = length * scale, Height = width * scale,
            Stroke = Brushes.WhiteSmoke, StrokeThickness = 2,
            Fill = new SolidColorBrush(Color.FromArgb(22, 148, 163, 184))
        };
        Canvas.SetLeft(stockOutline, left);
        Canvas.SetTop(stockOutline, top);
        PreviewCanvas.Children.Add(stockOutline);

        var origin = new Ellipse { Width = 9, Height = 9, Fill = Brushes.LimeGreen };
        Canvas.SetLeft(origin, left - 4.5); Canvas.SetTop(origin, top + width * scale - 4.5);
        PreviewCanvas.Children.Add(origin);

        foreach (var path in _toolpaths)
        {
            ToolpathPosition? previous = null;
            foreach (var move in path.Moves)
            {
                if (previous is not null)
                {
                    var a = Screen(previous); var b = Screen(move.Position);
                    var line = new Line { X1 = a.X, Y1 = a.Y, X2 = b.X, Y2 = b.Y,
                        Stroke = BrushFor(move.Kind), StrokeThickness = move.Kind == ToolpathMoveKind.Rapid ? 1.4 : 2.2,
                        Opacity = move.Kind == ToolpathMoveKind.Rapid ? 0.7 : 1 };
                    PreviewCanvas.Children.Add(line);
                }
                previous = move.Position;
            }
        }

        if (_result.Frames.Count > 0)
        {
            var current = Screen(_result.Frames[_frameIndex].Position);
            var marker = new Ellipse { Width = 14, Height = 14, Fill = Brushes.Gold,
                Stroke = Brushes.Black, StrokeThickness = 1.5 };
            Canvas.SetLeft(marker, current.X - 7); Canvas.SetTop(marker, current.Y - 7);
            PreviewCanvas.Children.Add(marker);
        }

        var errorCount = _result.Verification.Findings.Count(x => x.Severity == SimulationSeverity.Error);
        var warningCount = _result.Verification.Findings.Count(x => x.Severity == SimulationSeverity.Warning);
        var state = _result.Verification.Overall.ToString();
        var firstFinding = _result.Verification.Findings.FirstOrDefault(x => x.Severity != SimulationSeverity.Pass)?.Message ?? "No geometric violations found.";
        VerificationText.Text = $"{state} | Errors: {errorCount} | Warnings: {warningCount} | Feed: {_result.FeedDistance:0.##} | Rapid: {_result.RapidDistance:0.##} | Time: {_result.TotalTimeSeconds:0.##} s | {firstFinding}";
        VerificationText.Foreground = _result.Verification.HasErrors ? Brushes.OrangeRed :
            _result.Verification.HasWarnings ? Brushes.Gold : Brushes.LightGreen;
    }

    private static Brush BrushFor(ToolpathMoveKind kind) => kind switch
    {
        ToolpathMoveKind.Rapid or ToolpathMoveKind.Retract => Brushes.DeepSkyBlue,
        ToolpathMoveKind.LeadIn or ToolpathMoveKind.LeadOut => Brushes.MediumPurple,
        _ => Brushes.Orange
    };

    protected override void OnClosed(EventArgs e) { _timer.Stop(); base.OnClosed(e); }
}