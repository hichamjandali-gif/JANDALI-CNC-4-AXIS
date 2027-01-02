using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Xml.Linq;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class IndustrialUiContractTests
{
    private static XDocument Load(string file)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resource = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith("UiContract." + file, StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Missing embedded UI contract resource: {file}");
        return XDocument.Load(stream);
    }

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    [Fact]
    public void IndustrialThemeDefinesRequiredHighContrastPalette()
    {
        var document = Load("App.xaml");
        var expected = new Dictionary<string, string>
        {
            ["CarbonColor"] = "#0B0F19",
            ["GraphiteColor"] = "#151C2C",
            ["CyanColor"] = "#06B6D4",
            ["AmberColor"] = "#F59E0B",
            ["EmeraldColor"] = "#10B981",
            ["CrimsonColor"] = "#DC2626"
        };
        var resources = document.Descendants().Where(element => element.Attribute(Xaml + "Key") is not null)
            .ToDictionary(element => (string)element.Attribute(Xaml + "Key")!,
                element => element.Name.LocalName == "Color" ? element.Value.Trim() : (string?)element.Attribute("Color") ?? string.Empty);
        foreach (var item in expected)
            Assert.Equal(item.Value, resources[item.Key]);
    }

    [Fact]
    public void ButtonTemplateDefinesHoverPressedAndDisabledStates()
    {
        var document = Load("App.xaml");
        var template = document.Descendants().FirstOrDefault(element =>
            element.Name.LocalName == "ControlTemplate" &&
            (string?)element.Attribute("TargetType") == "{x:Type Button}");
        Assert.NotNull(template);
        var properties = template!.Descendants().Where(element => element.Name.LocalName == "Trigger")
            .Select(element => (string?)element.Attribute("Property")).ToArray();
        Assert.Contains("IsMouseOver", properties);
        Assert.Contains("IsPressed", properties);
        Assert.Contains("IsEnabled", properties);
    }

    [Fact]
    public void ComboBoxesUseDarkChromeAndReadableItemsAndTextBoxesUseDarkInputColors()
    {
        var document = Load("App.xaml");
        var combo = document.Descendants().Single(element =>
            element.Name.LocalName == "Style" && (string?)element.Attribute("TargetType") == "{x:Type ComboBox}");
        Assert.Contains(combo.Descendants(), element => element.Name.LocalName == "ControlTemplate");
        Assert.Contains(combo.Descendants(), element => element.Name.LocalName == "Popup");
        Assert.Contains(combo.Descendants(), element => element.Name.LocalName == "Border" &&
            (string?)element.Attribute("Background") == "#151C2C");
        var item = document.Descendants().Single(element =>
            element.Name.LocalName == "Style" && (string?)element.Attribute("TargetType") == "{x:Type ComboBoxItem}");
        Assert.Contains(item.Descendants(), element => element.Name.LocalName == "ControlTemplate");
        Assert.Contains(item.Descendants(), element => element.Name.LocalName == "Setter" &&
            (string?)element.Attribute("Property") == "Foreground" &&
            (string?)element.Attribute("Value") == "#F8FAFC");
        var textBox = document.Descendants().Single(element =>
            element.Name.LocalName == "Style" && (string?)element.Attribute("TargetType") == "{x:Type TextBox}");
        Assert.Contains(textBox.Descendants(), element => element.Name.LocalName == "Setter" &&
            (string?)element.Attribute("Property") == "CaretBrush");
        Assert.Contains(textBox.Descendants(), element => element.Name.LocalName == "Setter" &&
            (string?)element.Attribute("Property") == "SelectionBrush");
    }

    [Fact]
    public void MainCommandCenterMakesMachineControlPrimaryWithGCodeAnd3D()
    {
        var document = Load("MainWindow.xaml");
        var names = document.Descendants().Select(element => (string?)element.Attribute(Xaml + "Name"))
            .Where(name => name is not null).ToHashSet(StringComparer.Ordinal);
        Assert.Contains("ViewportModes", names);
        Assert.Contains("SimulationModeTab", names);
        Assert.Contains("WizardsTab", names);
        Assert.Contains("EmbeddedCadWorkspace", names);
        Assert.Contains("LoadExternalGCodeButton", names);
        Assert.Contains("MachineSetupButton", names);
        Assert.Contains("AxisModeButton", names);
        Assert.Contains("AxisADroPanel", names);
        Assert.Contains("APlusJogButton", names);
        Assert.Contains("ExternalGCodeLines", names);
        Assert.Contains("MachineViewport", names);
        Assert.Contains("SelectedIndex=\"0\"", document.ToString());
        Assert.Contains("AxisZero_Click", document.ToString());
        Assert.Contains("Viewport3D_MouseWheel", document.ToString());
    }

    [Fact]
    public void GCodePlaybackKeepsViewportAndLiveDroContract()
    {
        var document = Load("MainWindow.xaml");
        var list = document.Descendants().Single(element => (string?)element.Attribute(Xaml + "Name") == "ExternalGCodeLines");
        Assert.Equal("130", (string?)list.Attribute("Height"));
        Assert.Equal("LeftToRight", (string?)list.Attribute("FlowDirection"));
        Assert.Contains("SimPauseButton", document.Descendants().Attributes(Xaml + "Name").Select(attribute => attribute.Value));
        var source = ReadMainWindowCode();
        Assert.Contains("UpdateDroFromPosition(p);", source);
        Assert.Contains("SimStop_Click", source);
        Assert.Contains("SimReset_Click", source);
        Assert.Contains("External path:", source);
        Assert.Contains("SystemParameters.WorkArea", source);
        Assert.Contains("SimPause_Click", source);
    }

    [Fact]
    public void MainMachineScreenIsFixedAndFitsViewportAbovePlaybackAndGCode()
    {
        var document = Load("MainWindow.xaml");
        Assert.Equal("Grid", document.Root!.Elements().First().Name.LocalName);
        var list = document.Descendants().Single(element => (string?)element.Attribute(Xaml + "Name") == "ExternalGCodeLines");
        Assert.Equal("130", (string?)list.Attribute("Height"));
        var viewport = document.Descendants().Single(element => (string?)element.Attribute(Xaml + "Name") == "MachineViewport");
        Assert.Equal("1", (string?)viewport.Parent!.Attribute("Grid.Row"));
        var play = document.Descendants().Single(element => (string?)element.Attribute(Xaml + "Name") == "SimPlayButton");
        Assert.Equal("2", (string?)play.Parent!.Attribute("Grid.Row"));
        var emergencyStop = document.Descendants().Single(element => (string?)element.Attribute(Xaml + "Name") == "EStopButton");
        Assert.Equal("2", (string?)emergencyStop.Parent!.Attribute("Grid.Row"));
        var gcodePanel = list.Parent!.Parent!;
        Assert.Equal("6", (string?)gcodePanel.Attribute("Grid.Row"));
        Assert.DoesNotContain(document.Descendants().Where(element => element.Name.LocalName == "ScrollViewer"),
            element => element.Parent == document.Root);
        Assert.Contains(document.Descendants().Attributes(Xaml + "Name").Select(attribute => attribute.Value), name => name == "SpindleTab");
    }

    [Fact]
    public void MainCommandCenterSupportsArabicRtlEnglishLtrAndModeSwitching()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resource = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith("UiContract.MainWindow.xaml.cs", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(resource)!;
        using var reader = new StreamReader(stream);
        var source = reader.ReadToEnd();
        Assert.Contains("FlowDirection = _arabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;", source);
        Assert.Contains("WizardsTab.Header", source);
        Assert.Contains("SimulationModeTab.Header", source);
        Assert.Contains("ViewportModes_SelectionChanged", source);
        Assert.Contains("AxisModeButton_Click", source);
        Assert.Contains("MachineSetup_Click", source);
    }

    [Fact]
    public void ExternalGCodeIsLoadedInThePrimaryMachineControlScreenAndWizardsAreOptional()
    {
        var document = Load("MainWindow.xaml");
        var machineTab = document.Descendants().Single(element =>
            (string?)element.Attribute(Xaml + "Name") == "SimulationModeTab");
        Assert.Contains(machineTab.Descendants().Select(element => (string?)element.Attribute(Xaml + "Name")),
            name => name == "LoadExternalGCodeButton");
        Assert.Contains(machineTab.Descendants().Select(element => (string?)element.Attribute(Xaml + "Name")),
            name => name == "ExternalGCodeLines");
        Assert.Contains(machineTab.Descendants().Select(element => (string?)element.Attribute(Xaml + "Name")),
            name => name == "MachineViewport");
        var wizardTab = document.Descendants().Single(element =>
            (string?)element.Attribute(Xaml + "Name") == "WizardsTab");
        Assert.Contains(wizardTab.Descendants().Select(element => (string?)element.Attribute(Xaml + "Name")),
            name => name == "EmbeddedCadWorkspace");
        var mainSource = ReadMainWindowCode();
        Assert.Contains("ExternalGCodeParser.Interpret(source", mainSource);
        Assert.Contains("RenderExternalGCodePreview(parsed)", mainSource);
        Assert.Contains("Parser warnings", mainSource);
        Assert.Contains("ExternalGCodeLines_SelectionChanged", mainSource);
    }

    private static string ReadMainWindowCode()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resource = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith("UiContract.MainWindow.xaml.cs", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(resource)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }



    [Fact]
    public void MachineControlExposesExternalFormatsAndSimulationOnlySpindleFeedControls()
    {
        var document = Load("MainWindow.xaml");
        var names = document.Descendants().Attributes(Xaml + "Name").Select(attribute => attribute.Value).ToHashSet();
        Assert.Contains("LoadExternalGCodeButton", names);
        Assert.Contains("FeedOverrideSlider", names);
        Assert.Contains("SpindleOverrideSlider", names);
        Assert.Contains("SpindleStartButton", names);
        Assert.Contains("SpindleStopButton", names);
        var source = ReadMainWindowCode();
        Assert.Contains("*.nc;*.tap;*.gcode;*.ngc;*.cnc;*.txt", source);
        Assert.Contains("SpindleStartSimulation_Click", source);
        Assert.Contains("no hardware command was sent", source);
    }

    [Fact]
    public void CommandCenterKeepsExplicitSimulationOnlyWarningAndLegacyWorkspaces()
    {
        var main = Load("MainWindow.xaml").ToString();
        Assert.Contains("SIMULATION ONLY", main);
        Assert.Contains("HARDWARE MOTION DISABLED", main);
        Assert.Contains("No controller transport", Load("GCodePreviewControl.xaml").ToString());
        foreach (var file in new[] { "DrawingWindow.xaml", "ToolpathSimulationWindow.xaml",
                     "GCodePreviewWindow.xaml", "CamSetupWindow.xaml" })
        {
            var legacy = Load(file).Root;
            Assert.NotNull(legacy);
            Assert.Equal("Window", legacy!.Name.LocalName);
        }
    }
    [Fact]
    public void DrawingWorkspacePublishesProjectChangesToTheCommandCenterStockPreview()
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var drawingStream = assembly.GetManifestResourceStream(
            assembly.GetManifestResourceNames().Single(name => name.EndsWith("UiContract.DrawingWorkspaceControl.xaml.cs", StringComparison.Ordinal)))
            ?? throw new InvalidOperationException("Missing drawing code-behind fixture.");
        using var drawingReader = new StreamReader(drawingStream);
        var drawing = drawingReader.ReadToEnd();
        var main = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith("UiContract.MainWindow.xaml.cs", StringComparison.Ordinal));
        using var mainStream = assembly.GetManifestResourceStream(main)!;
        using var mainReader = new StreamReader(mainStream);
        var mainSource = mainReader.ReadToEnd();
        Assert.Contains("public event Action<ProjectDocument>? ProjectChanged;", drawing);
        Assert.Contains("public ProjectDocument CurrentProject => _project;", drawing);
        Assert.Contains("PublishProjectChanged();", drawing);
        Assert.Contains("EmbeddedCadWorkspace.ProjectChanged += UpdateProjectPreview;", mainSource);
        Assert.Contains("private void UpdateProjectPreview(ProjectDocument project)", mainSource);
        Assert.Contains("stock?.Length", mainSource);
        Assert.Contains("stock.Width", mainSource);
        Assert.Contains("stock.Height", mainSource);
        Assert.Contains("Project stock:", mainSource);
    }


    [Fact]
    public void GeneratedToolpathsReachTheCommandCenterOnlyAfterSimulationAndErrorsBlockTheOverlay()
    {
        var assembly = Assembly.GetExecutingAssembly();
        string Read(string suffix)
        {
            var resource = assembly.GetManifestResourceNames()
                .Single(name => name.EndsWith("UiContract." + suffix, StringComparison.Ordinal));
            using var stream = assembly.GetManifestResourceStream(resource)!;
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }

        var drawing = Read("DrawingWorkspaceControl.xaml.cs");
        var main = Read("MainWindow.xaml.cs");
        Assert.Contains("ToolpathsGenerated?.Invoke(_project, generated.Toolpaths, verification);", drawing);
        Assert.Contains("ToolpathSimulator.Simulate(_project, generated.Toolpaths)", drawing);
        Assert.Contains("EmbeddedCadWorkspace.ToolpathsGenerated += UpdateToolpathPreview;", main);
        Assert.Contains("private void UpdateToolpathPreview(", main);
        Assert.Contains("verification.Verification.HasErrors", main);
        Assert.Contains("ToolpathMoveKind.Rapid or ToolpathMoveKind.Retract", main);
        Assert.Contains("ToolpathMoveKind.LeadIn or ToolpathMoveKind.LeadOut", main);
    }


    [Fact]
    public void CommandCenterCamAndGCodePanelsUseTheActiveProjectAndVerifiedToolpaths()
    {
        var assembly = Assembly.GetExecutingAssembly();
        string Read(string suffix)
        {
            var resource = assembly.GetManifestResourceNames()
                .Single(name => name.EndsWith("UiContract." + suffix, StringComparison.Ordinal));
            using var stream = assembly.GetManifestResourceStream(resource)!;
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }

        var xaml = Load("MainWindow.xaml").ToString();
        var main = Read("MainWindow.xaml.cs");
        var drawing = Read("DrawingWorkspaceControl.xaml.cs");
        Assert.Contains("Click=\"CamSetupButton_Click\"", xaml);
        Assert.Contains("Click=\"GCodePreviewButton_Click\"", xaml);
        Assert.Contains("EmbeddedCamSetup.BindProject(_camWorkingCopy, _arabic);", main);
        Assert.Contains("EmbeddedCamSetup.SaveRequested += EmbeddedCamSetup_SaveRequested;", main);
        Assert.Contains("private void EmbeddedCamSetup_SaveRequested()", main);
        Assert.Contains("_activeProject.Operations = _camWorkingCopy.Operations;", main);
        Assert.Contains("EmbeddedCadWorkspace.NotifyExternalProjectChanged();", main);
        Assert.Contains("_lastVerification.Verification.HasErrors", main);
        Assert.Contains("EmbeddedGCodePreview.BindProgram(", main);
        Assert.Contains("EmbeddedGCodePreview.SyncToFrame(frame.OperationId, frame.SegmentIndex);", main);
        Assert.Contains("public void NotifyExternalProjectChanged()", drawing);
    }


    [Fact]
    public void DrawingEditsPublishFreshProjectGeometryAndInvalidateCommandCenterToolpaths()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var drawingResource = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith("UiContract.DrawingWorkspaceControl.xaml.cs", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(drawingResource)!;
        using var reader = new StreamReader(stream);
        var source = reader.ReadToEnd();
        Assert.Contains("_project.Shapes = _document.Shapes.ToList();", source);
        Assert.Contains("PublishProjectChanged();", source);
        Assert.Contains("MarkDirty();", source);
    }


    [Fact]
    public void CommandCenterEmbedsVerifiedToolpathPlaybackControls()
    {
        var document = Load("MainWindow.xaml");
        var names = document.Descendants().Attributes(Xaml + "Name").Select(attribute => attribute.Value).ToArray();
        Assert.Contains("SimPlayButton", names);
        Assert.Contains("SimBackButton", names);
        Assert.Contains("SimForwardButton", names);
        Assert.Contains("SimProgressSlider", names);
        Assert.Contains("SimCoordinateText", names);

        var assembly = Assembly.GetExecutingAssembly();
        var resource = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith("UiContract.MainWindow.xaml.cs", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(resource)!;
        using var reader = new StreamReader(stream);
        var source = reader.ReadToEnd();
        Assert.Contains("PrepareCamExecutionPlayback();", source);
        Assert.Contains("private void PrepareCamExecutionPlayback()", source);
        Assert.Contains("CamExecutionPipeline.Prepare(", source);
        Assert.Contains("private void SetSimulationFrame(int index", source);
        Assert.Contains("var frame = simulation.Frames[_simulationFrameIndex];", source);
    }


    [Fact]
    public void MainCommandCenterHostsTheActualEditableDrawingWorkspace()
    {
        var mainXaml = Load("MainWindow.xaml");
        Assert.Contains(mainXaml.Descendants(), element => element.Name.LocalName == "DrawingWorkspaceControl" &&
            (string?)element.Attribute(Xaml + "Name") == "EmbeddedCadWorkspace");
        var editor = Load("DrawingWorkspaceControl.xaml");
        Assert.Equal("UserControl", editor.Root!.Name.LocalName);

        var assembly = Assembly.GetExecutingAssembly();
        var resource = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith("UiContract.MainWindow.xaml.cs", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(resource)!;
        using var reader = new StreamReader(stream);
        var source = reader.ReadToEnd();
        Assert.Contains("EmbeddedCadWorkspace.EmbeddedMode = true;", source);
        Assert.Contains("EmbeddedCadWorkspace.OpenSimulationWindowOnGenerate = false;", source);
        Assert.Contains("ProcessTabs.SelectedItem = WizardsTab;", source);
    }


    [Fact]
    public void CommandCenterEmbedsTravelAndHolderVerificationOptions()
    {
        var document = Load("MainWindow.xaml");
        var names = document.Descendants().Attributes(Xaml + "Name").Select(attribute => attribute.Value).ToArray();
        foreach (var name in new[] { "SimXMinBox", "SimXMaxBox", "SimYMinBox", "SimYMaxBox", "SimZMinBox", "SimZMaxBox",
                     "SimAMinBox", "SimAMaxBox", "SimHolderDiameterBox", "SimHolderLengthBox", "SimToolStickoutBox",
                     "SimRapidRateBox", "SimVerifyButton", "SimVerificationText", "SimVerificationExpander", "SimTravelLimitsHintText" })
            Assert.Contains(name, names);

        var assembly = Assembly.GetExecutingAssembly();
        var resource = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith("UiContract.MainWindow.xaml.cs", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(resource)!;
        using var reader = new StreamReader(stream);
        var source = reader.ReadToEnd();
        Assert.Contains("ToolpathSimulator.Simulate(project, paths, options)", source);
        Assert.Contains("private static bool TrySimulationLimits", source);
        Assert.Contains("private void UpdateVerificationSummary", source);
        Assert.Contains("result.Verification.HasErrors", source);
        Assert.Contains("SimVerificationExpander.Header = _arabic", source);
        Assert.Contains("Measured rapid mm/min", source);
    }


    [Fact]
    public void CommandCenterEmbedsCAMEditorWithTransactionalSaveAndCancel()
    {
        var mainXaml = Load("MainWindow.xaml");
        Assert.Contains(mainXaml.Descendants(), element => element.Name.LocalName == "CamSetupControl" &&
            (string?)element.Attribute(Xaml + "Name") == "EmbeddedCamSetup");
        var editor = Load("CamSetupControl.xaml");
        Assert.Equal("UserControl", editor.Root!.Name.LocalName);

        var assembly = Assembly.GetExecutingAssembly();
        var resource = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith("UiContract.CamSetupControl.xaml.cs", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(resource)!;
        using var reader = new StreamReader(stream);
        var source = reader.ReadToEnd();
        Assert.Contains("public event Action? SaveRequested;", source);
        Assert.Contains("public event Action? CancelRequested;", source);
        Assert.Contains("SaveRequested?.Invoke();", source);
        Assert.Contains("CancelRequested?.Invoke();", source);
    }


    [Fact]
    public void CommandCenterEmbedsVerifiedGCodePreviewAndExportControl()
    {
        var mainXaml = Load("MainWindow.xaml");
        Assert.Contains(mainXaml.Descendants(), element => element.Name.LocalName == "GCodePreviewControl" &&
            (string?)element.Attribute(Xaml + "Name") == "EmbeddedGCodePreview");
        var editor = Load("GCodePreviewControl.xaml");
        Assert.Equal("UserControl", editor.Root!.Name.LocalName);

        var assembly = Assembly.GetExecutingAssembly();
        var resource = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith("UiContract.GCodePreviewControl.xaml.cs", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(resource)!;
        using var reader = new StreamReader(stream);
        var source = reader.ReadToEnd();
        Assert.Contains("GCodeValidator.Validate(_output.Code, BuildOptions().EnableA)", source);
        Assert.Contains("new SaveFileDialog", source);
        Assert.Contains("Only .nc and .gcode extensions are allowed.", source);
        Assert.Contains("public void SyncToFrame(Guid? operationId, int segmentIndex)", source);
    }


    [Fact]
    public void CommandCenterRendersConnectedCutterAndOptionalHolderSweptVolumes()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resource = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith("UiContract.MainWindow.xaml.cs", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(resource)!;
        using var reader = new StreamReader(stream);
        var source = reader.ReadToEnd();
        Assert.Contains("ToolpathSweptVolumeBuilder.Build(_activeProject, _lastToolpaths, _activeSimulation)", source);
        Assert.Contains("AddSweptCylinderAlongY(cutterMeshes[segment.MoveKind]", source);
        Assert.Contains("AddSweptCylinderAlongY(holderMesh", source);
        Assert.Contains("private static void AddSweptCylinderAlongY", source);
        Assert.Contains("ToolpathMoveKind.Rapid or ToolpathMoveKind.Retract", source);
        Assert.Contains("UpdateToolEnvelope();", source);
    }
    [Fact]
    public void MainCommandCenterAndEmbeddedWorkspacesInstantiateOnStaThread()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var app = new App();
                app.InitializeComponent();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

                var window = new JandaliCnc4Axis.Application.MainWindow.MainWindow();
                Assert.Equal(WindowStartupLocation.CenterScreen, window.WindowStartupLocation);
                Assert.Equal(ResizeMode.CanResize, window.ResizeMode);
                Assert.Equal(WindowStyle.SingleBorderWindow, window.WindowStyle);
                Assert.IsType<Grid>(window.Content);
                Assert.True(window.MinWidth <= 760);
                Assert.True(window.MinHeight <= 480);
                Assert.NotNull(window.FindName("LoadExternalGCodeButton"));
                Assert.NotNull(window.FindName("ExternalGCodeLines"));
                Assert.NotNull(window.FindName("MachineViewport"));
                Assert.NotNull(window.FindName("EmbeddedCadWorkspace"));
                Assert.NotNull(window.FindName("EmbeddedCamSetup"));
                Assert.NotNull(window.FindName("EmbeddedGCodePreview"));

                var languageButton = Assert.IsType<Button>(window.FindName("LanguageButton"));
                languageButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Equal(FlowDirection.RightToLeft, window.FlowDirection);
                languageButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Equal(FlowDirection.LeftToRight, window.FlowDirection);

                var feedOverride = Assert.IsType<Slider>(window.FindName("FeedOverrideSlider"));
                var feedLabel = Assert.IsType<TextBlock>(window.FindName("FeedOverrideLabel"));
                feedOverride.Value = 125;
                Assert.Contains("125%", feedLabel.Text);

                var spindleState = Assert.IsType<TextBlock>(window.FindName("SpindleStateText"));
                Assert.IsType<Button>(window.FindName("SpindleStartButton"))
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Contains("ON", spindleState.Text);
                Assert.IsType<Button>(window.FindName("SpindleStopButton"))
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Contains("OFF", spindleState.Text);

                var status = Assert.IsType<TextBlock>(window.FindName("StatusText"));
                Assert.IsType<Button>(window.FindName("EStopButton"))
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Contains("E-STOP is active", status.Text);
                Assert.IsType<Button>(window.FindName("ResetEStopButton"))
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Contains("E-STOP reset", status.Text);

                window.Close();
                app.Shutdown();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "WPF command-center construction exceeded 30 seconds.");
        if (failure is not null)
            ExceptionDispatchInfo.Capture(failure).Throw();
    }

}
