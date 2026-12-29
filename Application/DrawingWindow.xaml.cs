using System.ComponentModel;
using System.Windows;
using JandaliCnc4Axis.Core.Cam;
using JandaliCnc4Axis.Core.Projects;

namespace JandaliCnc4Axis.Application.DrawingWindow;

public partial class DrawingWindow : Window
{
    public event Action<ProjectDocument>? ProjectChanged
    {
        add => Workspace.ProjectChanged += value;
        remove => Workspace.ProjectChanged -= value;
    }

    public event Action<ProjectDocument, IReadOnlyList<GeneratedOperationToolpath>, ToolpathSimulationResult>? ToolpathsGenerated
    {
        add => Workspace.ToolpathsGenerated += value;
        remove => Workspace.ToolpathsGenerated -= value;
    }

    public ProjectDocument CurrentProject => Workspace.CurrentProject;

    public DrawingWindow(bool arabic = false)
    {
        InitializeComponent();
        Workspace.SetLanguage(arabic);
        Workspace.EmbeddedMode = false;
        Workspace.OpenSimulationWindowOnGenerate = true;
    }

    public void NotifyExternalProjectChanged() => Workspace.NotifyExternalProjectChanged();

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!Workspace.ConfirmSaveChangesForClose())
        {
            e.Cancel = true;
            return;
        }
        base.OnClosing(e);
    }
}
