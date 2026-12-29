using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using JandaliCnc4Axis.Core.Cam;
using JandaliCnc4Axis.Core.Projects;

namespace JandaliCnc4Axis.Application.DrawingWindow;

public partial class GCodePreviewControl : UserControl
{
    private ProjectDocument? _project;
    private IReadOnlyList<GeneratedOperationToolpath>? _toolpaths;
    private ToolpathSimulationResult? _verification;
    private GCodeGenerationOptions? _options;
    private bool _arabic;
    private Action<Guid?, int?>? _selectSimulationMove;
    private double? _indexedAngle;
    private PostProcessorOutput? _output;
    private bool _syncing;
    private bool _initializing = true;

    public GCodePreviewControl()
    {
        InitializeComponent();
        _initializing = true;
        ProcessorSelector.ItemsSource = PostProcessorCatalog.All;
        ProcessorSelector.DisplayMemberPath = "Metadata.DisplayName";
        ProcessorSelector.SelectedIndex = 0;
        _initializing = false;
        Clear();
    }

    private Window HostWindow => Window.GetWindow(this) ?? throw new InvalidOperationException("The G-code preview must be attached to its host Window before export.");

    public void SetLanguage(bool arabic)
    {
        _arabic = arabic;
        FlowDirection = arabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        ProcessorLabel.Text = arabic ? "معالج التصدير:" : "Post-processor:";
        AEnableCheck.Content = arabic ? "تفعيل محور A المفهرس (اختياري)" : "Enable indexed A (explicit opt-in)";
        ExportButton.Content = arabic ? "تصدير .nc / .gcode" : "Export .nc / .gcode";
        SafetyText.Text = arabic ? "معاينة وتصدير نصي دون اتصال فقط. لا يوجد اتصال بالمتحكم." : "Offline text preview/export only. No controller transport.";
        if (_project is not null && _toolpaths is not null && _verification is not null && _options is not null)
            RefreshProcessor();
        else
        {
            ValidationText.Text = arabic
                ? "ولّد المسارات واجتز التحقق لعرض برنامج G-code."
                : "Generate toolpaths and pass verification to preview G-code.";
            MappingText.Text = arabic ? "لا يوجد برنامج محمّل." : "No program loaded.";
            ExportButton.IsEnabled = false;
        }
    }

    public void BindProgram(ProjectDocument project, IReadOnlyList<GeneratedOperationToolpath> toolpaths,
        ToolpathSimulationResult verification, GCodeGenerationOptions options, bool arabic,
        Action<Guid?, int?>? selectSimulationMove = null)
    {
        _output = null;
        _project = project;
        _toolpaths = toolpaths;
        _verification = verification;
        _options = options;
        _arabic = arabic;
        _selectSimulationMove = selectSimulationMove;
        var angles = toolpaths.SelectMany(path => path.Moves).Where(move => move.Position.A.HasValue)
            .Select(move => move.Position.A!.Value).Distinct().ToArray();
        _indexedAngle = angles.Length == 1 ? angles[0] : null;
        _initializing = true;
        FlowDirection = arabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        AEnableCheck.IsChecked = false;
        AEnableCheck.Visibility = _indexedAngle.HasValue ? Visibility.Visible : Visibility.Collapsed;
        ProcessorSelector.SelectedIndex = 0;
        _initializing = false;
        SetLanguage(arabic);
    }

    public void Clear()
    {
        _project = null;
        _toolpaths = null;
        _verification = null;
        _options = null;
        _selectSimulationMove = null;
        _indexedAngle = null;
        _output = null;
        CodeLines.Items.Clear();
        ProcessorTitle.Text = string.Empty;
        ProcessorDescription.Text = string.Empty;
        ProcessorLimits.Text = string.Empty;
        ProcessorWarnings.Text = string.Empty;
        ValidationText.Text = _arabic
            ? "ولّد المسارات واجتز التحقق لعرض برنامج G-code."
            : "Generate toolpaths and pass verification to preview G-code.";
        ValidationText.Foreground = System.Windows.Media.Brushes.Gold;
        MappingText.Text = _arabic ? "لا يوجد برنامج محمّل." : "No program loaded.";
        ExportButton.IsEnabled = false;
        AEnableCheck.Visibility = Visibility.Collapsed;
    }

    private IPostProcessor SelectedProcessor => ProcessorSelector.SelectedItem is IPostProcessor selected
        ? selected : PostProcessorCatalog.Get("generic-safe");

    private void ProcessorSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_initializing) RefreshProcessor();
    }

    private void AEnableCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (!_initializing) RefreshProcessor();
    }

    private GCodeGenerationOptions BuildOptions() => new()
    {
        UseInches = _options!.UseInches,
        EnableA = _indexedAngle.HasValue && AEnableCheck.IsChecked == true,
        ExplicitAAngleDegrees = _indexedAngle.HasValue && AEnableCheck.IsChecked == true ? _indexedAngle : null,
        EnableArcs = _options!.EnableArcs,
        WorkCoordinateSystem = _options!.WorkCoordinateSystem,
        SafeZ = _options!.SafeZ,
        ProgramName = _options!.ProgramName
    };

    private void RefreshProcessor()
    {
        if (_project is null || _toolpaths is null || _verification is null || _options is null) { Clear(); return; }
        var processor = SelectedProcessor;
        _output = processor.Process(_project, _toolpaths, _verification, BuildOptions());
        var metadata = processor.Metadata;
        ProcessorTitle.Text = $"{metadata.DisplayName} v{metadata.Version}";
        ProcessorDescription.Text = _arabic ? $"الوصف: {metadata.Description}" : metadata.Description;
        var supported = string.Join(", ", metadata.SupportedFeatures);
        var unsupported = string.Join(", ", metadata.UnsupportedCommands);
        ProcessorLimits.Text = _arabic
            ? $"المدعوم: {supported}\nغير مدعوم: {unsupported}"
            : $"Supported: {supported}\nNot supported: {unsupported}";
        var warnings = metadata.CompatibilityWarnings.Concat(_output.Warnings).Distinct().ToArray();
        ProcessorWarnings.Text = warnings.Length == 0 ? string.Empty :
            (_arabic ? "تنبيهات التوافق: " : "Compatibility warnings: ") + string.Join(" | ", warnings);

        CodeLines.Items.Clear();
        if (_output.IsValid)
        {
            var lines = _output.Code.Replace("\r\n", "\n").Split('\n');
            for (var i = 0; i < lines.Length && i < _output.LineMap.Count; i++)
                CodeLines.Items.Add($"{i + 1:0000}  {lines[i]}");
            ValidationText.Text = _arabic
                ? "اجتاز بوابة سلامة المرحلة 11 ومدقق G-code المستقل. التصدير النصي متاح."
                : "Phase 11 safety gate and independent G-code validator passed. Text export enabled.";
            ValidationText.Foreground = System.Windows.Media.Brushes.LightGreen;
            MappingText.Text = _arabic ? "اختر سطراً للحركة للانتقال إلى موضعها في المحاكاة."
                : "Select a motion line to jump to its matching simulation segment.";
        }
        else
        {
            foreach (var error in _output.Errors) CodeLines.Items.Add(error);
            ValidationText.Text = (_arabic ? "التصدير محظور: " : "Export blocked: ") + string.Join(" | ", _output.Errors);
            ValidationText.Foreground = System.Windows.Media.Brushes.OrangeRed;
            MappingText.Text = _arabic ? "لم يتم إنشاء ملف." : "No output file was produced.";
        }
        ExportButton.IsEnabled = _output.IsValid;
    }

    public void SyncToFrame(Guid? operationId, int segmentIndex)
    {
        if (_output is null) return;
        var mapping = _output.LineMap.FirstOrDefault(x => x.OperationId == operationId && x.MoveIndex == segmentIndex);
        if (mapping is null) return;
        _syncing = true; CodeLines.SelectedIndex = mapping.LineNumber - 1;
        CodeLines.ScrollIntoView(CodeLines.SelectedItem); _syncing = false;
    }

    private void CodeLines_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing || _output is null || CodeLines.SelectedIndex < 0 ||
            CodeLines.SelectedIndex >= _output.LineMap.Count) return;
        var mapping = _output.LineMap[CodeLines.SelectedIndex];
        MappingText.Text = mapping.MoveIndex.HasValue
            ? $"{mapping.OperationName} | {mapping.MoveKind} | move {mapping.MoveIndex.Value + 1}"
            : (mapping.OperationName ?? "Program header / footer");
        if (mapping.MoveIndex.HasValue) _selectSimulationMove?.Invoke(mapping.OperationId, mapping.MoveIndex);
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        if (_output is null || !_output.IsValid || !GCodeValidator.Validate(_output.Code, BuildOptions().EnableA).IsValid)
        {
            MessageBox.Show(HostWindow, _arabic ? "التصدير مرفوض: فشل التحقق." :
                "Export rejected: post-processor output did not pass validation.",
                _arabic ? "فشل التحقق" : "Validation failed", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        var dialog = new SaveFileDialog { Filter = "NC program (*.nc)|*.nc|G-code (*.gcode)|*.gcode",
            DefaultExt = ".nc", AddExtension = true, FileName = "JANDALI.nc" };
        if (dialog.ShowDialog(HostWindow) != true) return;
        var extension = Path.GetExtension(dialog.FileName);
        if (!extension.Equals(".nc", StringComparison.OrdinalIgnoreCase) &&
            !extension.Equals(".gcode", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show(HostWindow, _arabic ? "يسمح فقط بامتداد .nc أو .gcode." :
                "Only .nc and .gcode extensions are allowed.", _arabic ? "امتداد غير مسموح" : "Unsupported extension",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        File.WriteAllText(dialog.FileName, _output.Code, new UTF8Encoding(false));
        MessageBox.Show(HostWindow, _arabic ? "تم حفظ ملف نصي محلياً فقط. لم يتم الاتصال بأي لوحة أو ماكينة." :
            "Offline text file saved. No controller or machine was contacted.",
            _arabic ? "تم الحفظ" : "Saved", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}