using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using JandaliCnc4Axis.Core.Cam;
using JandaliCnc4Axis.Core.Projects;

namespace JandaliCnc4Axis.Application.CamSetupWindow;

public partial class CamSetupControl : UserControl
{
    private ProjectDocument _project = new();
    private bool _arabic;
    private bool _initializing;

    public event Action? SaveRequested;
    public event Action? CancelRequested;

    public CamSetupControl() : this(new ProjectDocument(), false) { }

    public CamSetupControl(ProjectDocument project, bool arabic = false)
    {
        InitializeComponent();
        BindProject(project, arabic);
    }

    public void BindProject(ProjectDocument project, bool arabic)
    {
        ArgumentNullException.ThrowIfNull(project);
        _project = project;
        _arabic = arabic;
        ApplyLanguage();
        LoadProject();
    }

    public void SetLanguage(bool arabic)
    {
        _arabic = arabic;
        ApplyLanguage();
    }

    private void ApplyLanguage()
    {
        FlowDirection = _arabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        SafetyNotice.Text = _arabic
            ? "تنبيه سلامة: أدخل أبعاد الخامة ونقطة الصفر يدوياً. اعتبر Z0 سطح الخامة العلوي، والعمق موجباً إلى داخل الخامة، وارتفاعات الخلوص والأمان موجبة فوق Z0. لا يخمّن البرنامج أي قيمة حرجة ولا يولّد مسارات أو أوامر للآلة."
            : "SAFETY: Enter stock dimensions, work origin and safe heights manually. Z0 is the stock top face, cutting depth is positive into the stock, and clearance/safe heights are positive above Z0. No critical value is inferred and this window does not generate toolpaths or machine commands.";
        StockGroup.Header = _arabic ? "الخامة / مادة التشغيل" : "Stock / Material";
        MaterialLabel.Text = _arabic ? "المادة" : "Material";
        StockLengthLabel.Text = _arabic ? "الطول" : "Length";
        StockWidthLabel.Text = _arabic ? "العرض" : "Width";
        StockHeightLabel.Text = _arabic ? "الارتفاع" : "Height";
        OriginGroup.Header = _arabic ? "نقطة الصفر وارتفاعات الأمان" : "Work Origin & Safe Heights";
        OriginXLabel.Text = _arabic ? "صفر X" : "Origin X";
        OriginYLabel.Text = _arabic ? "صفر Y" : "Origin Y";
        OriginZLabel.Text = _arabic ? "صفر Z" : "Origin Z";
        ClearanceLabel.Text = _arabic ? "ارتفاع الخلوص Z" : "Clearance Z";
        SafeHeightLabel.Text = _arabic ? "ارتفاع الأمان Z" : "Safe Z";
        UnitsText.Text = _arabic ? $"الأبعاد والسرعات الخطية بوحدة المشروع: {_project.Units}" : $"Dimensions and linear feed rates use project units: {_project.Units}";
        ToolsGroup.Header = _arabic ? "مكتبة الأدوات" : "Tool Library";
        ToolNameLabel.Text = _arabic ? "اسم الأداة" : "Tool name";
        ToolTypeLabel.Text = _arabic ? "هندسة الأداة" : "Geometry";
        ToolDiameterLabel.Text = _arabic ? "القطر" : "Diameter";
        ToolFlutesLabel.Text = _arabic ? "عدد الأسنان" : "Flutes";
        CuttingLengthLabel.Text = _arabic ? "طول القطع" : "Cutting length";
        CornerRadiusLabel.Text = _arabic ? "نصف قطر الزاوية" : "Corner radius";
        TipAngleLabel.Text = _arabic ? "زاوية الرأس °" : "Tip angle °";
        FeedRateLabel.Text = _arabic ? "سرعة التغذية" : "Feed rate";
        PlungeRateLabel.Text = _arabic ? "سرعة الغطس" : "Plunge rate";
        SpindleLabel.Text = _arabic ? "سرعة المغزل RPM" : "Spindle RPM";
        MaxStepDownLabel.Text = _arabic ? "أقصى نزول" : "Max step-down";
        MaxStepOverLabel.Text = _arabic ? "أقصى تداخل" : "Max step-over";
        AddToolButton.Content = _arabic ? "إضافة أداة" : "Add Tool";
        RemoveToolButton.Content = _arabic ? "حذف الأداة المحددة" : "Remove selected tool";
        OperationsGroup.Header = _arabic ? "عمليات CAM ثنائية الأبعاد" : "2D CAM Operations";
        OperationNameLabel.Text = _arabic ? "اسم العملية" : "Operation name";
        OperationTypeLabel.Text = _arabic ? "النوع" : "Type";
        OperationToolLabel.Text = _arabic ? "الأداة" : "Tool";
        DepthLabel.Text = _arabic ? "العمق" : "Depth";
        StepDownLabel.Text = _arabic ? "النزول لكل خطوة" : "Step-down";
        StepOverLabel.Text = _arabic ? "التداخل الجانبي" : "Step-over";
        PeckLabel.Text = _arabic ? "عمق الغطس (للحفر)" : "Peck depth (drilling)";
        StockLeaveLabel.Text = _arabic ? "مادة متروكة" : "Stock to leave";
        AddOperationButton.Content = _arabic ? "إضافة عملية" : "Add Operation";
        MoveUpButton.Content = _arabic ? "للأعلى" : "Move up";
        MoveDownButton.Content = _arabic ? "للأسفل" : "Move down";
        RemoveOperationButton.Content = _arabic ? "حذف العملية" : "Remove operation";
        OperationEnabledCheck.Content = _arabic ? "مفعّلة" : "Enabled";
        SaveButton.Content = _arabic ? "حفظ إعدادات CAM" : "Save CAM Setup";
        if (ToolTypeCombo.Items.Count == 0)
        {
            AddType(ToolTypeCombo, "EndMill", _arabic ? "قاطع مسطح" : "Flat End Mill");
            AddType(ToolTypeCombo, "BallNose", _arabic ? "قاطع كروي" : "Ball Nose");
            AddType(ToolTypeCombo, "Drill", _arabic ? "مثقاب" : "Drill");
            AddType(ToolTypeCombo, "FaceMill", _arabic ? "قاطع تسوية" : "Face Mill");
            ToolTypeCombo.SelectedIndex = 0;
        }
        if (OperationTypeCombo.Items.Count == 0)
        {
            AddType(OperationTypeCombo, "Profile", _arabic ? "محيط / كونتور" : "Profile / Contour");
            AddType(OperationTypeCombo, "Pocket", _arabic ? "جيب" : "Pocket");
            AddType(OperationTypeCombo, "Drilling", _arabic ? "حفر" : "Drilling");
            AddType(OperationTypeCombo, "Facing", _arabic ? "تسوية سطح" : "Facing");
            OperationTypeCombo.SelectedIndex = 0;
        }
    }

    private static void AddType(ComboBox combo, string value, string label) =>
        combo.Items.Add(new ComboBoxItem { Tag = value, Content = label });

    private static string? SelectedType(ComboBox combo) => (combo.SelectedItem as ComboBoxItem)?.Tag?.ToString();

    private void LoadProject()
    {
        _initializing = true;
        MaterialBox.Text = _project.Stock?.Material ?? string.Empty;
        StockLengthBox.Text = Format(_project.Stock?.Length);
        StockWidthBox.Text = Format(_project.Stock?.Width);
        StockHeightBox.Text = Format(_project.Stock?.Height);
        OriginXBox.Text = Format(_project.Cam?.WorkOriginX);
        OriginYBox.Text = Format(_project.Cam?.WorkOriginY);
        OriginZBox.Text = Format(_project.Cam?.WorkOriginZ);
        ClearanceBox.Text = Format(_project.Cam?.ClearanceHeight);
        SafeHeightBox.Text = Format(_project.Cam?.SafeHeight);
        ToolList.ItemsSource = null;
        ToolList.ItemsSource = _project.Tools;
        OperationToolCombo.ItemsSource = null;
        OperationToolCombo.ItemsSource = _project.Tools;
        RefreshOperations();
        _initializing = false;
    }

    private static string Format(double? value) =>
        value?.ToString("0.########", CultureInfo.InvariantCulture) ?? string.Empty;

    private static bool TryNumber(string text, string label, out double value, out string error)
    {
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value))
        {
            error = string.Empty;
            return true;
        }
        error = $"{label}: enter a finite number using a dot as decimal separator.";
        return false;
    }

    private bool TryOptional(TextBox box, string label, out double? value, out string error)
    {
        if (string.IsNullOrWhiteSpace(box.Text))
        {
            value = null;
            error = string.Empty;
            return true;
        }
        if (TryNumber(box.Text, label, out var parsed, out error))
        {
            value = parsed;
            return true;
        }
        value = null;
        return false;
    }

    private void AddTool_Click(object sender, RoutedEventArgs e)
    {
        var error = string.Empty;
        var name = ToolNameBox.Text.Trim();
        var type = SelectedType(ToolTypeCombo) ?? "EndMill";
        if (name.Length == 0 || !TryNumber(ToolDiameterBox.Text, "Diameter", out var diameter, out error) ||
            !int.TryParse(ToolFlutesBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var flutes) ||
            !TryNumber(FeedRateBox.Text, "Feed rate", out var feed, out error) ||
            !TryNumber(PlungeRateBox.Text, "Plunge rate", out var plunge, out error) ||
            !int.TryParse(SpindleBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var rpm) ||
            !TryNumber(MaxStepDownBox.Text, "Maximum step-down", out var maxDown, out error))
        {
            ShowError(error.Length == 0 ? "Complete the tool name, diameter, flute count, feed/plunge rates, spindle RPM and maximum step-down." : error);
            return;
        }
        if (!TryOptional(CuttingLengthBox, "Cutting length", out var cuttingLength, out error) ||
            !TryNumber(CornerRadiusBox.Text, "Corner radius", out var cornerRadius, out error) ||
            !TryNumber(TipAngleBox.Text, "Tip angle", out var tipAngle, out error))
        {
            ShowError(error);
            return;
        }
        var maxOver = 0d;
        if (type != "Drill" || !string.IsNullOrWhiteSpace(MaxStepOverBox.Text))
        {
            if (!TryNumber(MaxStepOverBox.Text, "Maximum step-over", out maxOver, out error))
            {
                ShowError(error);
                return;
            }
        }
        var tool = new ProjectTool
        {
            Name = name,
            Type = type,
            Diameter = diameter,
            Flutes = flutes,
            CuttingLength = cuttingLength,
            CornerRadius = cornerRadius,
            TipAngleDegrees = tipAngle,
            FeedRate = feed,
            PlungeRate = plunge,
            SpindleSpeedRpm = rpm,
            MaxStepDown = maxDown,
            MaxStepOver = maxOver
        };
        _project.Tools.Add(tool);
        ToolList.ItemsSource = null;
        ToolList.ItemsSource = _project.Tools;
        OperationToolCombo.ItemsSource = null;
        OperationToolCombo.ItemsSource = _project.Tools;
        OperationToolCombo.SelectedItem = tool;
        ToolNameBox.Clear();
        ShowError(string.Empty);
    }

    private void RemoveTool_Click(object sender, RoutedEventArgs e)
    {
        if (ToolList.SelectedItem is not ProjectTool tool) return;
        if (_project.Operations.Any(operation => operation.ToolId == tool.Id))
        {
            ShowError(_arabic ? "لا يمكن حذف أداة مرتبطة بعملية. احذف العملية أو اختر أداة أخرى أولاً." :
                "Cannot remove a tool referenced by an operation. Remove or reassign the operation first.");
            return;
        }
        _project.Tools.Remove(tool);
        ToolList.ItemsSource = null;
        ToolList.ItemsSource = _project.Tools;
        OperationToolCombo.ItemsSource = null;
        OperationToolCombo.ItemsSource = _project.Tools;
    }

    private void AddOperation_Click(object sender, RoutedEventArgs e)
    {
        var error = string.Empty;
        if (string.IsNullOrWhiteSpace(OperationNameBox.Text) ||
            OperationToolCombo.SelectedItem is not ProjectTool tool ||
            !TryNumber(DepthBox.Text, "Depth", out var depth, out error) ||
            !TryNumber(StepDownBox.Text, "Step-down", out var stepDown, out error))
        {
            ShowError(error.Length == 0 ? "Enter an operation name, select a tool, and enter depth and step-down." : error);
            return;
        }
        if (!TryOptional(StepOverBox, "Step-over", out var stepOver, out error) ||
            !TryOptional(PeckBox, "Peck depth", out var peck, out error) ||
            !TryOptional(StockLeaveBox, "Stock to leave", out var stockLeave, out error))
        {
            ShowError(error);
            return;
        }
        var operation = new ProjectOperation
        {
            Name = OperationNameBox.Text.Trim(),
            Type = SelectedType(OperationTypeCombo) ?? "Profile",
            ToolId = tool.Id,
            Order = _project.Operations.Count == 0 ? 1 : _project.Operations.Max(item => item.Order) + 1,
            Depth = depth,
            StepDown = stepDown,
            StepOver = stepOver,
            PeckDepth = peck,
            StockToLeave = stockLeave
        };
        _project.Operations.Add(operation);
        OperationNameBox.Clear();
        RefreshOperations();
        OperationList.SelectedIndex = OperationList.Items.Count - 1;
        ShowError(string.Empty);
    }

    private void RefreshOperations()
    {
        OperationList.Items.Clear();
        foreach (var operation in _project.Operations.OrderBy(item => item.Order))
        {
            var tool = _project.Tools.FirstOrDefault(item => item.Id == operation.ToolId);
            var label = $"{operation.Order}. {operation.Name} — {operation.Type} — {tool?.Name ?? "NO TOOL"} — depth {Format(operation.Depth)} — step-down {Format(operation.StepDown)}";
            OperationList.Items.Add(new ListBoxItem { Content = label, Tag = operation });
        }
    }

    private ProjectOperation? SelectedOperation => (OperationList.SelectedItem as ListBoxItem)?.Tag as ProjectOperation;

    private void OperationEnabled_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing || SelectedOperation is not ProjectOperation operation) return;
        operation.Enabled = OperationEnabledCheck.IsChecked == true;
    }

    private void OperationList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SelectedOperation is ProjectOperation operation)
            OperationEnabledCheck.IsChecked = operation.Enabled;
    }

    private void MoveOperationUp_Click(object sender, RoutedEventArgs e) => MoveOperation(-1);
    private void MoveOperationDown_Click(object sender, RoutedEventArgs e) => MoveOperation(1);

    private void MoveOperation(int delta)
    {
        var selected = SelectedOperation;
        if (selected is null) return;
        var ordered = _project.Operations.OrderBy(item => item.Order).ToList();
        var index = ordered.IndexOf(selected);
        var target = index + delta;
        if (index < 0 || target < 0 || target >= ordered.Count) return;
        (ordered[index], ordered[target]) = (ordered[target], ordered[index]);
        for (var i = 0; i < ordered.Count; i++) ordered[i].Order = i + 1;
        _project.Operations = ordered;
        RefreshOperations();
        OperationList.SelectedIndex = target;
    }

    private void RemoveOperation_Click(object sender, RoutedEventArgs e)
    {
        var selected = SelectedOperation;
        if (selected is null) return;
        _project.Operations.Remove(selected);
        var ordered = _project.Operations.OrderBy(item => item.Order).ToList();
        for (var i = 0; i < ordered.Count; i++) ordered[i].Order = i + 1;
        _project.Operations = ordered;
        RefreshOperations();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!TryOptional(StockLengthBox, "Stock length", out var length, out var error) ||
            !TryOptional(StockWidthBox, "Stock width", out var width, out error) ||
            !TryOptional(StockHeightBox, "Stock height", out var height, out error) ||
            !TryOptional(OriginXBox, "Work origin X", out var originX, out error) ||
            !TryOptional(OriginYBox, "Work origin Y", out var originY, out error) ||
            !TryOptional(OriginZBox, "Work origin Z", out var originZ, out error) ||
            !TryOptional(ClearanceBox, "Clearance height", out var clearance, out error) ||
            !TryOptional(SafeHeightBox, "Safe height", out var safe, out error))
        {
            ShowError(error);
            return;
        }
        _project.Stock = new ProjectStock
        {
            Material = MaterialBox.Text.Trim(),
            Length = length,
            Width = width,
            Height = height
        };
        _project.Cam = new CamSetup
        {
            WorkOriginX = originX,
            WorkOriginY = originY,
            WorkOriginZ = originZ,
            ClearanceHeight = clearance,
            SafeHeight = safe
        };
        var errors = ProjectStore.Validate(_project);
        if (errors.Count > 0)
        {
            ShowError(string.Join(Environment.NewLine, errors));
            return;
        }
        ShowError(string.Empty);
        SaveRequested?.Invoke();
    }

    private void ShowError(string message)
    {
        ValidationText.Text = string.IsNullOrWhiteSpace(message)
            ? string.Empty
            : (_arabic ? "تحقق من البيانات:" + Environment.NewLine : "Validation:" + Environment.NewLine) + message;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => CancelRequested?.Invoke();
}
