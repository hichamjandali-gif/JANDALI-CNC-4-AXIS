using System.Windows;
using JandaliCnc4Axis.Core.Cam;
using JandaliCnc4Axis.Core.Projects;

namespace JandaliCnc4Axis.Application.DrawingWindow;

public partial class GCodePreviewWindow : Window
{
    public GCodePreviewWindow(ProjectDocument project, IReadOnlyList<GeneratedOperationToolpath> toolpaths,
        ToolpathSimulationResult verification, GCodeGenerationOptions options, bool arabic = false,
        Action<Guid?, int?>? selectSimulationMove = null)
    {
        InitializeComponent();
        Editor.BindProgram(project, toolpaths, verification, options, arabic, selectSimulationMove);
    }

    public void SyncToFrame(Guid? operationId, int segmentIndex) => Editor.SyncToFrame(operationId, segmentIndex);
}
