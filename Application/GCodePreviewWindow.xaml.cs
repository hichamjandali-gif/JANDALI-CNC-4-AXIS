using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using JandaliCnc4Axis.Core.Cam;

namespace JandaliCnc4Axis.Application.DrawingWindow;

public partial class GCodePreviewWindow : Window
{
    private readonly GCodeGenerationResult _generation;
    private readonly bool _arabic;
    private readonly Action<Guid?, int?>? _selectSimulationMove;
    private bool _syncing;

    public GCodePreviewWindow(GCodeGenerationResult generation, bool arabic = false,
        Action<Guid?, int?>? selectSimulationMove = null)
    {
        InitializeComponent();
        _generation = generation;
        _arabic = arabic;
        _selectSimulationMove = selectSimulationMove;
        FlowDirection = arabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        Title = arabic ? "جندالي — معاينة G-code" : "JANDALI — G-code Preview";
        ExportButton.Content = arabic ? "تصدير .nc / .gcode" : "Export .nc / .gcode";
        var validation = GCodeValidator.Validate(generation.Code,
            generation.LineMap.Any(x => x.MoveKind.HasValue) &&
            generation.Code.Contains(" A", StringComparison.Ordinal));
        var errorCount = validation.Issues.Count;
        ValidationText.Text = generation.IsValid && validation.IsValid
            ? (arabic ? "اجتاز التحقق المستقل — التصدير متاح." : "Independent validation passed — export enabled.")
            : (arabic ? $"فشل التحقق: {errorCount} مشكلة." : $"Validation failed: {errorCount} issue(s).");
        ValidationText.Foreground = generation.IsValid && validation.IsValid
            ? System.Windows.Media.Brushes.LightGreen : System.Windows.Media.Brushes.OrangeRed;
        ExportButton.IsEnabled = generation.IsValid && validation.IsValid;
        if (generation.IsValid)
        {
            var lines = generation.Code.Replace("\r\n", "\n").Split('\n');
            for (var i = 0; i < lines.Length; i++)
                if (i < generation.LineMap.Count)
                    CodeLines.Items.Add($"{i + 1:0000}  {lines[i]}");
            MappingText.Text = arabic
                ? "انقر سطراً للحركة للانتقال إلى موضعها في المحاكاة."
                : "Select a motion line to jump to its matching simulation segment.";
        }
        else
        {
            foreach (var error in generation.Errors) CodeLines.Items.Add(error);
            MappingText.Text = arabic ? "التصدير محظور." : "Export is blocked.";
        }
    }

    public void SyncToFrame(Guid? operationId, int segmentIndex)
    {
        var mapping = _generation.LineMap.FirstOrDefault(x =>
            x.OperationId == operationId && x.MoveIndex == segmentIndex);
        if (mapping is null) return;
        _syncing = true;
        CodeLines.SelectedIndex = mapping.LineNumber - 1;
        CodeLines.ScrollIntoView(CodeLines.SelectedItem);
        _syncing = false;
    }

    private void CodeLines_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing || CodeLines.SelectedIndex < 0 ||
            CodeLines.SelectedIndex >= _generation.LineMap.Count) return;
        var mapping = _generation.LineMap[CodeLines.SelectedIndex];
        MappingText.Text = mapping.MoveIndex.HasValue
            ? $"{mapping.OperationName} | {mapping.MoveKind} | move {mapping.MoveIndex.Value + 1}"
            : (mapping.OperationName ?? "Program header / footer");
        if (mapping.MoveIndex.HasValue)
            _selectSimulationMove?.Invoke(mapping.OperationId, mapping.MoveIndex);
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        var validation = GCodeValidator.Validate(_generation.Code,
            _generation.Code.Contains(" A", StringComparison.Ordinal));
        if (!_generation.IsValid || !validation.IsValid)
        {
            MessageBox.Show(this, _arabic ? "التصدير مرفوض: فشل التحقق." :
                "Export rejected: G-code validation failed.",
                _arabic ? "فشل التحقق" : "Validation failed",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        var dialog = new SaveFileDialog
        {
            Filter = "NC program (*.nc)|*.nc|G-code (*.gcode)|*.gcode",
            DefaultExt = ".nc",
            AddExtension = true,
            FileName = "JANDALI.nc"
        };
        if (dialog.ShowDialog(this) != true) return;
        var extension = Path.GetExtension(dialog.FileName);
        if (!extension.Equals(".nc", StringComparison.OrdinalIgnoreCase) &&
            !extension.Equals(".gcode", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show(this, _arabic ? "يسمح فقط بامتداد .nc أو .gcode." :
                "Only .nc and .gcode extensions are allowed.",
                _arabic ? "امتداد غير مسموح" : "Unsupported extension",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        File.WriteAllText(dialog.FileName, _generation.Code, new UTF8Encoding(false));
        MessageBox.Show(this, _arabic ? "تم حفظ ملف G-code النصي محلياً. لم يتم إرسال أي أمر إلى ماكينة." :
            "Offline G-code text file saved. No command was sent to any machine.",
            _arabic ? "تم الحفظ" : "Saved", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}