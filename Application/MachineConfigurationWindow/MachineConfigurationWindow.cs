using System.Collections;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using JandaliCnc4Axis.Core.Machine;

namespace JandaliCnc4Axis.Application.MachineConfigurationWindow;

public sealed class MachineConfigurationWindow : Window
{
    private sealed class PinRow
    {
        public string PortId { get; set; } = "VPORT1";
        public int PinNumber { get; set; }
        public VirtualPinDirection Direction { get; set; }
        public VirtualSignalRole Role { get; set; }
        public MachineAxis? Axis { get; set; }
        public VirtualActiveLevel ActiveLevel { get; set; } = VirtualActiveLevel.High;
        public bool Inverted { get; set; }
        public int DebounceMilliseconds { get; set; }
        public string State { get; set; } = "SIMULATION: INACTIVE";
    }

    private readonly bool _arabic;
    private readonly bool _monitorOnly;
    private readonly MachineSimulationCoordinator? _coordinator;
    private readonly ObservableCollection<PinRow> _pins = new();
    private readonly Dictionary<MachineAxis, CheckBox> _axisEnabled = new();
    private readonly Dictionary<MachineAxis, TextBox> _travelMin = new();
    private readonly Dictionary<MachineAxis, TextBox> _travelMax = new();
    private readonly Dictionary<MachineAxis, TextBox> _seek = new();
    private readonly Dictionary<MachineAxis, TextBox> _latch = new();
    private readonly Dictionary<MachineAxis, TextBox> _pullOff = new();
    private readonly DataGrid _pinGrid = new();
    private readonly TextBox _machineName = new();
    private readonly CheckBox _spindleEnabled = new();
    private readonly TextBox _minRpm = new();
    private readonly TextBox _maxRpm = new();
    private readonly TextBox _atSpeedDelay = new();
    private readonly CheckBox _floodEnabled = new();
    private readonly CheckBox _mistEnabled = new();
    private readonly TextBlock _status = new();
    private readonly ComboBox _homingAxis = new();
    private readonly TextBlock _homingStatus = new();
    private VirtualIoRegistry _monitor = new();
    private readonly DispatcherTimer _monitorTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private MachineConfiguration _initial;

    public MachineConfiguration? UpdatedConfiguration { get; private set; }

    public MachineConfigurationWindow(MachineConfiguration configuration, bool arabic, VirtualIoRegistry? sharedIo = null, bool monitorOnly = false, MachineSimulationCoordinator? coordinator = null)
    {
        _initial = configuration ?? new MachineConfiguration();
        _arabic = arabic;
        _monitorOnly = monitorOnly;
        _coordinator = coordinator;
        if (sharedIo is not null) _monitor = sharedIo;
        Title = T("Machine Configuration & Virtual I/O Monitor", "إعداد الماكينة ومراقبة المداخل والمخارج الافتراضية");
        Width = 1040; Height = 760; MinWidth = 760; MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = arabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        Background = new SolidColorBrush(Color.FromRgb(15, 23, 42));
        Foreground = Brushes.White;
        Content = BuildContent();
        LoadConfiguration(_initial);
        _monitorTimer.Tick += (_, _) => RefreshMonitorStates();
        _monitorTimer.Start();
        Closed += (_, _) => _monitorTimer.Stop();
    }

    private string T(string en, string ar) => _arabic ? ar : en;

    private UIElement BuildContent()
    {
        var root = new DockPanel { Margin = new Thickness(14) };
        var header = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
        header.Children.Add(new TextBlock { Text = T("MACHINE CONFIGURATION / SIMULATION ONLY", "إعداد الماكينة / محاكاة فقط"), FontSize = 19, FontWeight = FontWeights.Bold, Foreground = Brushes.LightGreen });
        header.Children.Add(new TextBlock { Text = T("Virtual I/O only — no physical device connection or output.", "مداخل ومخارج افتراضية فقط — لا يوجد اتصال أو خرج عتادي فعلي."), Foreground = Brushes.Gold, Margin = new Thickness(0, 4, 0, 0) });
        DockPanel.SetDock(header, Dock.Top); root.Children.Add(header);

        var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        _status.Text = T("SIMULATION MONITOR — no hardware", "مراقبة المحاكاة — لا يوجد عتاد");
        _status.VerticalAlignment = VerticalAlignment.Center; _status.Margin = new Thickness(8);
        var save = new Button { Content = T("Validate & Save", "تحقق واحفظ"), MinWidth = 130, Padding = new Thickness(10, 7, 10, 7), Margin = new Thickness(4), IsEnabled = !_monitorOnly };
        save.Click += Save_Click;
        var cancel = new Button { Content = T("Cancel", "إلغاء"), MinWidth = 90, Padding = new Thickness(10, 7, 10, 7), Margin = new Thickness(4), IsCancel = true };
        cancel.Click += (_, _) => { if (!_monitorOnly) { try { _monitor.Configure(_initial); } catch { } } };
        footer.Children.Add(_status); footer.Children.Add(save); footer.Children.Add(cancel);
        DockPanel.SetDock(footer, Dock.Bottom); root.Children.Add(footer);

        var tabs = new TabControl();
        var axesTab = new TabItem { Header = T("Axes & Homing", "المحاور والعودة للصفر"), Content = BuildAxesTab(), IsEnabled = !_monitorOnly };
        var pinsTab = new TabItem { Header = T("Virtual Pins / Ports", "المداخل والمخارج الافتراضية"), Content = BuildPinsTab() };
        var spindleTab = new TabItem { Header = T("Spindle & Coolant", "المغزل والتبريد"), Content = BuildSpindleTab(), IsEnabled = !_monitorOnly };
        tabs.Items.Add(axesTab); tabs.Items.Add(pinsTab); tabs.Items.Add(spindleTab);
        root.Children.Add(tabs);
        return root;
    }

    private UIElement BuildAxesTab()
    {
        var panel = new StackPanel { Margin = new Thickness(10) };
        panel.Children.Add(new TextBlock { Text = T("Enable axes and configure simulated travel / homing parameters.", "فعّل المحاور واضبط حدود الحركة وإعدادات العودة للصفر الافتراضية."), Margin = new Thickness(2, 2, 2, 12), Foreground = Brushes.LightGray });
        _machineName.Width = 280; panel.Children.Add(Labelled(T("Machine name", "اسم الماكينة"), _machineName));
        var grid = new Grid { Margin = new Thickness(0, 8, 0, 0) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (int i = 0; i < 7; i++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = i == 0 ? new GridLength(65) : new GridLength(1, GridUnitType.Star) });
        string[] headers = { "Axis", "Enabled", "Travel min", "Travel max", "Seek", "Latch", "Pull-off" };
        if (_arabic) headers = new[] { "المحور", "مفعّل", "أدنى مدى", "أقصى مدى", "بحث سريع", "بحث بطيء", "ابتعاد" };
        for (int c = 0; c < headers.Length; c++) { var t = new TextBlock { Text = headers[c], FontWeight = FontWeights.Bold, Margin = new Thickness(3), Foreground = Brushes.LightSkyBlue }; Grid.SetColumn(t, c); Grid.SetRow(t, 0); grid.Children.Add(t); }
        for (int r = 0; r < 4; r++)
        {
            var axis = (MachineAxis)r;
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var name = new TextBlock { Text = axis.ToString(), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4) };
            AddCell(grid, name, 0, r + 1);
            var enabled = new CheckBox { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            _axisEnabled[axis] = enabled; AddCell(grid, enabled, 1, r + 1);
            _travelMin[axis] = AddAxisText(grid, 2, r + 1);
            _travelMax[axis] = AddAxisText(grid, 3, r + 1);
            _seek[axis] = AddAxisText(grid, 4, r + 1);
            _latch[axis] = AddAxisText(grid, 5, r + 1);
            _pullOff[axis] = AddAxisText(grid, 6, r + 1);
        }
        panel.Children.Add(grid);
        panel.Children.Add(new TextBlock { Text = T("Travel min/max are optional; leave both blank for no configured machine travel bound. A-axis values are degrees.", "حدود الحركة اختيارية؛ اترك الحدين فارغين إذا لم تحدد مدى. قيم المحور A بالدرجات."), TextWrapping = TextWrapping.Wrap, Foreground = Brushes.Gold, Margin = new Thickness(3, 12, 3, 3) });
        panel.Children.Add(new TextBlock { Text = T("SIMULATED HOMING: Fast seek → switch detect → back-off → slow latch → pull-off → simulated zero. Configure Home and Limit inputs in the Virtual Pins tab.", "العودة للصفر الافتراضية: بحث سريع ← اكتشاف المفتاح ← ابتعاد ← التقاط بطيء ← ابتعاد نهائي ← صفر افتراضي. اضبط مداخل Home وLimit في تبويب الأرجل الافتراضية."), TextWrapping = TextWrapping.Wrap, Foreground = Brushes.LightSkyBlue, Margin = new Thickness(3, 10, 3, 3) });
        var homingControls = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(3, 10, 3, 3) };
        _homingAxis.ItemsSource = Enum.GetValues<MachineAxis>();
        _homingAxis.SelectedItem = MachineAxis.X;
        _homingAxis.Width = 80; _homingAxis.Margin = new Thickness(3);
        var start = new Button { Content = T("Start homing", "بدء العودة للصفر"), Margin = new Thickness(3), Padding = new Thickness(7, 4, 7, 4), IsEnabled = !_monitorOnly && _coordinator is not null };
        var advance = new Button { Content = T("Advance step", "الخطوة التالية"), Margin = new Thickness(3), Padding = new Thickness(7, 4, 7, 4), IsEnabled = !_monitorOnly && _coordinator is not null };
        var abort = new Button { Content = T("Abort", "إلغاء"), Margin = new Thickness(3), Padding = new Thickness(7, 4, 7, 4), IsEnabled = !_monitorOnly && _coordinator is not null };
        start.Click += StartHoming_Click; advance.Click += AdvanceHoming_Click; abort.Click += AbortHoming_Click;
        homingControls.Children.Add(_homingAxis); homingControls.Children.Add(start); homingControls.Children.Add(advance); homingControls.Children.Add(abort);
        panel.Children.Add(homingControls);
        _homingStatus.Text = T("Homing state: Idle — SIMULATION", "حالة العودة للصفر: انتظار — محاكاة");
        _homingStatus.Foreground = Brushes.Gold; _homingStatus.Margin = new Thickness(4);
        panel.Children.Add(_homingStatus);
        return new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    private UIElement BuildPinsTab()
    {
        var panel = new DockPanel { Margin = new Thickness(8) };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        var add = new Button { Content = T("Add virtual pin", "إضافة رجل افتراضية"), Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(3) };
        add.Click += (_, _) => { _pins.Add(new PinRow { PinNumber = _pins.Count, Direction = VirtualPinDirection.Input, Role = VirtualSignalRole.GenericInput }); RefreshMonitor(); };
        var remove = new Button { Content = T("Remove selected", "حذف المحدد"), Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(3) };
        remove.Click += (_, _) => { if (_pinGrid.SelectedItem is PinRow row) { _pins.Remove(row); RefreshMonitor(); } };
        var toggle = new Button { Content = T("Toggle selected input (SIM)", "تبديل المدخل المحدد (محاكاة)"), Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(3) };
        toggle.Click += ToggleInput_Click;
        add.IsEnabled = !_monitorOnly; remove.IsEnabled = !_monitorOnly;
        actions.Children.Add(add); actions.Children.Add(remove); actions.Children.Add(toggle);
        DockPanel.SetDock(actions, Dock.Top); panel.Children.Add(actions);
        _pinGrid.AutoGenerateColumns = false; _pinGrid.ItemsSource = _pins; _pinGrid.CanUserAddRows = false; _pinGrid.IsReadOnly = _monitorOnly;
        _pinGrid.CellEditEnding += (_, _) => Dispatcher.BeginInvoke(new Action(RefreshMonitor));
        _pinGrid.Columns.Add(TextColumn(T("Port ID", "معرّف المنفذ"), "PortId"));
        _pinGrid.Columns.Add(new DataGridTextColumn { Header = T("Pin #", "رقم الرجل"), Binding = new Binding(nameof(PinRow.PinNumber)), Width = 65 });
        _pinGrid.Columns.Add(EnumColumn(T("Direction", "الاتجاه"), nameof(PinRow.Direction), Enum.GetValues<VirtualPinDirection>()));
        _pinGrid.Columns.Add(EnumColumn(T("Signal", "الإشارة"), nameof(PinRow.Role), Enum.GetValues<VirtualSignalRole>()));
        _pinGrid.Columns.Add(EnumColumn(T("Axis", "المحور"), nameof(PinRow.Axis), new object?[] { null, MachineAxis.X, MachineAxis.Y, MachineAxis.Z, MachineAxis.A }));
        _pinGrid.Columns.Add(EnumColumn(T("Active level", "مستوى التفعيل"), nameof(PinRow.ActiveLevel), Enum.GetValues<VirtualActiveLevel>()));
        _pinGrid.Columns.Add(new DataGridCheckBoxColumn { Header = T("Invert", "عكس"), Binding = new Binding(nameof(PinRow.Inverted)) });
        _pinGrid.Columns.Add(new DataGridTextColumn { Header = T("Debounce ms", "إزالة الاهتزاز ms"), Binding = new Binding(nameof(PinRow.DebounceMilliseconds)), Width = 90 });
        _pinGrid.Columns.Add(new DataGridTextColumn { Header = T("Live state / SIM", "الحالة / محاكاة"), Binding = new Binding(nameof(PinRow.State)), IsReadOnly = true, Width = 150 });
        panel.Children.Add(_pinGrid);
        return panel;
    }

    private UIElement BuildSpindleTab()
    {
        var panel = new StackPanel { Margin = new Thickness(12) };
        panel.Children.Add(new TextBlock { Text = T("Spindle simulation", "محاكاة المغزل"), FontSize = 16, FontWeight = FontWeights.Bold, Foreground = Brushes.LightSkyBlue });
        _spindleEnabled.Content = T("Enable simulated spindle", "تفعيل المغزل الافتراضي");
        panel.Children.Add(_spindleEnabled);
        panel.Children.Add(Labelled(T("Minimum RPM", "أدنى سرعة RPM"), _minRpm));
        panel.Children.Add(Labelled(T("Maximum RPM", "أقصى سرعة RPM"), _maxRpm));
        panel.Children.Add(Labelled(T("At-speed delay (ms)", "تأخير بلوغ السرعة (ms)"), _atSpeedDelay));
        panel.Children.Add(new TextBlock { Text = T("Coolant simulation", "محاكاة التبريد"), FontSize = 16, FontWeight = FontWeights.Bold, Foreground = Brushes.LightSkyBlue, Margin = new Thickness(0, 18, 0, 5) });
        _floodEnabled.Content = T("M8 — Flood", "M8 — تبريد Flood"); _mistEnabled.Content = T("M7 — Mist", "M7 — تبريد Mist");
        panel.Children.Add(_floodEnabled); panel.Children.Add(_mistEnabled);
        return panel;
    }

    private void LoadConfiguration(MachineConfiguration config)
    {
        _machineName.Text = config.DisplayName;
        foreach (var axis in config.Axes)
        {
            _axisEnabled[axis.Axis].IsChecked = axis.Enabled;
            _travelMin[axis.Axis].Text = axis.TravelMinimum?.ToString(CultureInfo.InvariantCulture) ?? "";
            _travelMax[axis.Axis].Text = axis.TravelMaximum?.ToString(CultureInfo.InvariantCulture) ?? "";
            _seek[axis.Axis].Text = axis.HomingSeekVelocity.ToString(CultureInfo.InvariantCulture);
            _latch[axis.Axis].Text = axis.HomingLatchVelocity.ToString(CultureInfo.InvariantCulture);
            _pullOff[axis.Axis].Text = axis.HomingPullOff.ToString(CultureInfo.InvariantCulture);
        }
        foreach (var pin in config.Pins)
            _pins.Add(new PinRow { PortId = pin.PortId, PinNumber = pin.PinNumber, Direction = pin.Direction, Role = pin.Role, Axis = pin.Axis, ActiveLevel = pin.ActiveLevel, Inverted = pin.Inverted, DebounceMilliseconds = pin.DebounceMilliseconds });
        _spindleEnabled.IsChecked = config.Spindle.Enabled;
        _minRpm.Text = config.Spindle.MinimumRpm.ToString(CultureInfo.InvariantCulture);
        _maxRpm.Text = config.Spindle.MaximumRpm.ToString(CultureInfo.InvariantCulture);
        _atSpeedDelay.Text = config.Spindle.AtSpeedDelayMilliseconds.ToString(CultureInfo.InvariantCulture);
        _floodEnabled.IsChecked = config.Coolant.FloodEnabled; _mistEnabled.IsChecked = config.Coolant.MistEnabled;
        RefreshMonitor();
    }

    private void StartHoming_Click(object sender, RoutedEventArgs e)
    {
        if (_coordinator is null || _homingAxis.SelectedItem is not MachineAxis axis) return;
        var started = _coordinator.StartHoming(axis);
        UpdateHomingStatus(started ? _coordinator.Snapshot.Homing :
            _coordinator.Snapshot.Homing);
    }

    private void AdvanceHoming_Click(object sender, RoutedEventArgs e)
    {
        if (_coordinator is null) return;
        UpdateHomingStatus(_coordinator.AdvanceHoming());
    }

    private void AbortHoming_Click(object sender, RoutedEventArgs e)
    {
        if (_coordinator is null) return;
        UpdateHomingStatus(_coordinator.AbortHoming());
    }

    private void UpdateHomingStatus(SimulatedHomingSnapshot snapshot)
    {
        _homingStatus.Text = T("Homing state: ", "حالة العودة للصفر: ") +
            snapshot.State + " — SIMULATION" +
            (string.IsNullOrWhiteSpace(snapshot.Message) ? "" : " | " + snapshot.Message);
        if (_coordinator?.Snapshot.MotionInhibited == true)
            _status.Text = T("Homing fault latched — release inputs and press RESET.", "عطل العودة للصفر مثبت — حرر المدخلات واضغط RESET.");
    }

    private void ToggleInput_Click(object sender, RoutedEventArgs e)
    {
        if (_pinGrid.SelectedItem is not PinRow row || row.Direction != VirtualPinDirection.Input)
        { _status.Text = T("Select a virtual input row.", "اختر صف مدخل افتراضي أولاً."); return; }
        try
        {
            var active = string.Equals(row.State, "SIMULATION: ACTIVE", StringComparison.Ordinal);
            _monitor.SetSimulatedInput(row.PortId, row.PinNumber, !active);
            row.State = !active ? T("SIMULATION: ACTIVE", "محاكاة: مفعّل") : T("SIMULATION: INACTIVE", "محاكاة: غير مفعّل");
            _pinGrid.Items.Refresh();
            _status.Text = T("Virtual input changed — SIMULATION ONLY.", "تم تغيير المدخل الافتراضي — محاكاة فقط.");
        }
        catch (Exception ex) { _status.Text = ex.Message; }
    }

    private void RefreshMonitor()
    {
        try
        {
            var config = BuildConfiguration();
            if (!_monitorOnly) _monitor.Configure(config);
            RefreshMonitorStates();
        }
        catch { }
    }

    private void RefreshMonitorStates()
    {
        var machineState = _coordinator?.RefreshSafety();
        if (machineState?.MotionInhibited == true)
            _status.Text = T("SIMULATION FAULT LATCHED — release input, then press RESET.", "عطل محاكاة مثبت — حرر المدخل ثم اضغط RESET.");
        else if (_coordinator is not null && !_coordinator.MotionPermitted)
            _status.Text = T("HOMING IN PROGRESS — program motion is inhibited.", "العودة للصفر جارية — حركة البرنامج محظورة.");
        else
            _status.Text = T("SIMULATION MONITOR — no physical hardware.", "مراقبة المحاكاة — لا يوجد عتاد فعلي.");
        foreach (var row in _pins)
        {
            try
            {
                var active = row.Direction == VirtualPinDirection.Input
                    ? _monitor.ReadInput(row.PortId, row.PinNumber)
                    : _monitor.ReadOutput(row.PortId, row.PinNumber);
                row.State = row.Direction == VirtualPinDirection.Input
                    ? (active ? T("SIMULATION: ACTIVE", "محاكاة: مفعّل") : T("SIMULATION: INACTIVE", "محاكاة: غير مفعّل"))
                    : (active ? T("SIMULATION: ON", "محاكاة: يعمل") : T("SIMULATION: OFF", "محاكاة: متوقف"));
            }
            catch { row.State = T("SIMULATION: UNCONFIGURED", "محاكاة: غير مهيأ"); }
        }
        _pinGrid.Items.Refresh();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_monitorOnly) return;
            var config = BuildConfiguration();
            var validation = MachineConfigurationValidator.Validate(config);
            if (!validation.IsValid) { _status.Text = string.Join(" | ", validation.Errors); return; }
            UpdatedConfiguration = config;
            DialogResult = true;
        }
        catch (Exception ex) { _status.Text = ex.Message; }
    }

    private MachineConfiguration BuildConfiguration()
    {
        var axes = Enum.GetValues<MachineAxis>().Select(axis => new AxisMachineConfiguration
        {
            Axis = axis, Enabled = _axisEnabled[axis].IsChecked == true,
            TravelMinimum = ParseOptional(_travelMin[axis].Text), TravelMaximum = ParseOptional(_travelMax[axis].Text),
            HomingSeekVelocity = ParseRequired(_seek[axis].Text), HomingLatchVelocity = ParseRequired(_latch[axis].Text),
            HomingPullOff = ParseRequired(_pullOff[axis].Text), HomeTowardMinimum = true
        }).ToArray();
        var axisMode = _axisEnabled[MachineAxis.A].IsChecked == true ? MachineAxisMode.FourAxis : MachineAxisMode.ThreeAxis;
        var pins = _pins.Select(p => new VirtualPinAssignment { PortId = p.PortId, PinNumber = p.PinNumber, Direction = p.Direction, Role = p.Role, Axis = p.Axis, ActiveLevel = p.ActiveLevel, Inverted = p.Inverted, DebounceMilliseconds = p.DebounceMilliseconds }).ToArray();
        return new MachineConfiguration
        {
            SchemaVersion = 1, MachineId = _initial.MachineId, DisplayName = _machineName.Text.Trim(),
            Units = _initial.Units, AxisMode = axisMode, Axes = axes, Pins = pins,
            Spindle = new SpindleSimulationConfiguration { Enabled = _spindleEnabled.IsChecked == true, MinimumRpm = ParseRequired(_minRpm.Text), MaximumRpm = ParseRequired(_maxRpm.Text), AtSpeedDelayMilliseconds = int.Parse(_atSpeedDelay.Text, CultureInfo.InvariantCulture) },
            Coolant = new CoolantSimulationConfiguration { FloodEnabled = _floodEnabled.IsChecked == true, MistEnabled = _mistEnabled.IsChecked == true }
        };
    }

    private static double ParseRequired(string value) => double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
    private static double? ParseOptional(string value) => string.IsNullOrWhiteSpace(value) ? null : double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
    private static TextBox AddAxisText(Grid grid, int column, int row)
    {
        var box = new TextBox { Margin = new Thickness(2), MinWidth = 75 };
        AddCell(grid, box, column, row); return box;
    }
    private static void AddCell(Grid grid, UIElement element, int column, int row) { Grid.SetColumn(element, column); Grid.SetRow(element, row); grid.Children.Add(element); }
    private static StackPanel Labelled(string label, Control control)
    {
        control.Width = 220; control.Margin = new Thickness(3);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(3) };
        row.Children.Add(new TextBlock { Text = label, Width = 190, VerticalAlignment = VerticalAlignment.Center }); row.Children.Add(control); return row;
    }
    private static DataGridTextColumn TextColumn(string header, string property) => new() { Header = header, Binding = new Binding(property), Width = 90 };
    private static DataGridComboBoxColumn EnumColumn(string header, string property, IEnumerable values) =>
        new() { Header = header, SelectedItemBinding = new Binding(property), ItemsSource = values.Cast<object?>().ToArray(), Width = 115 };
}
