using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using JandaliCnc4Axis.Application.CamSetupWindow;
using JandaliCnc4Axis.Core.Cam;
using JandaliCnc4Axis.Core.Drawing;
using JandaliCnc4Axis.Core.Projects;

namespace JandaliCnc4Axis.Application.DrawingWindow;

public partial class DrawingWindow : Window
{
    private enum Tool { Select, Line, Rectangle, Circle, Arc, Pan }
    private readonly DrawingDocument _document = new();
    private readonly ViewportTransform _viewport = new();
    private ProjectDocument _project = new();
    private string? _currentProjectPath;
    private bool _isDirty;
    private bool _loadingProject;
    private string _lastUnits = "mm";
    private string CurrentUnits => UnitsCombo.SelectedIndex == 1 ? "inch" : "mm";
    private Tool _tool = Tool.Select;
    private readonly bool _arabic;
    private Point2D? _dragStart;
    private Point2D? _lastScreen;
    private Guid? _selectedId;
    private DrawingShape? _preview;
    private DrawingShape? _movingPreview;
    private bool _moving;
    private bool _panning;

    public DrawingWindow(bool arabic = false)
    {
        InitializeComponent();
        _arabic = arabic;
        ApplyLanguage();
        UpdateWindowTitle();
        RenderScene();
    }

    private void ApplyLanguage()
    {
        FlowDirection = _arabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        Title = _arabic ? "جندالي — مساحة الرسم ثنائية الأبعاد" : "JANDALI — 2D Drawing";
        NewProjectButton.Content = _arabic ? "مشروع جديد" : "New";
        OpenProjectButton.Content = _arabic ? "فتح" : "Open";
        SaveProjectButton.Content = _arabic ? "حفظ" : "Save";
        SaveAsProjectButton.Content = _arabic ? "حفظ باسم" : "Save As";
        RecoverProjectButton.Content = _arabic ? "استعادة نسخة احتياطية" : "Recover Backup";
        CamSetupButton.Content = _arabic ? "إعداد CAM" : "CAM Setup";
        GridLabel.Text = _arabic ? $"حجم الشبكة {CurrentUnits}" : $"Grid {CurrentUnits}";
        SelectButton.Content = _arabic ? "تحديد" : "Select";
        LineButton.Content = _arabic ? "خط" : "Line";
        RectangleButton.Content = _arabic ? "مستطيل" : "Rectangle";
        CircleButton.Content = _arabic ? "دائرة" : "Circle";
        ArcButton.Content = _arabic ? "قوس ٩٠°" : "Arc (90°)";
        PanButton.Content = _arabic ? "سحب" : "Pan";
        UndoButton.Content = _arabic ? "تراجع" : "Undo";
        RedoButton.Content = _arabic ? "إعادة" : "Redo";
        RotateButton.Content = _arabic ? "تدوير ١٥°" : "Rotate 15°";
        DeleteButton.Content = _arabic ? "حذف" : "Delete";
        GridCheck.Content = _arabic ? "الشبكة" : "Grid";
        SnapCheck.Content = _arabic ? "التقاط" : "Snap";
        ResetViewButton.Content = _arabic ? "إعادة ضبط العرض" : "Fit / Reset view";
        StatusText.Text = _arabic ? "جاهز | رسم ثنائي الأبعاد — لا يوجد اتصال بالآلة" : "Ready | 2D workspace — drawing only, no machine output";
    }

    private void GridOptions_Changed(object sender, RoutedEventArgs e)
    {
        MarkDirty();
        RenderScene();
    }

    private void UnitsCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsInitialized) return;
        var nextUnits = CurrentUnits;
        if (!_loadingProject && !string.Equals(nextUnits, _lastUnits, StringComparison.Ordinal))
        {
            var previousUnits = _lastUnits;
            var factor = previousUnits == "mm" ? 1.0 / 25.4 : 25.4;
            var nextSpacing = GridSpacing * factor;
            var scaledTools = _project.Tools.Select(tool => new
            {
                Diameter = tool.Diameter * factor,
                CuttingLength = ScaleOptional(tool.CuttingLength, factor),
                CornerRadius = tool.CornerRadius * factor,
                FeedRate = tool.FeedRate * factor,
                PlungeRate = tool.PlungeRate * factor,
                MaxStepDown = tool.MaxStepDown * factor,
                MaxStepOver = tool.MaxStepOver * factor
            }).ToArray();
            var scaledStock = _project.Stock is null ? null : new ProjectStock
            {
                Material = _project.Stock.Material,
                Length = ScaleOptional(_project.Stock.Length, factor),
                Width = ScaleOptional(_project.Stock.Width, factor),
                Height = ScaleOptional(_project.Stock.Height, factor)
            };
            var scaledCam = _project.Cam is null ? null : new CamSetup
            {
                WorkOriginX = ScaleOptional(_project.Cam.WorkOriginX, factor),
                WorkOriginY = ScaleOptional(_project.Cam.WorkOriginY, factor),
                WorkOriginZ = ScaleOptional(_project.Cam.WorkOriginZ, factor),
                ClearanceHeight = ScaleOptional(_project.Cam.ClearanceHeight, factor),
                SafeHeight = ScaleOptional(_project.Cam.SafeHeight, factor)
            };
            var scaledOperations = _project.Operations.Select(operation => new
            {
                Depth = ScaleOptional(operation.Depth, factor),
                StepDown = ScaleOptional(operation.StepDown, factor),
                StepOver = ScaleOptional(operation.StepOver, factor),
                PeckDepth = ScaleOptional(operation.PeckDepth, factor),
                StockToLeave = ScaleOptional(operation.StockToLeave, factor)
            }).ToArray();
            _loadingProject = true;
            try
            {
                bool ValidPositive(double? value) => value is null || (double.IsFinite(value.Value) && value.Value > 0);
                bool ValidOptionalPositive(double value) => value == 0 || (double.IsFinite(value) && value > 0);
                bool ValidNonNegative(double? value) => value is null || (double.IsFinite(value.Value) && value.Value >= 0);
                if (!double.IsFinite(nextSpacing) || nextSpacing <= 0 ||
                    scaledTools.Any(tool => !ValidPositive(tool.Diameter) || !ValidPositive(tool.CuttingLength) ||
                        !ValidNonNegative(tool.CornerRadius) || !ValidOptionalPositive(tool.FeedRate) ||
                        !ValidOptionalPositive(tool.PlungeRate) || !ValidOptionalPositive(tool.MaxStepDown) || !ValidOptionalPositive(tool.MaxStepOver)) ||
                    (scaledStock is not null && new[] { scaledStock.Length, scaledStock.Width, scaledStock.Height }.Any(value => !ValidPositive(value))) ||
                    (scaledCam is not null && new[] { scaledCam.WorkOriginX, scaledCam.WorkOriginY, scaledCam.WorkOriginZ,
                        scaledCam.ClearanceHeight, scaledCam.SafeHeight }.Any(value => value is double number && !double.IsFinite(number))) ||
                    scaledOperations.Any(operation => !ValidPositive(operation.Depth) || !ValidPositive(operation.StepDown) ||
                        !ValidPositive(operation.StepOver) || !ValidPositive(operation.PeckDepth) || !ValidNonNegative(operation.StockToLeave)))
                    throw new InvalidOperationException("Unit conversion would produce an invalid CAM/project dimension.");

                _document.ScaleAll(factor);
                _project.Stock = scaledStock;
                _project.Cam = scaledCam;
                for (var index = 0; index < _project.Tools.Count; index++)
                {
                    _project.Tools[index].Diameter = scaledTools[index].Diameter;
                    _project.Tools[index].CuttingLength = scaledTools[index].CuttingLength;
                    _project.Tools[index].CornerRadius = scaledTools[index].CornerRadius;
                    _project.Tools[index].FeedRate = scaledTools[index].FeedRate;
                    _project.Tools[index].PlungeRate = scaledTools[index].PlungeRate;
                    _project.Tools[index].MaxStepDown = scaledTools[index].MaxStepDown;
                    _project.Tools[index].MaxStepOver = scaledTools[index].MaxStepOver;
                }
                for (var index = 0; index < _project.Operations.Count; index++)
                {
                    _project.Operations[index].Depth = scaledOperations[index].Depth;
                    _project.Operations[index].StepDown = scaledOperations[index].StepDown;
                    _project.Operations[index].StepOver = scaledOperations[index].StepOver;
                    _project.Operations[index].PeckDepth = scaledOperations[index].PeckDepth;
                    _project.Operations[index].StockToLeave = scaledOperations[index].StockToLeave;
                }
                var spacingItem = GridSpacingCombo.Items.OfType<ComboBoxItem>().FirstOrDefault(item =>
                    double.TryParse(item.Content?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) &&
                    Math.Abs(value - nextSpacing) < 0.0000001);
                if (spacingItem is null)
                {
                    spacingItem = new ComboBoxItem { Content = nextSpacing.ToString("0.########", CultureInfo.InvariantCulture) };
                    GridSpacingCombo.Items.Add(spacingItem);
                }
                GridSpacingCombo.SelectedItem = spacingItem;
            }
            catch (Exception ex) when (ex is ArgumentOutOfRangeException or InvalidOperationException)
            {
                UnitsCombo.SelectedIndex = previousUnits == "inch" ? 1 : 0;
                MessageBox.Show(this, ex.Message,
                    _arabic ? "تعذر تغيير الوحدات" : "Unit conversion rejected",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            finally
            {
                _loadingProject = false;
            }
        }
        _lastUnits = nextUnits;
        if (GridLabel is not null)
            GridLabel.Text = _arabic ? $"حجم الشبكة {CurrentUnits}" : $"Grid {CurrentUnits}";
        MarkDirty();
        RenderScene();
    }

    private static double? ScaleOptional(double? value, double factor) =>
        value is null ? null : value.Value * factor;

    private double GridSpacing => GridSpacingCombo.SelectedItem is ComboBoxItem item &&
        double.TryParse(item.Content?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && value > 0
            ? value : 5;

    private Point2D ToWorld(Point screen) =>
        _viewport.ScreenToWorld(new Point2D(screen.X, screen.Y), DrawingSurface.ActualWidth, DrawingSurface.ActualHeight);

    private Point2D Snap(Point2D point) => SnapEngine.SnapToGrid(point, GridSpacing, SnapCheck.IsChecked == true);

    private void SetTool(Tool tool)
    {
        _tool = tool;
        _preview = null;
        _movingPreview = null;
        _moving = false;
        _panning = false;
        DrawingSurface.Cursor = tool == Tool.Pan ? Cursors.Hand : tool == Tool.Select ? Cursors.Arrow : Cursors.Cross;
        StatusText.Text = _arabic
            ? $"الأداة: {ToolArabic(tool)} | الشبكة {GridSpacing:0.###} {CurrentUnits} | رسم فقط"
            : $"Tool: {tool} | Grid {GridSpacing:0.###} {CurrentUnits} | drawing only";
        RenderScene();
    }

    private void SelectTool_Click(object sender, RoutedEventArgs e) => SetTool(Tool.Select);
    private void LineTool_Click(object sender, RoutedEventArgs e) => SetTool(Tool.Line);
    private void RectangleTool_Click(object sender, RoutedEventArgs e) => SetTool(Tool.Rectangle);
    private void CircleTool_Click(object sender, RoutedEventArgs e) => SetTool(Tool.Circle);
    private void ArcTool_Click(object sender, RoutedEventArgs e) => SetTool(Tool.Arc);
    private void PanTool_Click(object sender, RoutedEventArgs e) => SetTool(Tool.Pan);

    private void DrawingSurface_MouseDown(object sender, MouseButtonEventArgs e)
    {
        DrawingSurface.Focus();
        var screen = e.GetPosition(DrawingSurface);
        var world = Snap(ToWorld(screen));
        if (e.ChangedButton == MouseButton.Right || _tool == Tool.Pan)
        {
            _panning = true;
            _lastScreen = new Point2D(screen.X, screen.Y);
            DrawingSurface.CaptureMouse();
            return;
        }

        if (e.ChangedButton != MouseButton.Left) return;
        if (_tool == Tool.Select)
        {
            var hit = _document.Shapes.Reverse().FirstOrDefault(shape => shape.HitTest(world, 7 / _viewport.Scale));
            _selectedId = hit?.Id;
            _moving = hit is not null;
            _dragStart = world;
            _movingPreview = hit;
            DrawingSurface.CaptureMouse();
            RenderScene();
            return;
        }

        if (_tool is Tool.Line or Tool.Rectangle or Tool.Circle or Tool.Arc)
        {
            _dragStart = world;
            _preview = DrawingShape.Create(ToShapeType(_tool), world,
                new Point2D(world.X + 0.0001, world.Y + 0.0001));
            DrawingSurface.CaptureMouse();
        }
    }

    private void DrawingSurface_MouseMove(object sender, MouseEventArgs e)
    {
        var screen = e.GetPosition(DrawingSurface);
        var world = Snap(ToWorld(screen));
        if (_panning && _lastScreen is Point2D last)
        {
            _viewport.Pan(new Point2D(screen.X - last.X, screen.Y - last.Y));
            _lastScreen = new Point2D(screen.X, screen.Y);
            RenderScene();
        }
        else if (_moving && _dragStart is Point2D origin && _selectedId is Guid id)
        {
            var original = _document.Shapes.FirstOrDefault(shape => shape.Id == id);
            if (original is not null)
                _movingPreview = original.Move(world - origin);
            RenderScene();
        }
        else if (_preview is not null && _dragStart is Point2D start)
        {
            _preview = DrawingShape.Create(_preview.Type, start, world);
            RenderScene();
        }
        StatusText.Text = $"X: {world.X.ToString("0.###", CultureInfo.InvariantCulture)} {CurrentUnits}   Y: {world.Y.ToString("0.###", CultureInfo.InvariantCulture)} {CurrentUnits}   | {_document.Shapes.Count} objects";
    }

    private void DrawingSurface_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Right || _panning)
        {
            _panning = false;
            DrawingSurface.ReleaseMouseCapture();
            return;
        }
        if (e.ChangedButton != MouseButton.Left) return;

        if (_moving && _dragStart is Point2D origin && _selectedId is Guid id)
        {
            var end = Snap(ToWorld(e.GetPosition(DrawingSurface)));
            var delta = end - origin;
            if (delta.X != 0 || delta.Y != 0) { _document.Move(id, delta); MarkDirty(); }
            _moving = false;
            _movingPreview = null;
        }
        else if (_preview is DrawingShape preview)
        {
            var end = Snap(ToWorld(e.GetPosition(DrawingSurface)));
            var completed = DrawingShape.Create(preview.Type, preview.Start, end);
            if (completed.Start.DistanceTo(completed.End) > 0.001)
            {
                _document.Add(completed);
                MarkDirty();
            }
            _preview = null;
        }
        _dragStart = null;
        DrawingSurface.ReleaseMouseCapture();
        RenderScene();
    }

    private void DrawingSurface_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        var point = e.GetPosition(DrawingSurface);
        _viewport.ZoomAt(new Point2D(point.X, point.Y), e.Delta > 0 ? 1.15 : 1 / 1.15,
            DrawingSurface.ActualWidth, DrawingSurface.ActualHeight);
        RenderScene();
    }

    private void DrawingSurface_SizeChanged(object sender, SizeChangedEventArgs e) => RenderScene();

    private void Undo_Click(object sender, RoutedEventArgs e)
    {
        if (_document.Undo()) { _selectedId = null; MarkDirty(); }
        RenderScene();
    }

    private void Redo_Click(object sender, RoutedEventArgs e)
    {
        if (_document.Redo()) { _selectedId = null; MarkDirty(); }
        RenderScene();
    }

    private void Rotate_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedId is Guid id && _document.Rotate(id, 15)) MarkDirty();
        RenderScene();
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedId is Guid id && _document.Remove(id)) MarkDirty();
        _selectedId = null;
        RenderScene();
    }

    private void ResetView_Click(object sender, RoutedEventArgs e)
    {
        _viewport.Reset();
        RenderScene();
    }


    private void NewProject_Click(object sender, RoutedEventArgs e)
    {
        if (!ConfirmSaveChanges()) return;
        _document.ReplaceAll(Array.Empty<DrawingShape>());
        _project = new ProjectDocument();
        _currentProjectPath = null;
        _loadingProject = true;
        UnitsCombo.SelectedIndex = 0;
        GridCheck.IsChecked = true;
        SnapCheck.IsChecked = true;
        GridSpacingCombo.SelectedIndex = 1;
        _loadingProject = false;
        _selectedId = null;
        _isDirty = false;
        _viewport.Reset();
        UpdateWindowTitle();
        RenderScene();
        StatusText.Text = _arabic ? "تم إنشاء مشروع جديد." : "New project created.";
    }

    private void OpenProject_Click(object sender, RoutedEventArgs e)
    {
        if (!ConfirmSaveChanges()) return;
        var dialog = new OpenFileDialog
        {
            Filter = _arabic ? "مشروع جندالي (*.jcnc)|*.jcnc|كل الملفات (*.*)|*.*" : "JANDALI project (*.jcnc)|*.jcnc|All files (*.*)|*.*",
            DefaultExt = ProjectStore.FileExtension,
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) != true) return;

        var result = ProjectStore.LoadFromFile(dialog.FileName);
        if (!result.IsSuccess || result.Project is null)
        {
            MessageBox.Show(this, string.Join(Environment.NewLine, result.Errors),
                _arabic ? "تعذر فتح المشروع" : "Project could not be opened",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            _document.ReplaceAll(result.Project.Shapes);
        }
        catch (ArgumentException ex)
        {
            MessageBox.Show(this, ex.Message, _arabic ? "ملف مشروع غير صالح" : "Invalid project",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _project = result.Project;
        _currentProjectPath = dialog.FileName;
        _loadingProject = true;
        UnitsCombo.SelectedIndex = _project.Units == "inch" ? 1 : 0;
        GridCheck.IsChecked = _project.Grid.Visible;
        SnapCheck.IsChecked = _project.Grid.Snap;
        var spacing = _project.Grid.Spacing;
        var spacingItem = GridSpacingCombo.Items.OfType<ComboBoxItem>().FirstOrDefault(item =>
            double.TryParse(item.Content?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) &&
            Math.Abs(value - spacing) < 0.0000001);
        if (spacingItem is null)
        {
            spacingItem = new ComboBoxItem { Content = spacing.ToString("0.########", CultureInfo.InvariantCulture) };
            GridSpacingCombo.Items.Add(spacingItem);
        }
        GridSpacingCombo.SelectedItem = spacingItem;
        _loadingProject = false;
        _selectedId = null;
        _isDirty = false;
        UpdateWindowTitle();
        RenderScene();
        StatusText.Text = _arabic ? "تم فتح المشروع بنجاح." : "Project opened successfully.";
    }

    private void CamSetup_Click(object sender, RoutedEventArgs e)
    {
        ProjectDocument workingCopy;
        try
        {
            workingCopy = JsonSerializer.Deserialize<ProjectDocument>(JsonSerializer.Serialize(_project))
                ?? throw new InvalidOperationException("Could not create a safe CAM editing copy.");
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            MessageBox.Show(this, ex.Message, _arabic ? "تعذر فتح إعداد CAM" : "CAM setup unavailable",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var window = new CamSetupWindow(workingCopy, _arabic) { Owner = this };
        if (window.ShowDialog() != true) return;
        _project.Stock = workingCopy.Stock;
        _project.Cam = workingCopy.Cam;
        _project.Tools = workingCopy.Tools;
        _project.Operations = workingCopy.Operations;
        MarkDirty();
        StatusText.Text = _arabic ? "تم تحديث إعدادات CAM في المشروع. احفظ المشروع لحفظ التغييرات." :
            "CAM setup updated in the project. Save the project to persist changes.";
    }

    private void SaveProject_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_currentProjectPath))
        {
            SaveAsProject_Click(sender, e);
            return;
        }
        SaveProjectToPath(_currentProjectPath);
    }

    private void SaveAsProject_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Filter = _arabic ? "مشروع جندالي (*.jcnc)|*.jcnc" : "JANDALI project (*.jcnc)|*.jcnc",
            DefaultExt = ProjectStore.FileExtension,
            AddExtension = true,
            FileName = string.IsNullOrWhiteSpace(_currentProjectPath) ? "Untitled" : System.IO.Path.GetFileNameWithoutExtension(_currentProjectPath)
        };
        if (dialog.ShowDialog(this) == true)
            SaveProjectToPath(dialog.FileName);
    }


    private void RecoverProject_Click(object sender, RoutedEventArgs e)
    {
        if (!ConfirmSaveChanges()) return;
        var dialog = new OpenFileDialog
        {
            Filter = _arabic ? "نسخة احتياطية (*.jcnc.bak)|*.jcnc.bak|كل الملفات (*.*)|*.*" : "JANDALI backup (*.jcnc.bak)|*.jcnc.bak|All files (*.*)|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) != true) return;

        var result = ProjectStore.LoadFromFile(dialog.FileName);
        if (!result.IsSuccess || result.Project is null)
        {
            MessageBox.Show(this, string.Join(Environment.NewLine, result.Errors),
                _arabic ? "تعذر استعادة النسخة الاحتياطية" : "Backup recovery failed",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            _document.ReplaceAll(result.Project.Shapes);
        }
        catch (ArgumentException ex)
        {
            MessageBox.Show(this, ex.Message, _arabic ? "نسخة احتياطية غير صالحة" : "Invalid backup",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _project = result.Project;
        _currentProjectPath = null;
        _loadingProject = true;
        UnitsCombo.SelectedIndex = _project.Units == "inch" ? 1 : 0;
        GridCheck.IsChecked = _project.Grid.Visible;
        SnapCheck.IsChecked = _project.Grid.Snap;
        var spacing = _project.Grid.Spacing;
        var spacingItem = GridSpacingCombo.Items.OfType<ComboBoxItem>().FirstOrDefault(item =>
            double.TryParse(item.Content?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) &&
            Math.Abs(value - spacing) < 0.0000001);
        if (spacingItem is null)
        {
            spacingItem = new ComboBoxItem { Content = spacing.ToString("0.########", CultureInfo.InvariantCulture) };
            GridSpacingCombo.Items.Add(spacingItem);
        }
        GridSpacingCombo.SelectedItem = spacingItem;
        _loadingProject = false;
        _selectedId = null;
        _isDirty = true;
        UpdateWindowTitle();
        RenderScene();
        StatusText.Text = _arabic
            ? "تمت استعادة النسخة في الذاكرة. استخدم «حفظ باسم» حتى لا تستبدل الملف الأصلي."
            : "Backup recovered in memory. Use Save As to preserve the original project file.";
    }

    private bool SaveProjectToPath(string path)
    {
        _project.Units = CurrentUnits;
        _project.Grid = new ProjectGridSettings
        {
            Visible = GridCheck.IsChecked == true,
            Snap = SnapCheck.IsChecked == true,
            Spacing = GridSpacing
        };
        _project.Shapes = _document.Shapes.ToList();
        _project.ModifiedUtc = DateTimeOffset.UtcNow;
        var result = ProjectStore.SaveToFile(path, _project);
        if (!result.IsSuccess)
        {
            MessageBox.Show(this, string.Join(Environment.NewLine, result.Errors),
                _arabic ? "فشل حفظ المشروع" : "Project save failed",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }

        _currentProjectPath = path;
        _isDirty = false;
        UpdateWindowTitle();
        StatusText.Text = result.BackupPath is null
            ? (_arabic ? "تم حفظ المشروع." : "Project saved.")
            : (_arabic ? "تم حفظ المشروع وإنشاء نسخة احتياطية." : "Project saved; previous version backed up.");
        return true;
    }

    private bool ConfirmSaveChanges()
    {
        if (!_isDirty) return true;
        var answer = MessageBox.Show(this,
            _arabic ? "توجد تغييرات غير محفوظة. هل تريد حفظها قبل المتابعة؟" : "There are unsaved changes. Save them before continuing?",
            _arabic ? "تغييرات غير محفوظة" : "Unsaved changes",
            MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        if (answer == MessageBoxResult.Cancel) return false;
        if (answer == MessageBoxResult.No) return true;
        if (string.IsNullOrWhiteSpace(_currentProjectPath))
            SaveAsProject_Click(this, new RoutedEventArgs());
        else
            SaveProjectToPath(_currentProjectPath);
        return !_isDirty;
    }

    private void MarkDirty()
    {
        if (_loadingProject || !IsLoaded) return;
        _isDirty = true;
        UpdateWindowTitle();
    }

    private void UpdateWindowTitle()
    {
        var baseTitle = _arabic ? "جندالي — مساحة الرسم ثنائية الأبعاد" : "JANDALI — 2D Drawing";
        var fileName = string.IsNullOrWhiteSpace(_currentProjectPath) ? (_arabic ? "مشروع جديد" : "Untitled") : System.IO.Path.GetFileName(_currentProjectPath);
        Title = $"{baseTitle} — {fileName}{(_isDirty ? " *" : string.Empty)}";
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!ConfirmSaveChanges())
        {
            e.Cancel = true;
            return;
        }
        base.OnClosing(e);
    }

    private string ToolArabic(Tool tool) => tool switch
    {
        Tool.Select => "تحديد", Tool.Line => "خط", Tool.Rectangle => "مستطيل",
        Tool.Circle => "دائرة", Tool.Arc => "قوس", Tool.Pan => "سحب",
        _ => "تحديد"
    };

    private static DrawingShapeType ToShapeType(Tool tool) => tool switch
    {
        Tool.Line => DrawingShapeType.Line,
        Tool.Rectangle => DrawingShapeType.Rectangle,
        Tool.Circle => DrawingShapeType.Circle,
        Tool.Arc => DrawingShapeType.Arc,
        _ => throw new InvalidOperationException("The selected tool does not create geometry.")
    };

    private Point Screen(Point2D world)
    {
        var point = _viewport.WorldToScreen(world, DrawingSurface.ActualWidth, DrawingSurface.ActualHeight);
        return new Point(point.X, point.Y);
    }

    private void RenderScene()
    {
        if (!IsInitialized || DrawingSurface.ActualWidth <= 0 || DrawingSurface.ActualHeight <= 0) return;
        DrawingSurface.Children.Clear();
        DrawGrid();
        foreach (var shape in _document.Shapes)
            DrawShape(shape, shape.Id == _selectedId);
        if (_movingPreview is not null) DrawShape(_movingPreview, true);
        if (_preview is not null) DrawShape(_preview, false, preview: true);
    }

    private void DrawGrid()
    {
        if (GridCheck.IsChecked != true) return;
        var spacing = GridSpacing * _viewport.Scale;
        if (spacing < 5) return;
        var center = _viewport.WorldToScreen(new Point2D(0, 0), DrawingSurface.ActualWidth, DrawingSurface.ActualHeight);
        var originX = center.X % spacing;
        var originY = center.Y % spacing;
        for (var x = originX; x < DrawingSurface.ActualWidth; x += spacing)
            DrawingSurface.Children.Add(new Line { X1 = x, X2 = x, Y1 = 0, Y2 = DrawingSurface.ActualHeight, Stroke = new SolidColorBrush(Color.FromArgb(35, 148, 163, 184)), StrokeThickness = 1 });
        for (var y = originY; y < DrawingSurface.ActualHeight; y += spacing)
            DrawingSurface.Children.Add(new Line { X1 = 0, X2 = DrawingSurface.ActualWidth, Y1 = y, Y2 = y, Stroke = new SolidColorBrush(Color.FromArgb(35, 148, 163, 184)), StrokeThickness = 1 });
        var xAxis = new Line { X1 = 0, X2 = DrawingSurface.ActualWidth, Y1 = center.Y, Y2 = center.Y, Stroke = Brushes.DarkGray, StrokeThickness = 1.2 };
        var yAxis = new Line { X1 = center.X, X2 = center.X, Y1 = 0, Y2 = DrawingSurface.ActualHeight, Stroke = Brushes.DarkGray, StrokeThickness = 1.2 };
        DrawingSurface.Children.Add(xAxis);
        DrawingSurface.Children.Add(yAxis);
    }

    private void DrawShape(DrawingShape shape, bool selected, bool preview = false)
    {
        var stroke = selected ? Brushes.Orange : preview ? Brushes.LightGreen : Brushes.DeepSkyBlue;
        var thickness = selected ? 2.8 : 2;
        Shape visual;
        switch (shape.Type)
        {
            case DrawingShapeType.Line:
            {
                var a = Screen(shape.Start); var b = Screen(shape.End);
                visual = new Line { X1 = a.X, Y1 = a.Y, X2 = b.X, Y2 = b.Y };
                break;
            }
            case DrawingShapeType.Rectangle:
            {
                var a = Screen(shape.Start); var b = Screen(shape.End);
                var rect = new Rectangle { Width = Math.Abs(b.X - a.X), Height = Math.Abs(b.Y - a.Y), Fill = Brushes.Transparent };
                Canvas.SetLeft(rect, Math.Min(a.X, b.X)); Canvas.SetTop(rect, Math.Min(a.Y, b.Y));
                rect.RenderTransformOrigin = new Point(0.5, 0.5);
                rect.RenderTransform = new RotateTransform(-shape.RotationDegrees);
                visual = rect;
                DrawingSurface.Children.Add(rect);
                rect.Stroke = stroke; rect.StrokeThickness = thickness;
                return;
            }
            case DrawingShapeType.Circle:
            {
                var center = Screen(shape.Start); var edge = Screen(shape.End);
                var radius = Math.Sqrt(Math.Pow(center.X - edge.X, 2) + Math.Pow(center.Y - edge.Y, 2));
                var ellipse = new Ellipse { Width = radius * 2, Height = radius * 2, Fill = Brushes.Transparent };
                Canvas.SetLeft(ellipse, center.X - radius); Canvas.SetTop(ellipse, center.Y - radius);
                visual = ellipse;
                break;
            }
            case DrawingShapeType.Arc:
            {
                var center = Screen(shape.Start); var edge = Screen(shape.End);
                var radius = Math.Sqrt(Math.Pow(center.X - edge.X, 2) + Math.Pow(center.Y - edge.Y, 2));
                var angle = Math.Atan2(edge.Y - center.Y, edge.X - center.X) * 180 / Math.PI - shape.RotationDegrees;
                var endAngle = (angle + shape.SweepAngleDegrees) * Math.PI / 180;
                var start = new Point(center.X + radius * Math.Cos(angle * Math.PI / 180), center.Y + radius * Math.Sin(angle * Math.PI / 180));
                var end = new Point(center.X + radius * Math.Cos(endAngle), center.Y + radius * Math.Sin(endAngle));
                var geometry = new PathGeometry();
                var figure = new PathFigure { StartPoint = start, IsClosed = false };
                figure.Segments.Add(new ArcSegment(end, new Size(radius, radius), 0, shape.SweepAngleDegrees > 180, SweepDirection.Clockwise, true));
                geometry.Figures.Add(figure);
                visual = new System.Windows.Shapes.Path { Data = geometry, Fill = Brushes.Transparent };
                break;
            }
            default: return;
        }
        visual.Stroke = stroke;
        visual.StrokeThickness = thickness;
        DrawingSurface.Children.Add(visual);
    }
}
