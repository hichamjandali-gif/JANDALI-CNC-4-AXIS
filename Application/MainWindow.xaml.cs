using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using JandaliCnc4Axis.Core.Cam;
using JandaliCnc4Axis.Core.Models;
using JandaliCnc4Axis.Core.Profiles;
using JandaliCnc4Axis.Core.Projects;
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
    private bool _viewportDragging;
    private Point _viewportLastPoint;
    private double _viewportYaw = 42;
    private double _viewportPitch = 28;
    private double _viewportDistance = 260;
    private ModelVisual3D? _stockVisual;
    private ModelVisual3D? _toolpathVisual;
    private ModelVisual3D? _toolEnvelopeVisual;
    private ModelVisual3D? _toolPositionVisual;
    private double _externalPreviewScale = 1;
    private double _externalPreviewCenterX;
    private double _externalPreviewCenterY;
    private double _externalPreviewCenterZ;
    private StockRemovalPreviewResult? _lastStockRemoval;
    private ToolpathSweptVolumeResult? _lastSweptVolume;
    private ToolpathSimulationOptions? _lastSimulationOptions;
    private ProjectDocument? _activeProject;
    private ProjectDocument? _camWorkingCopy;
    private IReadOnlyList<GeneratedOperationToolpath>? _lastToolpaths;
    private ToolpathSimulationResult? _lastVerification;
    private ToolpathSimulationResult? _activeSimulation;
    private ExternalGCodeProgram? _externalProgram;
    private MotionPlan? _externalMotionPlan;
    private IReadOnlyDictionary<int, MotionPathControlMode> _externalPathControlBySourceLine = new Dictionary<int, MotionPathControlMode>();
    private readonly List<int> _externalFrameMoveIndexes = new();
    private readonly List<MotionPlanSample> _externalFrameSamples = new();
    private readonly HashSet<int> _externalMoveEndFrames = new();
    private ToolpathSimulationResult? _externalBaseSimulation;
    private readonly List<int> _externalBaseFrameMoveIndexes = new();
    private readonly List<MotionPlanSample> _externalBaseFrameSamples = new();
    private readonly HashSet<int> _externalBaseMoveEndFrames = new();
    private bool _feedHoldDecelerating;
    private int _feedHoldStopFrame = -1;
    private readonly ProgramExecutionEngine _programExecution = new();
    private global::JandaliCnc4Axis.Core.Machine.MachineSimulationCoordinator? _machineSimulation;
    private global::JandaliCnc4Axis.Core.Machine.ManualMotionEngine? _manualMotionEngine;
    private global::JandaliCnc4Axis.Core.Machine.MdiSession? _mdiSession;
    private readonly DispatcherTimer _manualMotionTimer = new() { Interval = TimeSpan.FromMilliseconds(10) };
    private bool _continuousJogHeld;
    private readonly HashSet<int> _processedMachineMCodeLines = new();
    private bool _syncingExternalLine;
    private bool _simulatedSpindleOn;
    private int _simulationFrameIndex;
    private bool _changingSimulationSlider;
    private readonly DispatcherTimer _simulationTimer = new() { Interval = TimeSpan.FromMilliseconds(120) };

    private string UserSettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "JandaliCnc4Axis", "Settings.json");

    private string BundledSettingsPath => Path.Combine(
        AppContext.BaseDirectory, "Application", "Settings", "Settings.json");

    public MainWindow()
    {
        InitializeComponent();
        var workArea = SystemParameters.WorkArea;
        if (workArea.Width > 0 && workArea.Height > 0)
        {
            Width = Math.Min(Width, workArea.Width * 0.94);
            Height = Math.Min(Height, workArea.Height * 0.92);
            MinWidth = Math.Min(MinWidth, workArea.Width * 0.82);
            MinHeight = Math.Min(MinHeight, Math.Max(320, workArea.Height * 0.82));
        }
        InitializeIndustrialViewport();
        _simulationTimer.Tick += (_, _) => AdvanceProgramExecutionFrame();
        Closed += (_, _) => _simulationTimer.Stop();

        var sourcePath = File.Exists(UserSettingsPath) ? UserSettingsPath : BundledSettingsPath;
        var settingsResult = SettingsLoader.LoadFromFile(sourcePath);
        _settingsLoaded = settingsResult.IsSuccess;
        _settings = settingsResult.Settings ?? CreateSafeSimulationSettings();
        _arabic = _settings.Ui.Language == "ar";
        _machineState = CreateSimulationState(_settings);
        _settings.MachineConfiguration ??= new global::JandaliCnc4Axis.Core.Machine.MachineConfiguration();
        _machineSimulation = new global::JandaliCnc4Axis.Core.Machine.MachineSimulationCoordinator(_settings.MachineConfiguration, new global::JandaliCnc4Axis.Core.Machine.VirtualIoRegistry(), _programExecution);
        RebuildManualMotionServices();
        _manualMotionTimer.Tick += (_, _) => AdvanceManualMotion();
        Deactivated += (_, _) => StopManualMotionOnFocusLoss();

        ConfigureJogStep(GetDisplayJogStepFromSettings());
        ConfigureRotaryJogStep(_settings.Simulation.JogStepDegrees);
        ConfigureMpgPreferences();
        LoadBoardProfiles();
        RefreshBoardList();
        ApplyLanguage();
        EmbeddedCadWorkspace.EmbeddedMode = true;
        EmbeddedCadWorkspace.OpenSimulationWindowOnGenerate = false;
        EmbeddedCadWorkspace.SetLanguage(_arabic);
        EmbeddedCadWorkspace.ProjectChanged += UpdateProjectPreview;
        EmbeddedCadWorkspace.ToolpathsGenerated += UpdateToolpathPreview;
        UpdateProjectPreview(EmbeddedCadWorkspace.CurrentProject);
        EmbeddedCamSetup.SetLanguage(_arabic);
        EmbeddedCamSetup.SaveRequested += EmbeddedCamSetup_SaveRequested;
        EmbeddedCamSetup.CancelRequested += EmbeddedCamSetup_CancelRequested;
        _camWorkingCopy = CreateProjectWorkingCopy(_activeProject!);
        EmbeddedCamSetup.BindProject(_camWorkingCopy, _arabic);
        EmbeddedGCodePreview.SetLanguage(_arabic);
        EmbeddedGCodePreview.Clear();
        ApplyAxisModeUi();
        UpdateDro();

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
        var usesInches = string.Equals(settings.Machine.Units, "inch", StringComparison.OrdinalIgnoreCase);
        var minimum = usesInches
            ? LengthUnitConverter.Convert(limits.Minimum, LengthUnit.Millimeter, LengthUnit.Inch)
            : limits.Minimum;
        var maximum = usesInches
            ? LengthUnitConverter.Convert(limits.Maximum, LengthUnit.Millimeter, LengthUnit.Inch)
            : limits.Maximum;
        var rotaryLimits = settings.Simulation.SoftLimitsDegrees;
        var axes = settings.Machine.ActiveAxes
            .Select(name => Enum.Parse<AxisId>(name, ignoreCase: true))
            .Select(axis => axis == AxisId.A
                ? new AxisState(axis, minimum: rotaryLimits.Minimum, maximum: rotaryLimits.Maximum)
                : new AxisState(axis, minimum: minimum, maximum: maximum));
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
            return GetDisplayJogStepFromSettings();
        }
    }

    private double GetDisplayJogStepFromSettings() =>
        string.Equals(_settings.Machine.Units, "inch", StringComparison.OrdinalIgnoreCase)
            ? LengthUnitConverter.Convert(_settings.Simulation.JogStepMm, LengthUnit.Millimeter, LengthUnit.Inch)
            : _settings.Simulation.JogStepMm;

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

    private double RotaryJogStep
    {
        get
        {
            if (RotaryJogStepCombo.SelectedItem is ComboBoxItem item &&
                double.TryParse(item.Content?.ToString(), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out var value) &&
                double.IsFinite(value) && value > 0)
                return value;
            return _settings.Simulation.JogStepDegrees;
        }
    }

    private void ConfigureRotaryJogStep(double value)
    {
        var item = RotaryJogStepCombo.Items.OfType<ComboBoxItem>().FirstOrDefault(candidate =>
            double.TryParse(candidate.Content?.ToString(), NumberStyles.Float,
                CultureInfo.InvariantCulture, out var candidateValue) &&
            Math.Abs(candidateValue - value) < 0.0000001);

        if (item is null)
        {
            item = new ComboBoxItem { Content = value.ToString("0.###", CultureInfo.InvariantCulture) };
            RotaryJogStepCombo.Items.Add(item);
        }

        RotaryJogStepCombo.SelectedItem = item;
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
        if (ContinuousJogCheckBox.IsChecked == true) return;
        if (!TryReadJogRequest(sender, out var axis, out var direction)) return;
        var step = axis == MotionAxis.A ? RotaryJogStep : JogStep;
        StartManualJog(axis, step * direction);
    }

    private bool TryReadJogRequest(object? sender, out MotionAxis axis, out int direction)
    {
        axis = MotionAxis.X;
        direction = 0;
        if (sender is not Button button || button.Tag is not string tag) return false;
        var parts = tag.Split(',');
        if (parts.Length != 2 ||
            !Enum.TryParse(parts[0], true, out axis) ||
            !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out direction) ||
            direction is not (-1 or 1))
            return false;
        return true;
    }

    private void StartManualJog(MotionAxis axis, double distance)
    {
        _machineSimulation?.RefreshSafety();
        if (_machineSimulation?.MotionPermitted == false || _manualMotionEngine is null)
        {
            SetStatus(_arabic ? "الحركة محظورة بسبب قفل أمان المحاكاة." : "Motion blocked by the simulation safety interlock.");
            return;
        }
        var result = _manualMotionEngine.StartJogIncrement(axis, distance, 300);
        if (result == global::JandaliCnc4Axis.Core.Machine.ManualMotionCommandResult.Accepted)
        {
            _manualMotionTimer.Start();
            SetStatus(_arabic ? "تحريك تدريجي مخطط — محاكاة فقط." : "Planner-controlled incremental Jog — simulation only.");
        }
        else
            SetStatus(_manualMotionEngine.Snapshot.Message ??
                (_arabic ? $"تم رفض التحريك: {result}" : $"Jog rejected: {result}"));
    }

    private void JogButton_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (ContinuousJogCheckBox.IsChecked != true ||
            sender is not Button button ||
            !TryReadJogRequest(button, out var axis, out var direction) ||
            _manualMotionEngine is null)
            return;

        // Capture the pointer so release is observed even if it happens outside the button.
        if (!button.CaptureMouse())
        {
            SetStatus(_arabic ? "تعذر التقاط زر التحريك؛ لم تبدأ الحركة." :
                "Could not capture the Jog control; motion was not started.");
            e.Handled = true;
            return;
        }

        _machineSimulation?.RefreshSafety();
        var result = _manualMotionEngine.StartJogContinuous(axis, direction, 300, 0.1);
        if (result == global::JandaliCnc4Axis.Core.Machine.ManualMotionCommandResult.Accepted)
        {
            _continuousJogHeld = true;
            _manualMotionTimer.Start();
            SetStatus(_arabic ? "تحريك مستمر مقسّم إلى مقاطع مخططة؛ ارفع إصبعك للإيقاف." :
                "Hold-to-Jog is running in planned segments; release to stop at the next rest boundary.");
        }
        else
        {
            button.ReleaseMouseCapture();
            SetStatus(_manualMotionEngine.Snapshot.Message ?? result.ToString());
        }
        e.Handled = true;
    }

    private void JogButton_PreviewMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_continuousJogHeld) return;
        RequestContinuousJogStop();
        if (sender is Button button && button.IsMouseCaptured)
            button.ReleaseMouseCapture();
        e.Handled = true;
    }

    private void JogButton_LostMouseCapture(object sender, MouseEventArgs e) =>
        RequestContinuousJogStop();

    private void RequestContinuousJogStop()
    {
        if (!_continuousJogHeld) return;
        _continuousJogHeld = false;
        _manualMotionEngine?.RequestContinuousJogStop();
    }

    private void UpdateMachineStateFromMachinePosition(ToolpathPosition position)
    {
        var usesInches = string.Equals(_settings.Machine.Units, "inch", StringComparison.OrdinalIgnoreCase);
        var axes = new List<AxisState>();
        foreach (var axis in _machineState.Axes.Values)
        {
            var value = axis.Axis switch
            {
                AxisId.X => position.X,
                AxisId.Y => position.Y,
                AxisId.Z => position.Z,
                AxisId.A => position.A ?? axis.Position,
                _ => axis.Position
            };
            if (usesInches && axis.Axis is AxisId.X or AxisId.Y or AxisId.Z)
                value = LengthUnitConverter.Convert(value, LengthUnit.Millimeter, LengthUnit.Inch);
            if (!double.IsFinite(value) || value < axis.Minimum || value > axis.Maximum)
                return;
            axes.Add(new AxisState(axis.Axis, value, axis.Minimum, axis.Maximum, axis.IsEnabled));
        }
        _machineState = new MachineState(axes, isSimulation: true,
            isEmergencyStopActive: _machineState.IsEmergencyStopActive);
    }

    private void AdvanceManualMotion()
    {
        if (_manualMotionEngine is null || !_manualMotionEngine.Snapshot.Active)
        {
            _manualMotionTimer.Stop();
            return;
        }
        var owner = _manualMotionEngine.Snapshot.Owner;
        var result = owner == global::JandaliCnc4Axis.Core.Machine.SimulationMotionOwner.Mdi
            ? _mdiSession?.Advance() ?? global::JandaliCnc4Axis.Core.Machine.ManualMotionCommandResult.Idle
            : _manualMotionEngine.Advance();
        UpdateMachineStateFromMachinePosition(_manualMotionEngine.Snapshot.Position);
        UpdateDroFromPosition(_manualMotionEngine.Snapshot.Position);
        if (!_manualMotionEngine.Snapshot.Active)
        {
            _manualMotionTimer.Stop();
            if (owner == global::JandaliCnc4Axis.Core.Machine.SimulationMotionOwner.Mdi)
                MdiStatusText.Text = _mdiSession?.LastMessage ?? result.ToString();
            if (_continuousJogHeld) _continuousJogHeld = false;
        }
    }

    private void MdiSubmit_Click(object sender, RoutedEventArgs e)
    {
        if (_mdiSession is null) return;
        var result = _mdiSession.Submit(MdiCommandBox.Text);
        MdiHistoryList.Items.Insert(0, $"{result.Command}    [{result.Status}]  {result.Message}");
        while (MdiHistoryList.Items.Count > 100) MdiHistoryList.Items.RemoveAt(MdiHistoryList.Items.Count - 1);
        MdiStatusText.Text = result.Message;
        UpdateMdiModalDisplay();
        if (result.Status is global::JandaliCnc4Axis.Core.Machine.MdiCommandStatus.Accepted)
        {
            MdiCommandBox.Clear();
            _manualMotionTimer.Start();
        }
        else if (result.Status == global::JandaliCnc4Axis.Core.Machine.MdiCommandStatus.CompletedModalOnly)
            MdiCommandBox.Clear();
    }

    private void MdiCommandBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        MdiSubmit_Click(sender, new RoutedEventArgs());
        e.Handled = true;
    }

    private void MdiStop_Click(object sender, RoutedEventArgs e)
    {
        var wasMdi = _manualMotionEngine?.Snapshot.Owner == global::JandaliCnc4Axis.Core.Machine.SimulationMotionOwner.Mdi;
        var result = wasMdi
            ? _mdiSession?.Stop() ?? global::JandaliCnc4Axis.Core.Machine.ManualMotionCommandResult.Idle
            : _manualMotionEngine?.Stop() ?? global::JandaliCnc4Axis.Core.Machine.ManualMotionCommandResult.Idle;
        _manualMotionTimer.Stop();
        _continuousJogHeld = false;
        MpgDeadmanCheckBox.IsChecked = false;
        var stoppedPosition = _manualMotionEngine?.Snapshot.Position ?? new ToolpathPosition(0, 0, 0);
        UpdateMachineStateFromMachinePosition(stoppedPosition);
        UpdateDroFromPosition(stoppedPosition);
        MdiStatusText.Text = wasMdi ? (_mdiSession?.LastMessage ?? result.ToString()) : result.ToString();
    }

    private void StopManualMotionOnFocusLoss()
    {
        if (_manualMotionEngine?.Snapshot.Active == true)
        {
            var owner = _manualMotionEngine.Snapshot.Owner;
            if (owner == global::JandaliCnc4Axis.Core.Machine.SimulationMotionOwner.Mdi)
                _mdiSession?.Stop();
            else
                _manualMotionEngine.Stop();
        }
        _continuousJogHeld = false;
        _manualMotionTimer.Stop();
        // Deadman is a momentary session permission, never a remembered preference.
        MpgDeadmanCheckBox.IsChecked = false;
        if (_manualMotionEngine is not null)
        {
            UpdateMachineStateFromMachinePosition(_manualMotionEngine.Snapshot.Position);
            UpdateDroFromPosition(_manualMotionEngine.Snapshot.Position);
        }
    }

    private void SynchronizeManualPositionAfterProgram()
    {
        if (_machineSimulation?.Ownership.Owner != global::JandaliCnc4Axis.Core.Machine.SimulationMotionOwner.None)
            return;
        var position = _programExecution.Snapshot.Position;
        _manualMotionEngine?.SynchronizePosition(position);
        _mdiSession?.SynchronizePosition(position);
        UpdateMachineStateFromMachinePosition(position);
    }

    private void ConfigureMpgPreferences()
    {
        var axis = _settings.Simulation.MpgAxis;
        MpgAxisCombo.SelectedItem = MpgAxisCombo.Items.OfType<ComboBoxItem>()
            .FirstOrDefault(item => string.Equals(item.Content?.ToString(), axis, StringComparison.OrdinalIgnoreCase))
            ?? MpgAxisCombo.Items.OfType<ComboBoxItem>().FirstOrDefault();
        MpgDetentsBox.Text = _settings.Simulation.MpgDetents.ToString(CultureInfo.InvariantCulture);
        ContinuousJogCheckBox.IsChecked = _settings.Simulation.ContinuousJogEnabled;
        SetMpgStepForSelectedAxis();
    }

    private void SetMpgStepForSelectedAxis()
    {
        if (MpgAxisCombo.SelectedItem is not ComboBoxItem axisItem) return;
        var axis = axisItem.Content?.ToString();
        var desired = string.Equals(axis, "A", StringComparison.OrdinalIgnoreCase)
            ? _settings.Simulation.MpgRotaryIncrementDegrees
            : _settings.Simulation.MpgLinearIncrementMm;
        var item = MpgStepCombo.Items.OfType<ComboBoxItem>().FirstOrDefault(candidate =>
            double.TryParse(candidate.Content?.ToString(), NumberStyles.Float,
                CultureInfo.InvariantCulture, out var value) && Math.Abs(value - desired) < 1e-9);
        if (item is not null) MpgStepCombo.SelectedItem = item;
    }

    private void MpgAxisCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsInitialized) return;
        SetMpgStepForSelectedAxis();
    }

    private void MpgStepCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsInitialized || MpgAxisCombo.SelectedItem is not ComboBoxItem axisItem ||
            MpgStepCombo.SelectedItem is not ComboBoxItem stepItem ||
            !double.TryParse(stepItem.Content?.ToString(), NumberStyles.Float,
                CultureInfo.InvariantCulture, out var increment))
            return;
        if (axisItem.Content?.ToString() == "A")
            _settings.Simulation.MpgRotaryIncrementDegrees = increment;
        else
            _settings.Simulation.MpgLinearIncrementMm = increment;
    }

    private void ContinuousJogPreference_Changed(object sender, RoutedEventArgs e)
    {
        if (IsInitialized)
            _settings.Simulation.ContinuousJogEnabled = ContinuousJogCheckBox.IsChecked == true;
    }

    private void MpgApply_Click(object sender, RoutedEventArgs e)
    {
        if (_manualMotionEngine is null ||
            MpgAxisCombo.SelectedItem is not ComboBoxItem axisItem ||
            !Enum.TryParse<MotionAxis>(axisItem.Content?.ToString(), true, out var axis) ||
            MpgStepCombo.SelectedItem is not ComboBoxItem stepItem ||
            !double.TryParse(stepItem.Content?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var increment) ||
            !int.TryParse(MpgDetentsBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var detents))
            return;
        var result = _manualMotionEngine.StartMpgDetents(axis, detents, increment, 300,
            MpgDeadmanCheckBox.IsChecked == true);
        if (result == global::JandaliCnc4Axis.Core.Machine.ManualMotionCommandResult.Accepted)
        {
            _manualMotionTimer.Start();
            MdiStatusText.Text = _arabic ? "حركة MPG افتراضية مقبولة." : "Simulated MPG request accepted.";
        }
        else
            MdiStatusText.Text = _manualMotionEngine.Snapshot.Message ??
                (_arabic ? $"تم رفض MPG: {result}" : $"MPG rejected: {result}");
    }

    private void MpgDeadman_Unchecked(object sender, RoutedEventArgs e)
    {
        _manualMotionEngine?.DisableMpgDeadman();
        if (_manualMotionEngine is not null)
        {
            if (!_manualMotionEngine.Snapshot.Active) _manualMotionTimer.Stop();
            UpdateMachineStateFromMachinePosition(_manualMotionEngine.Snapshot.Position);
            UpdateDroFromPosition(_manualMotionEngine.Snapshot.Position);
        }
    }

    private void UpdateMdiModalDisplay()
    {
        if (_mdiSession is null) return;
        var modal = _mdiSession.ModalState;
        MdiModalStateText.Text = $"G{(modal.Inches ? "20" : "21")} | G{(modal.Absolute ? "90" : "91")} | G{modal.Plane} | G{modal.WorkSystem} | F{modal.FeedRate:F2}";
    }

    private void RebuildManualMotionServices()
    {
        if (_machineSimulation is null) return;
        if (_manualMotionEngine?.Snapshot.Active == true) return;
        var initial = new ToolpathPosition(0, 0, 0, 0);
        var planner = CreateMotionPlannerOptions();
        _manualMotionEngine = new global::JandaliCnc4Axis.Core.Machine.ManualMotionEngine(
            _machineSimulation, planner, initial);
        _mdiSession = new global::JandaliCnc4Axis.Core.Machine.MdiSession(
            _machineSimulation, _manualMotionEngine, planner,
            MachineSetupInterpreterOptionsFactory.Create(_settings.MachineSetup), initial);
        UpdateMdiModalDisplay();
    }

    private void AxisZero_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not string axisName ||
            !Enum.TryParse<AxisId>(axisName, true, out var selectedAxis) ||
            !_machineState.Axes.ContainsKey(selectedAxis))
            return;
        try
        {
            _machineState = new MachineState(
                _machineState.Axes.Values.Select(axis => axis.Axis == selectedAxis ? axis.Zero() : axis),
                isSimulation: true, isEmergencyStopActive: _machineState.IsEmergencyStopActive);
            UpdateDro();
            SetStatus(_arabic ? $"تم تصفير محور {selectedAxis} في المحاكاة فقط." :
                $"Axis {selectedAxis} zeroed in simulation only.");
        }
        catch (InvalidOperationException)
        {
            SetStatus(_arabic ? "الصفر خارج حدود المحور." : "Zero is outside this axis soft limit.");
        }
    }

    private void ViewportModes_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsInitialized || !ReferenceEquals(e.Source, ViewportModes)) return;
        const string mode = "Machine control";
        SetStatus(_arabic ? $"وضع العرض: {mode} — معاينة فقط." : $"Viewport mode: {mode} — preview only.");
    }

    private void InitializeIndustrialViewport()
    {
        MachineViewport.Children.Clear();
        _stockVisual = new ModelVisual3D
        {
            Content = CreateBox(-45, -12, -32, 90, 24, 64,
                Color.FromRgb(52, 83, 112), Color.FromRgb(115, 145, 172))
        };
        MachineViewport.Children.Add(_stockVisual);
        _toolpathVisual = new ModelVisual3D { Content = new Model3DGroup() };
        MachineViewport.Children.Add(_toolpathVisual);
        _toolEnvelopeVisual = new ModelVisual3D { Content = new Model3DGroup() };
        MachineViewport.Children.Add(_toolEnvelopeVisual);
        _toolPositionVisual = new ModelVisual3D { Content = new Model3DGroup() };
        MachineViewport.Children.Add(_toolPositionVisual);

        var axisX = CreateBox(-58, -13, -1, 116, 1.4, 1.4, Color.FromRgb(220, 65, 65), Color.FromRgb(220, 65, 65));
        var axisY = CreateBox(-1, -13, -1, 1.4, 58, 1.4, Color.FromRgb(16, 185, 129), Color.FromRgb(16, 185, 129));
        var axisZ = CreateBox(-1, -13, -58, 1.4, 1.4, 116, Color.FromRgb(6, 182, 212), Color.FromRgb(6, 182, 212));
        MachineViewport.Children.Add(new ModelVisual3D { Content = axisX });
        MachineViewport.Children.Add(new ModelVisual3D { Content = axisY });
        MachineViewport.Children.Add(new ModelVisual3D { Content = axisZ });
        MachineViewport.Children.Add(new ModelVisual3D
        {
            Content = new AmbientLight(Color.FromRgb(115, 125, 145))
        });
        MachineViewport.Children.Add(new ModelVisual3D
        {
            Content = new DirectionalLight(Colors.White, new Vector3D(-1, -2, -3))
        });
        UpdateViewportCamera();
    }

    private void UpdateProjectPreview(ProjectDocument project)
    {
        _activeProject = project;
        _externalProgram = null;
        if (ExternalGCodeLines is not null) ExternalGCodeLines.ItemsSource = null;
        if (ExternalGCodeFileText is not null) ExternalGCodeFileText.Text = _arabic ? "لم يتم تحميل برنامج خارجي" : "No external program loaded";
        if (SimVerificationExpander is not null) SimVerificationExpander.Visibility = Visibility.Visible;
        _lastToolpaths = null;
        _lastVerification = null;
        _lastStockRemoval = null;
        _lastSweptVolume = null;
        _lastSimulationOptions = null;
        if (_toolEnvelopeVisual is not null) _toolEnvelopeVisual.Content = new Model3DGroup();
        if (_toolPositionVisual is not null) { _toolPositionVisual.Content = new Model3DGroup(); _toolPositionVisual.Transform = Transform3D.Identity; }
        EmbeddedGCodePreview.Clear();
        _activeSimulation = null;
        _simulationTimer.Stop();
        _simulationFrameIndex = 0;
        if (SimProgressSlider is not null) { SimProgressSlider.Maximum = 0; SimProgressSlider.Value = 0; SimProgressSlider.IsEnabled = false; }
        if (SimCoordinateText is not null) SimCoordinateText.Text = _arabic ? "لا توجد مسارات متحققة" : "No verified toolpath loaded";
        if (SimVerificationText is not null) SimVerificationText.Text = _arabic ? "لا توجد نتيجة تحقق." : "No toolpath verification result loaded.";
        if (SimPlayButton is not null) SimPlayButton.IsEnabled = false;
        if (SimBackButton is not null) SimBackButton.IsEnabled = false;
        if (SimForwardButton is not null) SimForwardButton.IsEnabled = false;
        ClearToolpathOverlay();
        UpdateDro();
        if (_stockVisual is null) return;

        var stock = project.Stock;
        if (stock?.Length is not double length || stock.Width is not double width ||
            stock.Height is not double height ||
            !double.IsFinite(length) || !double.IsFinite(width) || !double.IsFinite(height) ||
            length <= 0 || width <= 0 || height <= 0)
        {
            _stockVisual.Content = CreateBox(-45, -12, -32, 90, 24, 64,
                Color.FromRgb(72, 78, 91), Color.FromRgb(105, 112, 128));
            Viewport3DNoteText.Text = _arabic
                ? "لم تُدخل أبعاد خامة صالحة بعد. المعروض نموذج توضيحي وليس خامة المشروع."
                : "No valid project stock dimensions are available. The visible block is illustrative, not project stock.";
            return;
        }

        var scale = 100.0 / Math.Max(length, Math.Max(width, height));
        var displayLength = length * scale;
        var displayWidth = width * scale;
        var displayHeight = height * scale;
        _stockVisual.Content = CreateBox(-displayLength / 2, -displayHeight / 2, -displayWidth / 2,
            displayLength, displayHeight, displayWidth,
            Color.FromRgb(52, 83, 112), Color.FromRgb(115, 145, 172));
        var unit = string.Equals(project.Units, "inch", StringComparison.OrdinalIgnoreCase) ? "in" : "mm";
        Viewport3DNoteText.Text = _arabic
            ? $"خامة المشروع: طول {length:G6}، عرض {width:G6}، ارتفاع {height:G6} {unit}. العرض يحافظ على النسب؛ ليس مقياساً هندسياً."
            : $"Project stock: L {length:G6} × W {width:G6} × H {height:G6} {unit}. Proportional preview; not a machine-scale model.";
    }


    private void ClearToolpathOverlay()
    {
        if (_toolpathVisual?.Content is Model3DGroup group)
            group.Children.Clear();
    }

    private void UpdateToolpathPreview(ProjectDocument project,
        IReadOnlyList<GeneratedOperationToolpath> toolpaths, ToolpathSimulationResult verification) =>
        UpdateToolpathPreviewWithOptions(project, toolpaths, verification, null);

    private void UpdateToolpathPreviewWithOptions(ProjectDocument project,
        IReadOnlyList<GeneratedOperationToolpath> toolpaths, ToolpathSimulationResult verification,
        ToolpathSimulationOptions? simulationOptions)
    {
        UpdateProjectPreview(project);
        _lastSimulationOptions = simulationOptions ?? new ToolpathSimulationOptions();
        _lastToolpaths = toolpaths;
        _lastVerification = verification;
        _activeSimulation = verification.Verification.HasErrors ? null : verification;
        _simulationTimer.Stop();
        _simulationFrameIndex = 0;
        SimProgressSlider.Maximum = Math.Max(0, (_activeSimulation?.Frames.Count ?? 0) - 1);
        SimProgressSlider.Value = 0;
        SimProgressSlider.IsEnabled = _activeSimulation is { Frames.Count: > 0 };
        SimPlayButton.IsEnabled = SimProgressSlider.IsEnabled;
        SimBackButton.IsEnabled = false;
        SimForwardButton.IsEnabled = SimProgressSlider.IsEnabled && SimProgressSlider.Maximum > 0;
        SimPlayButton.Content = _arabic ? "تشغيل" : "PLAY";
        UpdateVerificationSummary(verification);
        EmbeddedGCodePreview.BindProgram(project, toolpaths, verification, BuildGCodeOptions(project), _arabic, SelectSimulationMove);
        if (_activeSimulation is { Frames.Count: > 0 }) SetSimulationFrame(0);
        else SimCoordinateText.Text = _arabic ? "المسار محجوب بسبب أخطاء التحقق" : "Playback blocked by verification errors";
        UpdateToolEnvelope();
        if (_toolpathVisual?.Content is not Model3DGroup group) return;
        group.Children.Clear();

        if (verification.Verification.HasErrors)
        {
            Viewport3DNoteText.Text = _arabic
                ? "تم حجب عرض المسار: فشل التحقق الهندسي. راجع تقرير المحاكاة."
                : "Toolpath overlay blocked: geometric verification reported errors. Review the simulation report.";
            return;
        }

        var stock = project.Stock;
        var cam = project.Cam;
        if (stock?.Length is not double length || stock.Width is not double width ||
            stock.Height is not double height || cam?.WorkOriginX is not double originX ||
            cam.WorkOriginY is not double originY || cam.WorkOriginZ is not double originZ)
            return;

        var scale = 100.0 / Math.Max(length, Math.Max(width, height));
        Point3D Map(ToolpathPosition p) => new(
            (p.X - originX - length / 2) * scale,
            (p.Z - originZ + height / 2) * scale,
            (p.Y - originY - width / 2) * scale);

        var meshes = Enum.GetValues<ToolpathMoveKind>()
            .ToDictionary(kind => kind, _ => new MeshGeometry3D());
        foreach (var path in toolpaths)
        {
            ToolpathPosition? previous = null;
            foreach (var move in path.Moves)
            {
                if (previous is not null)
                    AddToolpathRibbon(meshes[move.Kind], Map(previous), Map(move.Position), Math.Max(0.28, scale * 0.12));
                previous = move.Position;
            }
        }

        foreach (var item in meshes.Where(item => item.Value.Positions.Count > 0))
        {
            var color = item.Key switch
            {
                ToolpathMoveKind.Rapid or ToolpathMoveKind.Retract => Color.FromRgb(45, 155, 235),
                ToolpathMoveKind.LeadIn or ToolpathMoveKind.LeadOut => Color.FromRgb(165, 105, 235),
                _ => Color.FromRgb(245, 145, 55)
            };
            var material = new DiffuseMaterial(new SolidColorBrush(color));
            group.Children.Add(new GeometryModel3D(item.Value, material) { BackMaterial = material });
        }

        var warningCount = verification.Verification.Findings.Count(x => x.Severity == SimulationSeverity.Warning);
        Viewport3DNoteText.Text = _arabic
            ? $"مسارات معروضة: {verification.Frames.Count} إطاراً | تحذيرات: {warningCount}. العرض هندسي فقط ولا يثبت صلاحية الماكينة."
            : $"Verified path preview: {verification.Frames.Count} frames | Warnings: {warningCount}. Geometry preview only; machine travel and hardware safety are not certified.";

        UpdateStockRemovalPreview(project, toolpaths);
        var removalNote = _lastStockRemoval is { IsValid: true, HasRemoval: true } removal
            ? (_arabic ? $"إزالة خامة تقريبية: {removal.RemovedVoxelCount}/{removal.TotalVoxelCount} خلية." :
                $"Approximate stock removal: {removal.RemovedVoxelCount}/{removal.TotalVoxelCount} voxels.")
            : _lastStockRemoval?.Warnings.FirstOrDefault() ?? _lastStockRemoval?.Errors.FirstOrDefault() ??
                (_arabic ? "لم تُعرض إزالة الخامة." : "No stock-removal surface shown.");
        var envelopeNote = _lastSweptVolume is { IsSupported: true } swept
            ? (_arabic
                ? $"حجم ممسوح فعلياً للقاطع/الحامل: {swept.Segments.Count} مقطعاً خطياً مبنياً من إطارات المحاكاة."
                : $"Cutter/holder swept envelope: {swept.Segments.Count} connected intervals built from simulation frames.")
            : (_lastSweptVolume?.Message ?? (_arabic ? "لم يتم إنشاء حجم ممسوح." : "No swept-volume preview was generated."));
        if (_lastSweptVolume?.IsTruncated == true)
            envelopeNote += _arabic ? " (تم تطبيق حد الأداء)." : " (preview segment limit applied).";
        Viewport3DNoteText.Text += $" | {removalNote} | {envelopeNote}";
    }

    private void UpdateStockRemovalPreview(ProjectDocument project,
        IReadOnlyList<GeneratedOperationToolpath> toolpaths)
    {
        _lastStockRemoval = StockRemovalSimulator.Simulate(project, toolpaths);
        if (_stockVisual is null || _lastStockRemoval is not { IsValid: true, HasRemoval: true, GridX: > 0 }) return;
        var stock = project.Stock;
        if (stock?.Length is not double length || stock.Width is not double width || stock.Height is not double height) return;
        var scale = 100.0 / Math.Max(length, Math.Max(width, height));
        _stockVisual.Content = CreateStockRemovalVisual(_lastStockRemoval, scale);
    }

    private static Model3DGroup CreateStockRemovalVisual(StockRemovalPreviewResult result, double scale)
    {
        var exterior = new MeshGeometry3D();
        var cutSurface = new MeshGeometry3D();
        bool Occupied(int x, int y, int z) =>
            x >= 0 && x < result.GridX && y >= 0 && y < result.GridY && z >= 0 && z < result.GridZ &&
            result.RemainingMaterial[(z * result.GridY + y) * result.GridX + x];

        void Face(MeshGeometry3D mesh, Point3D p0, Point3D p1, Point3D p2, Point3D p3, Vector3D normal)
        {
            var first = mesh.Positions.Count;
            mesh.Positions.Add(p0); mesh.Positions.Add(p1); mesh.Positions.Add(p2); mesh.Positions.Add(p3);
            for (var i = 0; i < 4; i++) mesh.Normals.Add(normal);
            mesh.TriangleIndices.Add(first); mesh.TriangleIndices.Add(first + 1); mesh.TriangleIndices.Add(first + 2);
            mesh.TriangleIndices.Add(first); mesh.TriangleIndices.Add(first + 2); mesh.TriangleIndices.Add(first + 3);
        }

        for (var z = 0; z < result.GridZ; z++)
        for (var y = 0; y < result.GridY; y++)
        for (var x = 0; x < result.GridX; x++)
        {
            if (!Occupied(x, y, z)) continue;
            var x0 = (x * result.CellSizeX - result.StockLength / 2) * scale;
            var x1 = ((x + 1) * result.CellSizeX - result.StockLength / 2) * scale;
            var y0 = (z * result.CellSizeZ - result.StockHeight / 2) * scale;
            var y1 = ((z + 1) * result.CellSizeZ - result.StockHeight / 2) * scale;
            var z0 = (y * result.CellSizeY - result.StockWidth / 2) * scale;
            var z1 = ((y + 1) * result.CellSizeY - result.StockWidth / 2) * scale;

            if (!Occupied(x - 1, y, z)) Face(x == 0 ? exterior : cutSurface,
                new(x0,y0,z0), new(x0,y0,z1), new(x0,y1,z1), new(x0,y1,z0), new(-1,0,0));
            if (!Occupied(x + 1, y, z)) Face(x == result.GridX - 1 ? exterior : cutSurface,
                new(x1,y0,z0), new(x1,y1,z0), new(x1,y1,z1), new(x1,y0,z1), new(1,0,0));
            if (!Occupied(x, y, z - 1)) Face(z == 0 ? exterior : cutSurface,
                new(x0,y0,z0), new(x1,y0,z0), new(x1,y0,z1), new(x0,y0,z1), new(0,-1,0));
            if (!Occupied(x, y, z + 1)) Face(z == result.GridZ - 1 ? exterior : cutSurface,
                new(x0,y1,z0), new(x0,y1,z1), new(x1,y1,z1), new(x1,y1,z0), new(0,1,0));
            if (!Occupied(x, y - 1, z)) Face(y == 0 ? exterior : cutSurface,
                new(x0,y0,z0), new(x0,y1,z0), new(x1,y1,z0), new(x1,y0,z0), new(0,0,-1));
            if (!Occupied(x, y + 1, z)) Face(y == result.GridY - 1 ? exterior : cutSurface,
                new(x0,y0,z1), new(x1,y0,z1), new(x1,y1,z1), new(x0,y1,z1), new(0,0,1));
        }

        var group = new Model3DGroup();
        var stockMaterial = new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(52, 83, 112)));
        var cutMaterial = new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(235, 135, 55)));
        if (exterior.Positions.Count > 0) group.Children.Add(new GeometryModel3D(exterior, stockMaterial) { BackMaterial = stockMaterial });
        if (cutSurface.Positions.Count > 0) group.Children.Add(new GeometryModel3D(cutSurface, cutMaterial) { BackMaterial = cutMaterial });
        return group;
    }

    private void UpdateToolEnvelope()
    {
        if (_toolEnvelopeVisual is null) return;
        var group = new Model3DGroup();
        _toolEnvelopeVisual.Content = group;
        _lastSweptVolume = ToolpathSweptVolumeBuilder.Build(_activeProject, _lastToolpaths, _activeSimulation);
        if (_lastSweptVolume is not { IsSupported: true } swept || _activeProject is null)
            return;

        var project = _activeProject;
        var stock = project.Stock;
        var cam = project.Cam;
        if (stock?.Length is not double length || stock.Width is not double width ||
            stock.Height is not double height || cam?.WorkOriginX is not double originX ||
            cam.WorkOriginY is not double originY || cam.WorkOriginZ is not double originZ)
            return;

        var scale = 100.0 / Math.Max(length, Math.Max(width, height));
        Point3D Map(ToolpathPosition p) => new(
            (p.X - originX - length / 2) * scale,
            (p.Z - originZ + height / 2) * scale,
            (p.Y - originY - width / 2) * scale);

        var cutterMeshes = Enum.GetValues<ToolpathMoveKind>()
            .ToDictionary(kind => kind, _ => new MeshGeometry3D());
        var holderMesh = new MeshGeometry3D();
        foreach (var segment in swept.Segments)
        {
            var tool = project.Tools.FirstOrDefault(item => item.Id == segment.ToolId);
            if (tool is null || !double.IsFinite(tool.Diameter) || tool.Diameter <= 0 ||
                tool.CuttingLength is not double cuttingLength ||
                !double.IsFinite(cuttingLength) || cuttingLength <= 0)
                continue;

            var startPoint = Map(segment.Start);
            var endPoint = Map(segment.End);
            AddSweptCylinderAlongY(cutterMeshes[segment.MoveKind], startPoint, endPoint,
                tool.Diameter / 2 * scale, cuttingLength * scale);

            if (_lastSimulationOptions?.HolderDiameter is double holderDiameter &&
                _lastSimulationOptions.HolderLength is double holderLength &&
                _lastSimulationOptions.ToolStickout is double stickout &&
                double.IsFinite(holderDiameter) && holderDiameter > 0 &&
                double.IsFinite(holderLength) && holderLength > 0 &&
                double.IsFinite(stickout) && stickout >= 0)
            {
                var holderStart = startPoint + new Vector3D(0, stickout * scale, 0);
                var holderEnd = endPoint + new Vector3D(0, stickout * scale, 0);
                AddSweptCylinderAlongY(holderMesh, holderStart, holderEnd,
                    holderDiameter / 2 * scale, holderLength * scale);
            }
        }

        foreach (var item in cutterMeshes.Where(item => item.Value.Positions.Count > 0))
        {
            var color = item.Key switch
            {
                ToolpathMoveKind.Rapid or ToolpathMoveKind.Retract => Color.FromRgb(45, 155, 235),
                ToolpathMoveKind.LeadIn or ToolpathMoveKind.LeadOut => Color.FromRgb(165, 105, 235),
                _ => Color.FromRgb(245, 145, 55)
            };
            var material = new DiffuseMaterial(new SolidColorBrush(color));
            group.Children.Add(new GeometryModel3D(item.Value, material) { BackMaterial = material });
        }

        if (holderMesh.Positions.Count > 0)
        {
            var holderMaterial = new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(150, 165, 180)));
            group.Children.Add(new GeometryModel3D(holderMesh, holderMaterial) { BackMaterial = holderMaterial });
        }
    }

    /// <summary>
    /// Builds the closed boundary of a cylinder translated along one sampled motion interval.
    /// The end disks, swept end rims and lateral surface are connected into one volume mesh.
    /// </summary>
    private static void AddSweptCylinderAlongY(MeshGeometry3D mesh, Point3D start, Point3D end,
        double radius, double height)
    {
        if (!double.IsFinite(radius) || !double.IsFinite(height) ||
            radius <= 0 || height <= 0 || (end - start).Length <= 1e-8)
            return;

        const int sides = 12;
        var startTop = start + new Vector3D(0, height, 0);
        var endTop = end + new Vector3D(0, height, 0);

        Point3D Ring(Point3D origin, double yOffset, int index)
        {
            var angle = 2 * Math.PI * index / sides;
            return new Point3D(origin.X + Math.Cos(angle) * radius,
                origin.Y + yOffset, origin.Z + Math.Sin(angle) * radius);
        }

        void Triangle(Point3D a, Point3D b, Point3D c)
        {
            var first = mesh.Positions.Count;
            mesh.Positions.Add(a); mesh.Positions.Add(b); mesh.Positions.Add(c);
            mesh.TriangleIndices.Add(first); mesh.TriangleIndices.Add(first + 1);
            mesh.TriangleIndices.Add(first + 2);
        }

        void Quad(Point3D a, Point3D b, Point3D c, Point3D d)
        {
            Triangle(a, b, c);
            Triangle(a, c, d);
        }

        for (var i = 0; i < sides; i++)
        {
            var next = (i + 1) % sides;
            var bottomStart = Ring(start, 0, i);
            var bottomStartNext = Ring(start, 0, next);
            var topStart = Ring(start, height, i);
            var topStartNext = Ring(start, height, next);
            var bottomEnd = Ring(end, 0, i);
            var bottomEndNext = Ring(end, 0, next);
            var topEnd = Ring(end, height, i);
            var topEndNext = Ring(end, height, next);

            Quad(bottomStart, bottomEnd, topEnd, topStart);
            Quad(bottomStart, bottomStartNext, bottomEndNext, bottomEnd);
            Quad(topStart, topEnd, topEndNext, topStartNext);

            Triangle(start, bottomStartNext, bottomStart);
            Triangle(startTop, topStart, topStartNext);
            Triangle(end, bottomEnd, bottomEndNext);
            Triangle(endTop, topEndNext, topEnd);
        }
    }

    private static void AddToolpathRibbon(MeshGeometry3D mesh, Point3D start, Point3D end, double thickness)
    {
        var direction = end - start;
        if (direction.Length < 1e-8) return;
        direction.Normalize();
        var reference = Math.Abs(Vector3D.DotProduct(direction, new Vector3D(0, 1, 0))) > 0.92
            ? new Vector3D(1, 0, 0)
            : new Vector3D(0, 1, 0);
        var side = Vector3D.CrossProduct(direction, reference);
        if (side.Length < 1e-8) return;
        side.Normalize();
        side *= thickness / 2;

        var first = mesh.Positions.Count;
        mesh.Positions.Add(start + side);
        mesh.Positions.Add(start - side);
        mesh.Positions.Add(end - side);
        mesh.Positions.Add(end + side);
        mesh.TriangleIndices.Add(first);
        mesh.TriangleIndices.Add(first + 1);
        mesh.TriangleIndices.Add(first + 2);
        mesh.TriangleIndices.Add(first);
        mesh.TriangleIndices.Add(first + 2);
        mesh.TriangleIndices.Add(first + 3);
    }

    private static GeometryModel3D CreateBox(double x, double y, double z, double width, double height, double depth,
        Color frontColor, Color sideColor)
    {
        var p = new[]
        {
            new Point3D(x,y,z), new Point3D(x+width,y,z), new Point3D(x+width,y+height,z), new Point3D(x,y+height,z),
            new Point3D(x,y,z+depth), new Point3D(x+width,y,z+depth), new Point3D(x+width,y+height,z+depth), new Point3D(x,y+height,z+depth)
        };
        var mesh = new MeshGeometry3D();
        void Face(int a, int b, int c, int d)
        {
            var start = mesh.Positions.Count;
            mesh.Positions.Add(p[a]); mesh.Positions.Add(p[b]); mesh.Positions.Add(p[c]); mesh.Positions.Add(p[d]);
            mesh.TriangleIndices.Add(start); mesh.TriangleIndices.Add(start + 1); mesh.TriangleIndices.Add(start + 2);
            mesh.TriangleIndices.Add(start); mesh.TriangleIndices.Add(start + 2); mesh.TriangleIndices.Add(start + 3);
        }
        Face(0,1,2,3); Face(5,4,7,6); Face(4,0,3,7);
        Face(1,5,6,2); Face(3,2,6,7); Face(4,5,1,0);
        var material = new DiffuseMaterial(new SolidColorBrush(frontColor));
        return new GeometryModel3D(mesh, material) { BackMaterial = new DiffuseMaterial(new SolidColorBrush(sideColor)) };
    }

    private void UpdateViewportCamera()
    {
        var yaw = _viewportYaw * Math.PI / 180;
        var pitch = _viewportPitch * Math.PI / 180;
        var horizontal = _viewportDistance * Math.Cos(pitch);
        var position = new Point3D(horizontal * Math.Sin(yaw), _viewportDistance * Math.Sin(pitch),
            horizontal * Math.Cos(yaw));
        ViewportCamera.Position = position;
        ViewportCamera.LookDirection = new Vector3D(-position.X, -position.Y, -position.Z);
        ViewportCamera.UpDirection = new Vector3D(0, 1, 0);
    }

    private void Viewport3D_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        _viewportDragging = true;
        _viewportLastPoint = e.GetPosition(MachineViewport);
        MachineViewport.CaptureMouse();
    }

    private void Viewport3D_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_viewportDragging) return;
        var point = e.GetPosition(MachineViewport);
        _viewportYaw += (point.X - _viewportLastPoint.X) * 0.65;
        _viewportPitch = Math.Clamp(_viewportPitch - (point.Y - _viewportLastPoint.Y) * 0.55, -75, 75);
        _viewportLastPoint = point;
        UpdateViewportCamera();
    }

    private void Viewport3D_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_viewportDragging) return;
        _viewportDragging = false;
        MachineViewport.ReleaseMouseCapture();
    }

    private void Viewport3D_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        _viewportDistance = Math.Clamp(_viewportDistance * (e.Delta > 0 ? 0.88 : 1.14), 90, 650);
        UpdateViewportCamera();
    }

    private void DrawingButton_Click(object sender, RoutedEventArgs e) => OpenDrawingWorkspace();

    private void OpenDrawingWorkspace()
    {
        ProcessTabs.SelectedItem = WizardsTab;
        EmbeddedCadWorkspace.Focus();
    }

    private void SpindleStartSimulation_Click(object sender, RoutedEventArgs e)
    {
        _simulatedSpindleOn = true;
        UpdateSpindleFeedUi();
        SetStatus(_arabic ? "المغزل الافتراضي يعمل في المحاكاة فقط." : "Simulated spindle state set to ON; no hardware command was sent.");
    }

    private void SpindleStopSimulation_Click(object sender, RoutedEventArgs e)
    {
        _simulatedSpindleOn = false;
        UpdateSpindleFeedUi();
        SetStatus(_arabic ? "المغزل الافتراضي متوقف في المحاكاة فقط." : "Simulated spindle state set to OFF; no hardware command was sent.");
    }

    private void FeedOverride_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (IsInitialized) UpdateSpindleFeedUi();
    }

    private void SpindleOverride_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (IsInitialized) UpdateSpindleFeedUi();
    }

    private void UpdateSpindleFeedUi()
    {
        if (SpindleStateText is null) return;
        SpindleStateText.Text = _arabic
            ? $"حالة المغزل الافتراضية: {(_simulatedSpindleOn ? "يعمل" : "متوقف")}"
            : $"Simulated spindle: {(_simulatedSpindleOn ? "ON" : "OFF")}";
        FeedOverrideLabel.Text = _arabic
            ? $"تجاوز سرعة التغذية: {FeedOverrideSlider.Value:0}%"
            : $"Feed override: {FeedOverrideSlider.Value:0}%";
        SpindleOverrideLabel.Text = _arabic
            ? $"تجاوز سرعة المغزل: {SpindleOverrideSlider.Value:0}%"
            : $"Spindle override: {SpindleOverrideSlider.Value:0}%";
    }


    private UnifiedGCodeOptions CreateInterpreterOptions() =>
        MachineSetupInterpreterOptionsFactory.Create(_settings.MachineSetup);

    private void ApplyMachineMCodeEvents(global::JandaliCnc4Axis.Core.Cam.ProgramExecutionSnapshot snapshot)
    {
        if (_externalProgram is null || _machineSimulation is null) return;
        var dueLines = _externalProgram.Lines.Where(line => line.MCodes is { Count: > 0 } &&
            (_programExecution.CompletedSourceLines.Contains(line.LineNumber) || line.LineNumber == snapshot.ActiveSourceLine) &&
            _processedMachineMCodeLines.Add(line.LineNumber)).ToArray();
        foreach (var line in dueLines)
        foreach (var mCode in line.MCodes!)
        {
            var accepted = mCode switch
            {
                3 or 4 or 5 => _machineSimulation.ApplySpindleMCode(mCode, line.SpindleRpm ?? 0),
                7 or 8 or 9 => _machineSimulation.ApplyCoolantMCode(mCode),
                _ => true
            };
            if (!accepted && (mCode is 3 or 4 or 7 or 8))
                SetStatus(_arabic
                    ? $"تم رفض M{mCode}: تحقق من تفعيل المغزل/التبريد وإعدادات السرعة الافتراضية."
                    : $"M{mCode} rejected by simulation configuration; check spindle/coolant enable and RPM settings.");
        }
    }

    private void MachineConfiguration_Click(object sender, RoutedEventArgs e)
    {
        _settings.MachineConfiguration ??= new global::JandaliCnc4Axis.Core.Machine.MachineConfiguration();
        _machineSimulation?.RefreshSafety();
        var monitorOnly = _simulationTimer.IsEnabled || _machineSimulation?.MotionPermitted == false;
        var dialog = new global::JandaliCnc4Axis.Application.MachineConfigurationWindow.MachineConfigurationWindow(
            _settings.MachineConfiguration, _arabic, _machineSimulation?.Io, monitorOnly, _machineSimulation) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.UpdatedConfiguration is null) return;
        _settings.MachineConfiguration = dialog.UpdatedConfiguration;
        _machineSimulation = new global::JandaliCnc4Axis.Core.Machine.MachineSimulationCoordinator(_settings.MachineConfiguration,
            _machineSimulation?.Io ?? new global::JandaliCnc4Axis.Core.Machine.VirtualIoRegistry(), _programExecution);
        _settings.MachineSetup.AxisMode = _settings.MachineConfiguration.AxisMode == global::JandaliCnc4Axis.Core.Machine.MachineAxisMode.FourAxis
            ? "FourAxis" : "ThreeAxis";
        _settings.Machine.ActiveAxes = _settings.MachineConfiguration.Axes
            .Where(axis => axis.Enabled).Select(axis => axis.Axis.ToString()).ToList();
        SaveSettingsButton_Click(this, new RoutedEventArgs());
        SetStatus(_arabic
            ? "تم تحديث إعداد الماكينة والمداخل والمخارج الافتراضية وحفظها. محاكاة فقط."
            : "Machine configuration and virtual I/O settings saved. Simulation only.");
    }

    private void MachineSetup_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new MachineSetupDialog(_settings, _arabic) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        SaveSettingsButton_Click(SaveSettingsButton, new RoutedEventArgs());
        SetStatus(_arabic
            ? "تم حفظ إزاحات العمل وجدول الأدوات. ستُطبّق على ملفات G-code المستوردة لاحقاً."
            : "Work offsets and tool registers saved. They will be applied to subsequently imported G-code.");
    }

    private void AxisModeButton_Click(object sender, RoutedEventArgs e)
    {
        var next = MachineAxisMode.IsFourAxis(_settings.MachineSetup.AxisMode)
            ? MachineAxisMode.ThreeAxis : MachineAxisMode.FourAxis;
        _settings.MachineSetup.AxisMode = next;
        _settings.Machine.ActiveAxes = MachineAxisMode.GetActiveAxes(next).ToList();
        var axes = _settings.Machine.ActiveAxes.Select(name => Enum.Parse<AxisId>(name, true)).ToHashSet();
        var states = _machineState.Axes.Values.Where(axis => axes.Contains(axis.Axis)).ToList();
        foreach (var axis in axes.Where(axis => states.All(state => state.Axis != axis)))
            states.Add(axis == AxisId.A
                ? new AxisState(axis, minimum: _settings.Simulation.SoftLimitsDegrees.Minimum, maximum: _settings.Simulation.SoftLimitsDegrees.Maximum)
                : new AxisState(axis, minimum: _settings.Simulation.SoftLimitsMm.Minimum, maximum: _settings.Simulation.SoftLimitsMm.Maximum));
        _machineState = new MachineState(states, isSimulation: true, isEmergencyStopActive: _machineState.IsEmergencyStopActive);
        ApplyAxisModeUi();
        UpdateSimulationReadout();
        SaveSettingsButton_Click(SaveSettingsButton, new RoutedEventArgs());
        SetStatus(_arabic
            ? (next == MachineAxisMode.ThreeAxis ? "وضع 3 محاور X/Y/Z — تم إخفاء المحور A." : "وضع 4 محاور X/Y/Z/A — تمت استعادة المحور A.")
            : (next == MachineAxisMode.ThreeAxis ? "3-axis X/Y/Z mode — A axis hidden." : "4-axis X/Y/Z/A mode — A axis restored."));
    }

    private void ApplyAxisModeUi()
    {
        var fourAxis = MachineAxisMode.IsFourAxis(_settings.MachineSetup.AxisMode);
        var visibility = fourAxis ? Visibility.Visible : Visibility.Collapsed;
        AxisADroPanel.Visibility = visibility;
        AxisAJogPanel.Visibility = visibility;
        APlusJogButton.Visibility = visibility;
        AMinusJogButton.Visibility = visibility;
        UpdateAxisModeButtonText();
    }

    private void UpdateAxisModeButtonText()
    {
        if (AxisModeButton is null) return;
        var fourAxis = MachineAxisMode.IsFourAxis(_settings.MachineSetup.AxisMode);
        AxisModeButton.Content = _arabic
            ? (fourAxis ? "وضع 4 محاور" : "وضع 3 محاور")
            : (fourAxis ? "4-axis mode" : "3-axis mode");
    }

    private void LoadExternalGCode_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = _arabic ? "فتح ملف G-code خارجي" : "Load external G-code",
            Filter = "CNC G-code (*.nc;*.tap;*.gcode;*.ngc;*.cnc;*.txt)|*.nc;*.tap;*.gcode;*.ngc;*.cnc;*.txt|All files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true) return;

        try
        {
            var info = new FileInfo(dialog.FileName);
            if (info.Length > 20 * 1024 * 1024)
            {
                SetStatus(_arabic ? "الملف أكبر من حد المعاينة 20 ميغابايت." : "File exceeds the 20 MB preview limit.");
                return;
            }

            var source = File.ReadAllText(dialog.FileName);
            var interpreted = ExternalGCodeParser.Interpret(source, Path.GetFileName(dialog.FileName), CreateInterpreterOptions());
            var parsed = interpreted.Program;
            if (!parsed.IsValid)
            {
                var details = string.Join(Environment.NewLine, parsed.Errors.Take(20)
                    .Select(issue => $"Line {issue.LineNumber} [{issue.Code}]: {issue.Message}"));
                MessageBox.Show(this, details, _arabic ? "تعذر تحليل ملف G-code" : "External G-code parse failed",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                SetStatus(_arabic ? $"لم يتم تحميل الملف: {parsed.Errors.Count} أخطاء تحليل." :
                    $"File was not loaded: {parsed.Errors.Count} parser error(s).");
                return;
            }

            if (parsed.Moves.Count == 0)
            {
                ExternalGCodeLines.ItemsSource = parsed.Lines;
                ExternalGCodeFileText.Text = parsed.SourceName;
                SimProgressSlider.Maximum = 0;
                SimProgressSlider.Value = 0;
                SimProgressSlider.IsEnabled = false;
                SimPlayButton.IsEnabled = false;
                SimPauseButton.IsEnabled = false;
                SimStopButton.IsEnabled = false;
                SimResetButton.IsEnabled = false;
                UpdateDro();
                SetStatus(_arabic ? "تم تحميل الأسطر، لكن لا توجد حركات قابلة للمحاكاة أو العرض." : "Source lines loaded, but no drawable moves were found.");
                return;
            }

            var motionPlan = MotionPlanner.Plan(interpreted, CreateMotionPlannerOptions());
            if (!motionPlan.IsValid)
            {
                _externalProgram = parsed;
                _externalMotionPlan = null;
                ExternalGCodeLines.ItemsSource = parsed.Lines;
                ExternalGCodeFileText.Text = $"{parsed.SourceName} | {parsed.Moves.Count} moves — planning blocked";
                RenderExternalGCodePreview(parsed);
                SimPlayButton.IsEnabled = false;
                SimPauseButton.IsEnabled = false;
                SimStopButton.IsEnabled = false;
                SimResetButton.IsEnabled = false;
                var planningErrors = string.Join(Environment.NewLine, motionPlan.Issues.Take(12)
                    .Select(issue => $"Line {issue.SourceLine?.ToString() ?? "—"} [{issue.Code}]: {issue.Message}"));
                MessageBox.Show(this, planningErrors, _arabic ? "تعذر تخطيط الحركة" : "Motion planning blocked",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                SetStatus(_arabic
                    ? "تم تحميل المعاينة الهندسية، لكن التشغيل محجوب. أدخل حدود المحاور المقاسة وإعدادات الدوران أولاً."
                    : "Geometry preview loaded, but playback is blocked. Enter measured axis limits and rotary settings first.");
                return;
            }

            _externalProgram = parsed;
            _externalMotionPlan = motionPlan;
            _externalPathControlBySourceLine = interpreted.ModalStates.Where(x => x.SourceLine > 0)
                .GroupBy(x => x.SourceLine).ToDictionary(x => x.Key, x => x.Last().PathControlMode == 61
                    ? MotionPathControlMode.ExactStop : MotionPathControlMode.Continuous);
            _externalFrameMoveIndexes.Clear();
            _externalFrameSamples.Clear();
            _externalMoveEndFrames.Clear();
            _feedHoldDecelerating = false;
            _feedHoldStopFrame = -1;
            _programExecution.Load(parsed, new ProgramExecutionOptions
            {
                SingleBlock = SingleBlockCheckBox.IsChecked == true,
                OptionalStopEnabled = OptionalStopCheckBox.IsChecked == true
            });
            _processedMachineMCodeLines.Clear();
            _lastToolpaths = null;
            _lastVerification = null;
            _lastStockRemoval = null;
            _lastSweptVolume = null;
            _lastSimulationOptions = null;
            EmbeddedGCodePreview.Clear();
            ExternalGCodeLines.ItemsSource = parsed.Lines;
            ExternalGCodeFileText.Text = $"{parsed.SourceName}  |  {parsed.Moves.Count} moves";
            SimVerificationExpander.Visibility = Visibility.Collapsed;

            var findings = parsed.Warnings.Select(warning =>
                new SimulationFinding(SimulationSeverity.Warning, "EXTERNAL_PREVIEW_ONLY", warning)).ToArray();
            var frames = new List<SimulationFrame>();
            double feedDistance = 0, rapidDistance = 0, feedTime = 0, rapidTime = 0;
            foreach (var block in motionPlan.Blocks)
            {
                var move = parsed.Moves[block.CanonicalMoveIndex];
                var previousDistance = 0d;
                for (var sampleIndex = 0; sampleIndex < block.Samples.Count; sampleIndex++)
                {
                    if (frames.Count > 0 && sampleIndex == 0) continue;
                    var sample = block.Samples[sampleIndex];
                    var deltaDistance = Math.Max(0, sample.PathDistanceMm - previousDistance);
                    if (move.Kind == ToolpathMoveKind.Rapid) rapidDistance += deltaDistance;
                    else feedDistance += deltaDistance;
                    previousDistance = sample.PathDistanceMm;
                    frames.Add(new SimulationFrame(block.SourceLine, block.SourceLine, parsed.Moves.Count,
                        sample.Position, sample.TimeSeconds, feedDistance, rapidDistance));
                    _externalFrameMoveIndexes.Add(block.CanonicalMoveIndex);
                    _externalFrameSamples.Add(sample);
                }
                _externalMoveEndFrames.Add(frames.Count - 1);
                if (move.Kind == ToolpathMoveKind.Rapid) rapidTime += block.DurationSeconds;
                else feedTime += block.DurationSeconds;
            }
            if (frames.Count == 0)
            {
                SetStatus(_arabic ? "لم ينتج مخطط الحركة أي عينات." : "The motion planner produced no samples.");
                return;
            }
            _activeSimulation = new ToolpathSimulationResult(frames,
                new ToolpathVerificationReport(findings), feedDistance, rapidDistance,
                feedTime, rapidTime, motionPlan.TotalDurationSeconds, 0);
            _externalBaseSimulation = _activeSimulation;
            _externalBaseFrameMoveIndexes.Clear();
            _externalBaseFrameMoveIndexes.AddRange(_externalFrameMoveIndexes);
            _externalBaseFrameSamples.Clear();
            _externalBaseFrameSamples.AddRange(_externalFrameSamples);
            _externalBaseMoveEndFrames.Clear();
            foreach (var endFrame in _externalMoveEndFrames) _externalBaseMoveEndFrames.Add(endFrame);
            _simulationTimer.Stop();
            _simulationFrameIndex = 0;
            SimProgressSlider.Maximum = Math.Max(0, frames.Count - 1);
            SimProgressSlider.Value = 0;
            SimProgressSlider.IsEnabled = false;
            SimPlayButton.IsEnabled = frames.Count > 1;
            SimPauseButton.IsEnabled = frames.Count > 1;
            SimStopButton.IsEnabled = frames.Count > 1;
            SimResetButton.IsEnabled = frames.Count > 1;
            SimBackButton.IsEnabled = false;
            SimForwardButton.IsEnabled = false;
            SimPlayButton.Content = _arabic ? "بدء الدورة" : "CYCLE START";
            var warningSummary = parsed.Warnings.Count == 0 ? "None" :
                string.Join(" | ", parsed.Warnings.Take(4));
            SimVerificationText.Text = _arabic
                ? $"تم تحليل الملف: {parsed.Lines.Count} سطراً، {parsed.Moves.Count} حركة. تحذيرات المحلل ({parsed.Warnings.Count}): {warningSummary}. تُطبّق إزاحات العمل المهيأة صراحةً؛ لم يتم التحقق من حدود الآلة أو الخامة."
                : $"Parsed {parsed.Lines.Count} source lines and {parsed.Moves.Count} preview moves. Parser warnings ({parsed.Warnings.Count}): {warningSummary}. Work offsets are applied only from explicit interpreter configuration; machine limits and stock are not verified.";
            SimulationNoteText.Text = _arabic
                ? "معاينة ملف خارجي فقط. لا يتم إرسال أوامر للمغزل أو التبريد أو مبدل الأدوات أو وحدة التحكم."
                : "External-file preview only. No spindle, coolant, tool changer or controller commands are sent.";
            RenderExternalGCodePreview(parsed);
            SetSimulationFrame(0);
            UpdateExternalLineVisuals(frames[0].SegmentIndex);
            SetStatus(_arabic
                ? $"تم تحميل {parsed.SourceName} للمعاينة فقط. راجع التحذيرات قبل الاعتماد على الإحداثيات."
                : $"Loaded {parsed.SourceName} for preview only. Review warnings before relying on coordinates.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            SetStatus((_arabic ? "تعذر قراءة ملف G-code: " : "Could not read G-code file: ") + ex.Message);
        }
    }

    private void RenderExternalGCodePreview(ExternalGCodeProgram program)
    {
        if (_toolpathVisual?.Content is not Model3DGroup group) return;
        group.Children.Clear();
        if (_stockVisual is not null) _stockVisual.Content = new Model3DGroup();
        if (_toolEnvelopeVisual is not null) _toolEnvelopeVisual.Content = new Model3DGroup();
        if (program.Moves.Count == 0)
        {
            if (_toolPositionVisual is not null) _toolPositionVisual.Content = new Model3DGroup();
            Viewport3DNoteText.Text = _arabic ? "الملف لا يحتوي على حركات قابلة للعرض." : "The file contains no drawable motion segments.";
            return;
        }

        var points = program.Moves.SelectMany(move => new[] { move.Start, move.End }).ToArray();
        var minX = points.Min(point => point.X); var maxX = points.Max(point => point.X);
        var minY = points.Min(point => point.Y); var maxY = points.Max(point => point.Y);
        var minZ = points.Min(point => point.Z); var maxZ = points.Max(point => point.Z);
        var span = Math.Max(1, Math.Max(maxX - minX, Math.Max(maxY - minY, maxZ - minZ)));
        var scale = 100d / span;
        var centerX = (minX + maxX) / 2; var centerY = (minY + maxY) / 2; var centerZ = (minZ + maxZ) / 2;
        _externalPreviewScale = scale;
        _externalPreviewCenterX = centerX; _externalPreviewCenterY = centerY; _externalPreviewCenterZ = centerZ;
        if (_stockVisual is not null)
        {
            var width = Math.Max(2, (maxX - minX) * scale);
            var height = Math.Max(2, (maxZ - minZ) * scale);
            var depth = Math.Max(2, (maxY - minY) * scale);
            _stockVisual.Content = CreateBox(-width / 2, -height / 2, -depth / 2, width, height, depth,
                Color.FromRgb(45, 58, 76), Color.FromRgb(82, 102, 128));
        }
        Point3D Map(ToolpathPosition p) => new((p.X - centerX) * scale,
            (p.Z - centerZ) * scale, (p.Y - centerY) * scale);

        var rapid = new MeshGeometry3D();
        var cutting = new MeshGeometry3D();
        foreach (var move in program.Moves)
        {
            var mesh = move.Kind == ToolpathMoveKind.Rapid ? rapid : cutting;
            AddToolpathRibbon(mesh, Map(move.Start), Map(move.End), 0.7);
        }
        foreach (var item in new[]
        {
            (Mesh: rapid, Color: Color.FromRgb(45, 155, 235)),
            (Mesh: cutting, Color: Color.FromRgb(245, 145, 55))
        }.Where(item => item.Mesh.Positions.Count > 0))
        {
            var material = new DiffuseMaterial(new SolidColorBrush(item.Color));
            group.Children.Add(new GeometryModel3D(item.Mesh, material) { BackMaterial = material });
        }

        if (_toolPositionVisual is not null)
        {
            _toolPositionVisual.Content = CreateBox(-1.8, -1.8, -1.8, 3.6, 3.6, 3.6,
                Color.FromRgb(250, 210, 70), Color.FromRgb(255, 245, 180));
            var start = Map(program.Moves[0].Start);
            _toolPositionVisual.Transform = new TranslateTransform3D(start.X, start.Y, start.Z);
        }
        Viewport3DNoteText.Text = _arabic
            ? $"مسار ملف خارجي: {program.Moves.Count} مقطعاً. الأزرق سريع، والبرتقالي تغذية؛ الإزاحات المفعّلة مطبقة، وحدود الآلة غير متحققة."
            : $"External path: {program.Moves.Count} segments. Blue = rapid, orange = feed; enabled WCS/tool registers are applied. Machine limits are not verified and the bounding block is illustrative.";
    }

    private void ExternalGCodeLines_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingExternalLine || _externalProgram is null ||
            ExternalGCodeLines.SelectedItem is not ExternalGCodeLine line || !line.MoveIndex.HasValue ||
            _activeSimulation is null) return;
        for (var i = 0; i < _activeSimulation.Frames.Count; i++)
        {
            if (_activeSimulation.Frames[i].SegmentIndex == line.LineNumber)
            {
                _simulationTimer.Stop();
                SetSimulationFrame(i);
                return;
            }
        }
    }

    private void SimVerify_Click(object sender, RoutedEventArgs e)
    {
        if (_activeProject is null || _lastToolpaths is null)
        {
            SimVerificationText.Text = _arabic ? "أنشئ مسارات أولاً من مساحة CAD." : "Generate toolpaths from the CAD workspace first.";
            return;
        }

        if (!TrySimulationLimits(SimXMinBox, SimXMaxBox, "X", out var x) ||
            !TrySimulationLimits(SimYMinBox, SimYMaxBox, "Y", out var y) ||
            !TrySimulationLimits(SimZMinBox, SimZMaxBox, "Z", out var z) ||
            !TrySimulationLimits(SimAMinBox, SimAMaxBox, "A", out var a) ||
            !TryOptionalSimulationValue(SimHolderDiameterBox, out var holderDiameter) ||
            !TryOptionalSimulationValue(SimHolderLengthBox, out var holderLength) ||
            !TryOptionalSimulationValue(SimToolStickoutBox, out var stickout) ||
            !TryPositiveSimulationValue(SimRapidRateBox, out var rapidRate))
        {
            SimVerificationText.Text = _arabic
                ? "القيم غير صالحة. أدخل الحدين معاً لكل محور، وأدخل سرعة سريعة موجبة."
                : "Invalid values. Enter both limits for each axis and a positive rapid rate.";
            return;
        }

        var project = _activeProject;
        var paths = _lastToolpaths;
        var options = new ToolpathSimulationOptions
        {
            RapidRate = rapidRate,
            MaximumInterpolationStep = 1,
            XLimits = x,
            YLimits = y,
            ZLimits = z,
            ALimits = a,
            HolderDiameter = holderDiameter,
            HolderLength = holderLength,
            ToolStickout = stickout
        };
        ToolpathSimulationResult result;
        try
        {
            result = ToolpathSimulator.Simulate(project, paths, options);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            SimVerificationText.Text = (_arabic ? "تعذر تنفيذ التحقق: " : "Verification could not run: ") + ex.Message;
            return;
        }
        UpdateToolpathPreviewWithOptions(project, paths, result, options);
        SetStatus(result.Verification.HasErrors
            ? (_arabic ? "فشل تحقق المسار؛ تم حجب التشغيل ومعاينة G-code." : "Toolpath verification failed; playback and G-code preview are blocked.")
            : result.Verification.HasWarnings
                ? (_arabic ? "اكتمل التحقق مع تحذيرات. راجع التقرير قبل أي استخدام." : "Verification completed with warnings. Review findings before any use.")
                : (_arabic ? "اجتاز المسار التحقق الهندسي ضمن القيود المدخلة." : "Toolpath passed geometric verification within the entered limits."));
    }

    private static bool TrySimulationLimits(TextBox minBox, TextBox maxBox, string axis, out SimulationAxisLimits? limits)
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

    private static bool TryOptionalSimulationValue(TextBox box, out double? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(box.Text)) return true;
        if (!double.TryParse(box.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) || !double.IsFinite(parsed))
            return false;
        value = parsed;
        return true;
    }

    private static bool TryPositiveSimulationValue(TextBox box, out double value) =>
        double.TryParse(box.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
        double.IsFinite(value) && value > 0;

    private void UpdateVerificationSummary(ToolpathSimulationResult result)
    {
        var errors = result.Verification.Findings.Count(f => f.Severity == SimulationSeverity.Error);
        var warnings = result.Verification.Findings.Count(f => f.Severity == SimulationSeverity.Warning);
        var first = result.Verification.Findings.FirstOrDefault(f => f.Severity != SimulationSeverity.Pass)?.Message
            ?? (_arabic ? "لم تُكتشف مخالفات هندسية." : "No geometric violations found.");
        var errorLabel = _arabic ? "أخطاء" : "Errors";
        var warningLabel = _arabic ? "تحذيرات" : "Warnings";
        var feedLabel = _arabic ? "مسافة التغذية" : "Feed";
        var rapidLabel = _arabic ? "المسافة السريعة" : "Rapid";
        var timeLabel = _arabic ? "الزمن" : "Time";
        SimVerificationText.Text = $"{result.Verification.Overall} | {errorLabel}: {errors} | {warningLabel}: {warnings} | {feedLabel}: {result.FeedDistance:0.##} | {rapidLabel}: {result.RapidDistance:0.##} | {timeLabel}: {result.TotalTimeSeconds:0.##} s | {first}";
        SimVerificationText.Foreground = result.Verification.HasErrors ? Brushes.OrangeRed :
            result.Verification.HasWarnings ? Brushes.Gold : Brushes.LightGreen;
    }

    private void SimPlay_Click(object sender, RoutedEventArgs e)
    {
        _machineSimulation?.RefreshSafety();
        if (_machineSimulation?.Snapshot.MotionInhibited == true)
        {
            SetStatus(_arabic ? "Cycle Start محظور: عالج عطل الحد الافتراضي ثم اضغط RESET." :
                "Cycle Start blocked: release the virtual limit fault, then press RESET.");
            return;
        }
        if (_activeSimulation is not { Frames.Count: > 0 } simulation || _simulationTimer.IsEnabled) return;
        if (_externalProgram is not null)
        {
            var state = _programExecution.Snapshot.State;
            var result = state == ProgramExecutionState.Held
                ? (_machineSimulation?.Resume() ?? _programExecution.Resume())
                : state == ProgramExecutionState.Idle
                    ? (_machineSimulation?.CycleStart() ?? _programExecution.CycleStart())
                    : ProgramExecutionCommandResult.RejectedInvalidState;
            if (result is not (ProgramExecutionCommandResult.Accepted or ProgramExecutionCommandResult.AlreadyInRequestedState))
            {
                SetStatus(_arabic ? "لا يمكن بدء التنفيذ من الحالة الحالية. استخدم إعادة الضبط أولاً." :
                    "Cycle Start is not valid in the current state. Reset first.");
                return;
            }
        }
        else if (_simulationFrameIndex >= simulation.Frames.Count - 1) SetSimulationFrame(0);
        _simulationTimer.Start();
        SimPlayButton.Content = _arabic ? "يعمل" : "RUNNING";
    }

    private void AdvanceProgramExecutionFrame()
    {
        _machineSimulation?.AdvanceSpindle(TimeSpan.FromMilliseconds(120));
        _machineSimulation?.RefreshSafety();
        if (_machineSimulation?.Snapshot.MotionInhibited == true)
        {
            _simulationTimer.Stop();
            SetStatus(_arabic ? "حُظرت الحركة بسبب عطل حد افتراضي. استخدم RESET بعد إزالة سبب العطل." :
                "Motion inhibited by a virtual limit fault. Use RESET after the fault input is released.");
            return;
        }
        if (_externalProgram is null || _activeSimulation is null)
        {
            SetSimulationFrame(_simulationFrameIndex + 1);
            return;
        }

        var nextFrame = Math.Min(_simulationFrameIndex + 1, _activeSimulation.Frames.Count - 1);
        SetSimulationFrame(nextFrame);
        var frame = _activeSimulation.Frames[nextFrame];
        UpdateExternalLineVisuals(frame.SegmentIndex);

        if (_feedHoldDecelerating && nextFrame >= _feedHoldStopFrame)
        {
            _feedHoldDecelerating = false;
            var completedMove = _machineSimulation?.AdvanceExecution() ?? _programExecution.Advance();
            ApplyMachineMCodeEvents(completedMove);
            SynchronizeManualPositionAfterProgram();
            var held = completedMove.State == ProgramExecutionState.Running
                ? ApplyEngineFeedHold() : completedMove;
            _simulationTimer.Stop();
            SimPlayButton.Content = _arabic ? "استئناف" : "RESUME";
            SetStatus(_arabic
                ? "اكتمل التباطؤ المخطط وتوقفت المحاكاة مؤقتاً."
                : "Planned deceleration completed; simulation is held.");
            UpdateExternalLineVisuals(held.ActiveSourceLine ?? frame.SegmentIndex);
            return;
        }

        if (_externalMoveEndFrames.Contains(nextFrame))
        {
            var snapshot = _machineSimulation?.AdvanceExecution() ?? _programExecution.Advance();
            ApplyMachineMCodeEvents(snapshot);
            SynchronizeManualPositionAfterProgram();
            if (snapshot.State is ProgramExecutionState.Held or ProgramExecutionState.Completed or
                ProgramExecutionState.Stopped or ProgramExecutionState.Faulted)
            {
                _simulationTimer.Stop();
                SimPlayButton.Content = snapshot.State == ProgramExecutionState.Held
                    ? (_arabic ? "استئناف" : "RESUME")
                    : (_arabic ? "بدء الدورة" : "CYCLE START");
                var statusMessage = snapshot.State switch
                {
                    ProgramExecutionState.Held when _arabic => "تم الإيقاف عند حد سطر أو توقف M0/M1.",
                    ProgramExecutionState.Completed when _arabic => "اكتمل تنفيذ البرنامج في المحاكاة.",
                    ProgramExecutionState.Stopped when _arabic => "تم إيقاف البرنامج في المحاكاة.",
                    ProgramExecutionState.Held => "Execution held at a source-block or M0/M1 boundary.",
                    ProgramExecutionState.Completed => "Simulation program completed.",
                    ProgramExecutionState.Stopped => "Simulation program stopped.",
                    _ => snapshot.Message ?? "Simulation execution paused."
                };
                SetStatus(statusMessage);
            }
        }
    }

    private ProgramExecutionSnapshot ApplyEngineFeedHold()
    {
        var request = _machineSimulation?.FeedHold() ?? _programExecution.FeedHold();
        return request == ProgramExecutionCommandResult.Accepted
            ? (_machineSimulation?.AdvanceExecution() ?? _programExecution.Advance())
            : _programExecution.Snapshot;
    }

    private void UpdateExternalLineVisuals(int? activeSourceLine)
    {
        if (_externalProgram is null) return;
        ExternalGCodeLines.UpdateLayout();
        foreach (var line in _externalProgram.Lines)
        {
            if (ExternalGCodeLines.ItemContainerGenerator.ContainerFromItem(line) is not ListBoxItem item)
                continue;
            if (line.LineNumber == activeSourceLine)
            {
                item.Background = Brushes.DarkOrange;
                item.Foreground = Brushes.Black;
            }
            else if (_programExecution.CompletedSourceLines.Contains(line.LineNumber))
            {
                item.Background = Brushes.DarkGreen;
                item.Foreground = Brushes.White;
            }
            else
            {
                item.ClearValue(Control.BackgroundProperty);
                item.Foreground = Brushes.Gainsboro;
            }
        }
    }

    private void ExecutionOption_Click(object sender, RoutedEventArgs e)
    {
        var result = _programExecution.SetOptions(new ProgramExecutionOptions
        {
            SingleBlock = SingleBlockCheckBox.IsChecked == true,
            OptionalStopEnabled = OptionalStopCheckBox.IsChecked == true
        });
        if (result == ProgramExecutionCommandResult.RejectedInvalidState)
        {
            SingleBlockCheckBox.IsChecked = _programExecution.Snapshot.SingleBlock;
            OptionalStopCheckBox.IsChecked = _programExecution.Snapshot.OptionalStopEnabled;
            SetStatus(_arabic ? "لا يمكن تغيير خيارات التنفيذ أثناء التشغيل." :
                "Execution options cannot change while the program is running.");
            return;
        }
        SetStatus(_arabic ? "تم تحديث خيارات تنفيذ المحاكاة." : "Simulation execution options updated.");
    }

    private void SimPause_Click(object sender, RoutedEventArgs e)
    {
        if (_externalProgram is not null && _externalMotionPlan is not null &&
            _activeSimulation is not null && _programExecution.Snapshot.State == ProgramExecutionState.Running)
        {
            if (_simulationFrameIndex < 0 || _simulationFrameIndex >= _externalFrameSamples.Count)
            {
                SetStatus(_arabic ? "تعذر تحديد عينة الحركة الحالية." : "Could not identify the current planned motion sample.");
                return;
            }
            var moveIndex = _externalFrameMoveIndexes[_simulationFrameIndex];
            var block = _externalMotionPlan.Blocks[moveIndex];
            var current = _externalFrameSamples[_simulationFrameIndex];
            var deceleration = MotionPlanner.CreateFeedHoldDeceleration(current.Position, block.End,
                block.SourceLine, current.VelocityMmPerSecond, CreateMotionPlannerOptions());
            if (!deceleration.IsValid)
            {
                SetStatus(_arabic
                    ? "تعذر إنشاء تباطؤ آمن داخل المقطع الحالي. لم يتم تنفيذ إيقاف مفاجئ؛ استخدم STOP إذا أردت إنهاء المحاكاة فوراً."
                    : "A controlled stop cannot fit inside the current canonical segment. No abrupt feed-hold was applied; use STOP to terminate the simulation immediately.");
                return;
            }
            if (deceleration.Blocks.Count == 0 || deceleration.Blocks[0].Samples.Count <= 1)
            {
                var atSegmentStart = current.PathDistanceMm <= 1e-8;
                if (atSegmentStart) ApplyEngineFeedHold();
                else
                {
                    var completed = _programExecution.Advance();
                    if (completed.State == ProgramExecutionState.Running) ApplyEngineFeedHold();
                }
                _simulationTimer.Stop();
                SimPlayButton.Content = _arabic ? "استئناف" : "RESUME";
                SetStatus(_arabic ? "تم تطبيق Feed Hold عند سرعة صفر." : "Feed Hold applied at zero velocity.");
                return;
            }

            var tailStartIndex = moveIndex + 1;
            var tailDuration = deceleration.TotalDurationSeconds;
            MotionPlan? tailPlan = null;
            if (tailStartIndex < _externalProgram.Moves.Count)
            {
                var tailProgram = new ExternalGCodeProgram(_externalProgram.SourceName, _externalProgram.Lines,
                    _externalProgram.Moves.Skip(tailStartIndex).ToArray(), _externalProgram.Errors,
                    _externalProgram.Warnings, _externalProgram.UsesInches);
                tailPlan = MotionPlanner.Plan(tailProgram, CreateMotionPlannerOptions());
                if (!tailPlan.IsValid)
                {
                    SetStatus(_arabic
                        ? "تم إلغاء Feed Hold لأن إعادة تخطيط المسار المتبقي فشلت. لم يتم تغيير حالة التنفيذ."
                        : "Feed Hold was cancelled because replanning the remaining path failed. Execution state was not changed.");
                    return;
                }
            }

            var existing = _activeSimulation;
            var frames = existing.Frames.Take(_simulationFrameIndex + 1).ToList();
            while (_externalFrameMoveIndexes.Count > frames.Count) _externalFrameMoveIndexes.RemoveAt(_externalFrameMoveIndexes.Count - 1);
            while (_externalFrameSamples.Count > frames.Count) _externalFrameSamples.RemoveAt(_externalFrameSamples.Count - 1);
            _externalMoveEndFrames.RemoveWhere(index => index > _simulationFrameIndex);
            var feedDistance = frames[^1].FeedDistance;
            var rapidDistance = frames[^1].RapidDistance;
            var previousDistance = 0d;
            foreach (var sample in deceleration.Blocks[0].Samples.Skip(1))
            {
                var delta = Math.Max(0, sample.PathDistanceMm - previousDistance);
                if (_externalProgram.Moves[moveIndex].Kind == ToolpathMoveKind.Rapid) rapidDistance += delta;
                else feedDistance += delta;
                previousDistance = sample.PathDistanceMm;
                var globalSample = sample with { TimeSeconds = current.TimeSeconds + sample.TimeSeconds };
                frames.Add(new SimulationFrame(block.SourceLine, block.SourceLine, _externalProgram.Moves.Count,
                    globalSample.Position, globalSample.TimeSeconds, feedDistance, rapidDistance));
                _externalFrameMoveIndexes.Add(moveIndex);
                _externalFrameSamples.Add(globalSample);
            }
            _feedHoldStopFrame = frames.Count - 1;
            _feedHoldDecelerating = true;

            if (tailPlan is not null)
            {
                foreach (var tailBlock in tailPlan.Blocks)
                {
                    var tailMove = _externalProgram.Moves[tailStartIndex + tailBlock.CanonicalMoveIndex];
                    var previousTailDistance = 0d;
                    for (var sampleIndex = 0; sampleIndex < tailBlock.Samples.Count; sampleIndex++)
                    {
                        if (sampleIndex == 0) continue;
                        var sample = tailBlock.Samples[sampleIndex];
                        var delta = Math.Max(0, sample.PathDistanceMm - previousTailDistance);
                        if (tailMove.Kind == ToolpathMoveKind.Rapid) rapidDistance += delta;
                        else feedDistance += delta;
                        previousTailDistance = sample.PathDistanceMm;
                        var globalSample = sample with
                        {
                            TimeSeconds = current.TimeSeconds + tailDuration + sample.TimeSeconds
                        };
                        frames.Add(new SimulationFrame(tailBlock.SourceLine, tailBlock.SourceLine,
                            _externalProgram.Moves.Count, globalSample.Position,
                            globalSample.TimeSeconds, feedDistance, rapidDistance));
                        _externalFrameMoveIndexes.Add(tailStartIndex + tailBlock.CanonicalMoveIndex);
                        _externalFrameSamples.Add(globalSample);
                    }
                    _externalMoveEndFrames.Add(frames.Count - 1);
                }
            }
            _activeSimulation = new ToolpathSimulationResult(frames, existing.Verification,
                feedDistance, rapidDistance, existing.FeedTimeSeconds, existing.RapidTimeSeconds,
                frames[^1].ElapsedSeconds, existing.RotaryTravelDegrees,
                existing.VerifiedToolpathFingerprint, existing.VerifiedProjectFingerprint);
            SimProgressSlider.Maximum = frames.Count - 1;
            SetStatus(_arabic ? "Feed Hold: يجري تنفيذ تباطؤ مخطط حتى سرعة صفر." :
                "Feed Hold: executing a planned deceleration to zero velocity.");
            return;
        }

        _simulationTimer.Stop();
        SimPlayButton.Content = _arabic ? "استئناف" : "RESUME";
        SetStatus(_arabic ? "تم إيقاف المحاكاة مؤقتاً." : "Simulation playback paused.");
    }

    private void SimStop_Click(object sender, RoutedEventArgs e)
    {
        if (_externalProgram is not null) _ = _machineSimulation?.Stop() ?? _programExecution.Stop();
        _simulationTimer.Stop();
        SimPlayButton.Content = _arabic ? "تشغيل" : "CYCLE START";
        SetStatus(_arabic ? "أُوقف تنفيذ البرنامج في المحاكاة." : "Simulation program execution stopped.");
    }

    private void SimReset_Click(object sender, RoutedEventArgs e)
    {
        _simulationTimer.Stop();
        if (_programExecution.Snapshot.State is ProgramExecutionState.Running or ProgramExecutionState.HoldPending)
            _ = _machineSimulation?.Stop() ?? _programExecution.Stop();
        var reset = _machineSimulation?.Reset() ?? _programExecution.Reset();
        if (reset != ProgramExecutionCommandResult.Accepted)
        {
            SetStatus(_arabic ? "تعذر RESET: ما زال مفتاح حد افتراضي مفعلاً أو الحالة غير صالحة." :
                "RESET rejected: a virtual limit remains active or the execution state is invalid.");
            return;
        }
        if (_externalProgram is not null)
        {
            if (_externalBaseSimulation is not null)
            {
                _activeSimulation = _externalBaseSimulation;
                _externalFrameMoveIndexes.Clear();
                _externalFrameMoveIndexes.AddRange(_externalBaseFrameMoveIndexes);
                _externalFrameSamples.Clear();
                _externalFrameSamples.AddRange(_externalBaseFrameSamples);
                _externalMoveEndFrames.Clear();
                foreach (var endFrame in _externalBaseMoveEndFrames) _externalMoveEndFrames.Add(endFrame);
                _feedHoldDecelerating = false;
                _feedHoldStopFrame = -1;
                SimProgressSlider.Maximum = Math.Max(0, _activeSimulation.Frames.Count - 1);
            }
        }
        SimPlayButton.Content = _arabic ? "تشغيل" : "CYCLE START";
        SetSimulationFrame(0);
    }

    private void SimBack_Click(object sender, RoutedEventArgs e)
    {
        _simulationTimer.Stop();
        SimPlayButton.Content = _arabic ? "تشغيل" : "PLAY";
        SetSimulationFrame(_simulationFrameIndex - 1);
    }

    private void SimForward_Click(object sender, RoutedEventArgs e)
    {
        _simulationTimer.Stop();
        SimPlayButton.Content = _arabic ? "تشغيل" : "PLAY";
        SetSimulationFrame(_simulationFrameIndex + 1);
    }

    private void SimProgress_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_changingSimulationSlider || _activeSimulation is null) return;
        _simulationTimer.Stop();
        SimPlayButton.Content = _arabic ? "تشغيل" : "PLAY";
        SetSimulationFrame((int)Math.Round(SimProgressSlider.Value), updateSlider: false);
    }

    private void SetSimulationFrame(int index, bool updateSlider = true)
    {
        if (_activeSimulation is not { Frames.Count: > 0 } simulation) return;
        _simulationFrameIndex = Math.Clamp(index, 0, simulation.Frames.Count - 1);
        if (updateSlider)
        {
            _changingSimulationSlider = true;
            SimProgressSlider.Value = _simulationFrameIndex;
            _changingSimulationSlider = false;
        }
        var frame = simulation.Frames[_simulationFrameIndex];
        var p = frame.Position;
        UpdateDroFromPosition(p);
        if (_externalProgram is not null && _toolPositionVisual is not null)
        {
            var marker = new Point3D((p.X - _externalPreviewCenterX) * _externalPreviewScale,
                (p.Z - _externalPreviewCenterZ) * _externalPreviewScale,
                (p.Y - _externalPreviewCenterY) * _externalPreviewScale);
            var markerTransform = new Transform3DGroup();
            markerTransform.Children.Add(new RotateTransform3D(
                new AxisAngleRotation3D(new Vector3D(1, 0, 0), p.A ?? 0)));
            markerTransform.Children.Add(new TranslateTransform3D(marker.X, marker.Y, marker.Z));
            _toolPositionVisual.Transform = markerTransform;
        }
        EmbeddedGCodePreview.SyncToFrame(frame.OperationId, frame.SegmentIndex);
        if (_externalProgram is not null)
        {
            var sourceLine = _externalProgram.Lines.FirstOrDefault(line => line.LineNumber == frame.SegmentIndex);
            if (sourceLine is not null)
            {
                _syncingExternalLine = true;
                ExternalGCodeLines.SelectedItem = sourceLine;
                ExternalGCodeLines.ScrollIntoView(sourceLine);
                _syncingExternalLine = false;
            }
            var externalMove = _externalProgram.Moves.FirstOrDefault(move => move.SourceLine == frame.SegmentIndex);
            var feedText = externalMove is { FeedRate: > 0 } ? $"F {externalMove.FeedRate * FeedOverrideSlider.Value / 100:0.###} mm/min" : "F —";
            var spindleText = externalMove?.SpindleRpm is double rpm ? $"S {rpm * SpindleOverrideSlider.Value / 100:0} rpm" : "S —";
            if (externalMove is not null) { _simulatedSpindleOn = externalMove.SpindleOn; UpdateSpindleFeedUi(); }
            SimCoordinateText.Text = _arabic
                ? $"سطر {frame.SegmentIndex} | X {p.X:0.###}  Y {p.Y:0.###}  Z {p.Z:0.###}  A {(p.A ?? 0):0.###}° | {feedText} | {spindleText} | {_simulationFrameIndex + 1}/{simulation.Frames.Count}"
                : $"X {p.X:0.###}   Y {p.Y:0.###}   Z {p.Z:0.###}   A {(p.A ?? 0):0.###}°   |   {feedText}   |   {spindleText}   |   N{frame.SegmentIndex}   |   {_simulationFrameIndex + 1}/{simulation.Frames.Count}";
        }
        else
            SimCoordinateText.Text = $"X {p.X:0.###}   Y {p.Y:0.###}   Z {p.Z:0.###}   A {(p.A.HasValue ? p.A.Value.ToString("0.###", CultureInfo.InvariantCulture) : "—")}   |   {_simulationFrameIndex + 1}/{simulation.Frames.Count}";
        SimBackButton.IsEnabled = _externalProgram is null && _simulationFrameIndex > 0;
        SimForwardButton.IsEnabled = _externalProgram is null && _simulationFrameIndex < simulation.Frames.Count - 1;
        if (_simulationFrameIndex >= simulation.Frames.Count - 1)
        {
            _simulationTimer.Stop();
            SimPlayButton.Content = _arabic ? "تشغيل" : "PLAY";
        }
    }

    private ProjectDocument CreateProjectWorkingCopy(ProjectDocument source) =>
        JsonSerializer.Deserialize<ProjectDocument>(JsonSerializer.Serialize(source))
        ?? throw new InvalidOperationException("Could not create a safe project editing copy.");

    private void CamSetupButton_Click(object sender, RoutedEventArgs e)
    {
        if (_activeProject is null)
        {
            OpenDrawingWorkspace();
            SetStatus(_arabic ? "أنشئ مشروعاً أو افتح ملف .jcnc أولاً." : "Create or open a .jcnc project first.");
            return;
        }

        try
        {
            _camWorkingCopy = CreateProjectWorkingCopy(_activeProject);
            EmbeddedCamSetup.BindProject(_camWorkingCopy, _arabic);
            ProcessTabs.SelectedItem = CamTab;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
        {
            SetStatus((_arabic ? "تعذر فتح إعداد CAM: " : "CAM setup unavailable: ") + ex.Message);
        }
    }

    private void EmbeddedCamSetup_SaveRequested()
    {
        if (_activeProject is null || _camWorkingCopy is null) return;
        _activeProject.Stock = _camWorkingCopy.Stock;
        _activeProject.Cam = _camWorkingCopy.Cam;
        _activeProject.Tools = _camWorkingCopy.Tools;
        _activeProject.Operations = _camWorkingCopy.Operations;
        EmbeddedCadWorkspace.NotifyExternalProjectChanged();
        _camWorkingCopy = CreateProjectWorkingCopy(_activeProject);
        EmbeddedCamSetup.BindProject(_camWorkingCopy, _arabic);
        SetStatus(_arabic ? "حُفظت إعدادات CAM في المشروع. احفظ ملف .jcnc لحفظها دائماً." :
            "CAM setup saved to the active project. Save the .jcnc file to persist it.");
    }

    private void EmbeddedCamSetup_CancelRequested()
    {
        if (_activeProject is null) return;
        _camWorkingCopy = CreateProjectWorkingCopy(_activeProject);
        EmbeddedCamSetup.BindProject(_camWorkingCopy, _arabic);
        SetStatus(_arabic ? "أُلغيت تعديلات CAM غير المحفوظة." : "Uncommitted CAM edits were discarded.");
    }

    private static GCodeGenerationOptions BuildGCodeOptions(ProjectDocument project) => new()
    {
        UseInches = string.Equals(project.Units, "inch", StringComparison.OrdinalIgnoreCase),
        EnableA = false,
        ExplicitAAngleDegrees = null,
        WorkCoordinateSystem = "G54",
        EnableArcs = true,
        SafeZ = null,
        ProgramName = "JANDALI"
    };

    private void SelectSimulationMove(Guid? operationId, int? segmentIndex)
    {
        if (_activeSimulation is null || !segmentIndex.HasValue) return;
        for (var i = 0; i < _activeSimulation.Frames.Count; i++)
        {
            var frame = _activeSimulation.Frames[i];
            if (frame.OperationId == operationId && frame.SegmentIndex == segmentIndex.Value)
            {
                SetSimulationFrame(i);
                return;
            }
        }
    }

    private void GCodePreviewButton_Click(object sender, RoutedEventArgs e)
    {
        if (_activeProject is null || _lastToolpaths is null || _lastVerification is null)
        {
            SetStatus(_arabic ? "ولّد المسارات وشغّل التحقق من مساحة الرسم أولاً." :
                "Generate and verify toolpaths in the drawing workspace first.");
            OpenDrawingWorkspace();
            return;
        }

        if (_lastVerification.Verification.HasErrors)
        {
            SetStatus(_arabic ? "تم منع معاينة G-code بسبب أخطاء التحقق." :
                "G-code preview is blocked because simulation reported errors.");
            return;
        }

        EmbeddedGCodePreview.BindProgram(_activeProject, _lastToolpaths, _lastVerification,
            BuildGCodeOptions(_activeProject), _arabic, SelectSimulationMove);
        ProcessTabs.SelectedItem = GCodeTab;
    }

    private void EStopButton_Click(object sender, RoutedEventArgs e)
    {
        _ = _machineSimulation?.Stop() ?? _programExecution.Stop();
        _simulationTimer.Stop();
        SimPlayButton.Content = _arabic ? "تشغيل" : "PLAY";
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
        _settings.Simulation.JogStepMm = string.Equals(_settings.Machine.Units, "inch", StringComparison.OrdinalIgnoreCase)
            ? LengthUnitConverter.Convert(JogStep, LengthUnit.Inch, LengthUnit.Millimeter)
            : JogStep;
        _settings.Simulation.JogStepDegrees = RotaryJogStep;
        if (MpgAxisCombo.SelectedItem is not ComboBoxItem mpgAxisItem ||
            !int.TryParse(MpgDetentsBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var mpgDetents) ||
            mpgDetents is < 1 or > 1000 ||
            MpgStepCombo.SelectedItem is not ComboBoxItem mpgStepItem ||
            !double.TryParse(mpgStepItem.Content?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var mpgIncrement))
        {
            SetStatus(_arabic ? "إعدادات MPG غير صالحة؛ أدخل 1 إلى 1000 نقرة وقيمة خطوة صحيحة." :
                "MPG preferences are invalid; enter 1–1000 detents and a supported increment.");
            return;
        }
        _settings.Simulation.MpgAxis = mpgAxisItem.Content?.ToString() ?? "X";
        _settings.Simulation.MpgDetents = mpgDetents;
        if (_settings.Simulation.MpgAxis == "A")
            _settings.Simulation.MpgRotaryIncrementDegrees = mpgIncrement;
        else
            _settings.Simulation.MpgLinearIncrementMm = mpgIncrement;
        _settings.Simulation.ContinuousJogEnabled = ContinuousJogCheckBox.IsChecked == true;
        _settings.Machine.ActiveAxes = MachineAxisMode.GetActiveAxes(_settings.MachineSetup.AxisMode).ToList();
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

    private void JogStepCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsInitialized)
            return;

        _settings.Simulation.JogStepMm = string.Equals(_settings.Machine.Units, "inch", StringComparison.OrdinalIgnoreCase)
            ? LengthUnitConverter.Convert(JogStep, LengthUnit.Inch, LengthUnit.Millimeter)
            : JogStep;
        UpdateSimulationReadout();
    }

    private void RotaryJogStepCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsInitialized)
            return;

        _settings.Simulation.JogStepDegrees = RotaryJogStep;
        UpdateSimulationReadout();
    }

    private void MotionPlannerSettings_Click(object sender, RoutedEventArgs e)
    {
        _settings.MotionPlanner ??= new MotionPlannerSettings();
        var dialog = new global::JandaliCnc4Axis.Application.MotionPlannerSettingsWindow.MotionPlannerSettingsWindow(
            _settings.MotionPlanner, _arabic) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.UpdatedSettings is null) return;
        _settings.MotionPlanner = dialog.UpdatedSettings;
        RebuildManualMotionServices();
        SaveSettingsButton_Click(this, new RoutedEventArgs());
        SetStatus(_arabic
            ? "تم تحديث إعدادات مخطط الحركة. لا تُستخدم إلا في المحاكاة."
            : "Motion planner settings updated. They are used for simulation only.");
    }

    private MotionPlannerOptions CreateMotionPlannerOptions()
    {
        var settings = _settings.MotionPlanner ?? new MotionPlannerSettings();
        static AxisKinematicLimits Convert(AxisMotionLimitSettings axis) =>
            new(axis.MaximumVelocity, axis.MaximumAcceleration, axis.MaximumJerk, axis.Minimum, axis.Maximum);
        return new MotionPlannerOptions
        {
            AxisLimits = new Dictionary<MotionAxis, AxisKinematicLimits>
            {
                [MotionAxis.X] = Convert(settings.X),
                [MotionAxis.Y] = Convert(settings.Y),
                [MotionAxis.Z] = Convert(settings.Z),
                [MotionAxis.A] = Convert(settings.A)
            },
            FourAxisEnabled = settings.FourAxisEnabled &&
                MachineAxisMode.IsFourAxis(_settings.MachineSetup.AxisMode),
            AAxisEnabled = settings.AAxisEnabled,
            RotaryRadiusMm = settings.RotaryRadiusMm,
            CurveType = string.Equals(settings.CurveType, "SCurve", StringComparison.OrdinalIgnoreCase)
                ? MotionCurveType.SCurve : MotionCurveType.Trapezoidal,
            JunctionDeviationMm = settings.JunctionDeviationMm,
            SamplePeriodSeconds = settings.SamplePeriodSeconds,
            SingleBlock = SingleBlockCheckBox.IsChecked == true,
            OptionalStopEnabled = OptionalStopCheckBox.IsChecked == true,
            PathControlBySourceLine = _externalPathControlBySourceLine
        };
    }

    private void LanguageButton_Click(object sender, RoutedEventArgs e)
    {
        _arabic = !_arabic;
        ApplyLanguage();
    }

    private void SelectControllerBoard_Click(object sender, RoutedEventArgs e)
    {
        var selector = new global::JandaliCnc4Axis.Application.BoardSelectorWindow.BoardSelectorWindow(_arabic) { Owner = this };
        if (selector.ShowDialog() != true || string.IsNullOrWhiteSpace(selector.SelectedProfileFile))
            return;

        var selectedIndex = _boards.FindIndex(board =>
            string.Equals(board.FileName, selector.SelectedProfileFile, StringComparison.OrdinalIgnoreCase));
        if (selectedIndex < 0)
        {
            LoadBoardProfiles();
            RefreshBoardList();
            selectedIndex = _boards.FindIndex(board =>
                string.Equals(board.FileName, selector.SelectedProfileFile, StringComparison.OrdinalIgnoreCase));
        }
        if (selectedIndex < 0)
        {
            SetStatus(_arabic ? "تعذر تحميل ملف اللوحة المختارة." : "The selected board profile could not be loaded.");
            return;
        }

        BoardCombo.SelectedIndex = selectedIndex;
        _settings.Controller.SelectedProfile = selector.SelectedProfileFile;
        LoadSelectedBoardProfile();
        SetStatus(_arabic
            ? "تم تحميل ملف اللوحة للمرجعية والمحاكاة فقط. لم يتم تفعيل أي مخرج عتادي."
            : "Board profile loaded for reference and simulation only. No hardware output was enabled.");
        SaveSettingsButton_Click(SaveSettingsButton, new RoutedEventArgs());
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

        var axes = string.Join(", ", profile.SupportedAxes);
        BoardStatus.Text = _arabic
            ? $"{profile.ConnectionType} — المحاور: {axes} — {readiness} — محاكاة فقط"
            : $"{profile.ConnectionType} — axes: {axes} — {readiness} — simulation only";
    }

    private void UpdateDro()
    {
        var linearUnit = string.Equals(_settings.Machine.Units, "inch", StringComparison.OrdinalIgnoreCase) ? " in" : " mm";
        XValue.Text = ReadAxis(AxisId.X, linearUnit);
        YValue.Text = ReadAxis(AxisId.Y, linearUnit);
        ZValue.Text = ReadAxis(AxisId.Z, linearUnit);
        AValue.Text = ReadAxis(AxisId.A, "°");
        ApplyAxisModeUi();
    }

    private void UpdateDroFromPosition(ToolpathPosition position)
    {
        var linearUnit = string.Equals(_settings.Machine.Units, "inch", StringComparison.OrdinalIgnoreCase) ? " in" : " mm";
        var x = position.X;
        var y = position.Y;
        var z = position.Z;
        if (string.Equals(_settings.Machine.Units, "inch", StringComparison.OrdinalIgnoreCase))
        {
            x = LengthUnitConverter.Convert(x, LengthUnit.Millimeter, LengthUnit.Inch);
            y = LengthUnitConverter.Convert(y, LengthUnit.Millimeter, LengthUnit.Inch);
            z = LengthUnitConverter.Convert(z, LengthUnit.Millimeter, LengthUnit.Inch);
        }
        XValue.Text = x.ToString("F3", CultureInfo.InvariantCulture) + linearUnit;
        YValue.Text = y.ToString("F3", CultureInfo.InvariantCulture) + linearUnit;
        ZValue.Text = z.ToString("F3", CultureInfo.InvariantCulture) + linearUnit;
        AValue.Text = (position.A ?? 0d).ToString("F3", CultureInfo.InvariantCulture) + "°";
        ApplyAxisModeUi();
    }

    private string ReadAxis(AxisId axis, string suffix) =>
        _machineState.Axes.TryGetValue(axis, out var state)
            ? state.Position.ToString("F3", CultureInfo.InvariantCulture) + suffix
            : "—";

    private void UpdateSimulationReadout()
    {
        var linearUnit = string.Equals(_settings.Machine.Units, "inch", StringComparison.OrdinalIgnoreCase)
            ? "inch" : "mm";
        JogStepLabel.Text = _arabic
            ? $"خطوة المحاور الخطية ({(linearUnit == "inch" ? "إنش" : "مم")})"
            : $"Linear jog step ({linearUnit})";
        RotaryJogStepLabel.Text = _arabic ? "خطوة المحور A (درجات)" : "A-axis jog step (degrees)";
        var rotaryText = MachineAxisMode.IsFourAxis(_settings.MachineSetup.AxisMode)
            ? (_arabic ? $" | A: {RotaryJogStep:F3}°" : $" | A: {RotaryJogStep:F3}°")
            : string.Empty;
        SimulationReadout.Text = _arabic
            ? $"خطي: {JogStep:F3} {(linearUnit == "inch" ? "إنش" : "مم")}{rotaryText} | محاكاة فقط"
            : $"Linear: {JogStep:F3} {linearUnit}{rotaryText} | simulation only";
    }

    private void SetStatus(string message) => StatusText.Text = message;

    private void ApplyLanguage()
    {
        FlowDirection = _arabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        LanguageButton.Content = _arabic ? "English" : "العربية";
        MachineSetupButton.Content = _arabic ? "إزاحات العمل / الأدوات" : "Work offsets / tools";
        MotionPlannerSettingsButton.Content = _arabic ? "إعدادات مخطط الحركة" : "Motion planner";
        MachineConfigurationButton.Content = _arabic ? "إعداد الماكينة و I/O" : "Machine I/O";
        UpdateAxisModeButtonText();
        Title = _arabic ? "جندالي CNC أربعة محاور" : "JANDALI CNC 4 AXIS";
        AppTitle.Text = Title;
        ModeLabel.Text = _arabic ? "محاكاة فقط — الحركة العتادية معطلة" : "SIMULATION ONLY — HARDWARE MOTION DISABLED";
        BoardLabel.Text = _arabic ? "ملف لوحة التحكم" : "BOARD PROFILE";
        SelectBoardButton.Content = _arabic ? "اختيار لوحة التحكم" : "Select Controller Board";
        DrawingButton.Content = _arabic ? "أدوات CAD/CAM" : "Wizards / CAD-CAM";
        CommandViewportHeading.Text = _arabic ? "نافذة أوامر الماكينة / مساحة عمل دون اتصال" : "COMMAND VIEWPORT / Offline workspace";
        ProcessProgramHeading.Text = _arabic ? "العمليات والبرنامج" : "PROCESS & PROGRAM";
        EStopButton.Content = _arabic ? "إيقاف طارئ" : "E-STOP";
        DroHeading.Text = _arabic ? "قراءة الإحداثيات الرقمية" : "DIGITAL READOUT";
        ControlHeading.Text = _arabic ? "لوحة التحريك" : "JOG CONTROL";
        SimulationModeTab.Header = _arabic ? "التحكم بالماكينة" : "MACHINE CONTROL";
        MdiTab.Header = _arabic ? "MDI / يدوي" : "MDI / MANUAL";
        MdiHeading.Text = _arabic ? "إدخال أوامر G-code يدوياً — محاكاة فقط" : "MANUAL DATA INPUT — SIMULATION ONLY";
        MdiSubmitButton.Content = _arabic ? "تنفيذ السطر" : "EXECUTE BLOCK";
        MdiStopButton.Content = _arabic ? "إيقاف" : "STOP";
        MdiCommandBox.ToolTip = _arabic ? "أدخل سطراً واحداً مثل G1 X10 F300" : "One G-code block only, e.g. G1 X10 F300";
        MpgHeading.Text = _arabic ? "عجلة MPG افتراضية" : "SIMULATED MPG HANDWHEEL";
        MpgAxisLabel.Text = _arabic ? "المحور" : "Axis";
        MpgStepLabel.Text = _arabic ? "قيمة النقرة (مم / درجة)" : "Increment (mm / deg)";
        MpgDetentsLabel.Text = _arabic ? "عدد النقرات" : "Detents";
        MpgDeadmanCheckBox.Content = _arabic ? "تفعيل مفتاح الأمان" : "Deadman enabled";
        MpgApplyButton.Content = _arabic ? "تنفيذ MPG" : "APPLY MPG";
        MpgNoteText.Text = _arabic ? "نقرات افتراضية فقط — لا يوجد مشفر أو جهاز عتادي متصل." :
            "Virtual detents only — no encoder or hardware input is connected.";
        ContinuousJogCheckBox.Content = _arabic ? "التحريك بالضغط المستمر (مقاطع مخططة)" : "Hold to Jog (planned segments)";
        MdiStatusText.Text = _arabic ? "جاهز — محاكاة فقط. الحركة العتادية معطلة." :
            "MDI ready — simulation only. Hardware motion is disabled.";
        MdiModalStateText.Text = _arabic ? "الحالة النمطية: G21 | G90 | G17 | G54" :
            "Modal state: G21 | G90 | G17 | G54";
        WizardsTab.Header = _arabic ? "أدوات CAD/CAM" : "WIZARDS / CAD-CAM";
        XCoordinateCaption.Text = YCoordinateCaption.Text = ZCoordinateCaption.Text =
            _arabic ? "إحداثيات المحاكاة / صفر العمل غير منفصل" : "SIMULATED POSITION / NO SEPARATE WORK OFFSET";
        ACoordinateCaption.Text = _arabic ? "محور دوار مفهرس / محاكاة" : "INDEXED ROTARY / SIM";
        ZeroXButton.Content = _arabic ? "تصفير X" : "ZERO X";
        ZeroYButton.Content = _arabic ? "تصفير Y" : "ZERO Y";
        ZeroZButton.Content = _arabic ? "تصفير Z" : "ZERO Z";
        ZeroAButton.Content = _arabic ? "تصفير A" : "ZERO A";
        ZeroButton.Content = _arabic ? "تصفير جميع المحاور — محاكاة" : "ZERO ALL — SIMULATION";
        JogStepLabel.Text = _arabic ? "خطوة المحاور الخطية" : "Linear step";
        RotaryJogStepLabel.Text = _arabic ? "خطوة محور A (درجة)" : "A step (degrees)";
        ResetEStopButton.Content = _arabic ? "إعادة ضبط الطوارئ (محاكاة)" : "Reset E-STOP (simulation)";
        SaveSettingsButton.Content = _arabic ? "حفظ الإعدادات" : "Save settings";
        OpenSimulationWorkflowButton.Content = _arabic ? "فتح أدوات CAD/CAM" : "OPEN WIZARDS / CAD-CAM";
        LoadExternalGCodeButton.Content = _arabic ? "تحميل G-code خارجي" : "LOAD EXTERNAL G-CODE";
        MachineControlTitleText.Text = _arabic ? "التحكم بالماكينة / برنامج G-code خارجي" : "MACHINE CONTROL / EXTERNAL G-CODE";
        ExternalGCodeLinesHeading.Text = _arabic ? "أسطر برنامج G-code" : "G-CODE SOURCE LINES";
        ExternalGCodeFileText.Text = _externalProgram?.SourceName ?? (_arabic ? "لم يتم تحميل برنامج خارجي" : "No external program loaded");
        SpindleFeedHeading.Text = _arabic ? "المغزل وسرعة التغذية — محاكاة فقط" : "SPINDLE / FEED OVERRIDE — SIMULATION";
        SpindleStartButton.Content = _arabic ? "تشغيل M3 (محاكاة)" : "M3 / START (SIM)";
        SpindleStopButton.Content = _arabic ? "إيقاف M5 (محاكاة)" : "M5 / STOP (SIM)";
        UpdateSpindleFeedUi();
        SimPlayButton.Content = _arabic ? "تشغيل" : "CYCLE START";
        SimPauseButton.Content = _arabic ? "إيقاف مؤقت" : "PAUSE";
        SimStopButton.Content = _arabic ? "إيقاف" : "STOP";
        SimResetButton.Content = _arabic ? "إعادة ضبط" : "RESET";
        SingleBlockCheckBox.Content = _arabic ? "تنفيذ سطر واحد" : "SINGLE BLOCK";
        OptionalStopCheckBox.Content = _arabic ? "توقف اختياري M1" : "OPTIONAL STOP M1";
        SimBackButton.Content = _arabic ? "خطوة للخلف" : "STEP −";
        SimForwardButton.Content = _arabic ? "خطوة للأمام" : "STEP +";
        SimVerificationExpander.Header = _arabic ? "تحقق متقدم من حدود المحاور وحامل الأداة" : "ADVANCED TRAVEL / HOLDER VERIFICATION";
        SimTravelLimitsHintText.Text = _arabic ? "حدود حركة الآلة اختيارية — اترك الحقلين فارغين لتجاوز حد ذلك المحور." : "Optional machine travel limits — leave both fields blank to skip that axis limit.";
        SimXLabel.Text = _arabic ? "حدود X" : "X min/max";
        SimYLabel.Text = _arabic ? "حدود Y" : "Y min/max";
        SimZLabel.Text = _arabic ? "حدود Z" : "Z min/max";
        SimALabel.Text = _arabic ? "حدود A بالدرجات" : "A min/max °";
        SimHolderHintText.Text = _arabic ? "أبعاد الحامل اختيارية؛ أدخل القياسات الفعلية فقط." : "Optional holder geometry; enter measured values only.";
        SimHolderDiameterLabel.Text = _arabic ? "قطر الحامل" : "Holder Ø";
        SimHolderLengthLabel.Text = _arabic ? "الطول" : "Length";
        SimToolStickoutLabel.Text = _arabic ? "بروز الأداة" : "Stickout";
        SimRapidRateLabel.Text = _arabic ? "سرعة الحركة السريعة المقاسة" : "Measured rapid mm/min";
        SimVerifyButton.Content = _arabic ? "تحقق" : "VERIFY";
        SimulationNoteText.Text = _arabic ? "شغّل المسارات وتقدم بينها هنا بعد نجاح التحقق. هذه معاينة برمجية فقط ولا تحرّك الماكينة." :
            "Play and scrub verified toolpath frames here. This is a software preview only and never moves the machine.";
        Viewport3DNoteText.Text = _arabic ? "معاينة الخامة ومسارات الأداة المتحققة — ليست مقياساً للآلة ولا شهادة أمان." :
            "Project stock and verified toolpath overlay — not machine-scale or a safety certification.";
        CamTab.Header = _arabic ? "إعداد CAM" : "CAM";
        ReloadCamButton.Content = _arabic ? "إعادة تحميل CAM من المشروع (إلغاء التعديلات)" : "RELOAD CAM FROM PROJECT (DISCARD UNSAVED EDITS)";
        EmbeddedCamSetup.SetLanguage(_arabic);
        GCodeTab.Header = _arabic ? "برنامج G-code" : "G-CODE";
        OpenGCodeButton.Content = _arabic ? "تحديث معاينة G-code المتحقق منها" : "REFRESH VERIFIED G-CODE PREVIEW";
        EmbeddedGCodePreview.SetLanguage(_arabic);
        StatusHeading.Text = _arabic ? "الحالة" : "STATUS";
        SafetyNote.Text = _arabic ? "لا يوجد اتصال عتادي أو إرسال نبضات للمحركات في هذه النسخة." :
            "No hardware connection or motor pulses are possible in this build.";
        FooterText.Text = _arabic ? "جندالي CNC أربعة محاور | محاكاة فقط" : "JANDALI CNC 4 AXIS | Simulation only";
        UpdateSimulationReadout();
        RefreshBoardList();
    }
}