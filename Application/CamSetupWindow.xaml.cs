using System.Windows;
using JandaliCnc4Axis.Core.Projects;

namespace JandaliCnc4Axis.Application.CamSetupWindow;

public partial class CamSetupWindow : Window
{
    public CamSetupWindow(ProjectDocument project, bool arabic = false)
    {
        InitializeComponent();
        Editor.BindProject(project, arabic);
        Editor.SaveRequested += () => DialogResult = true;
        Editor.CancelRequested += () => DialogResult = false;
    }
}
