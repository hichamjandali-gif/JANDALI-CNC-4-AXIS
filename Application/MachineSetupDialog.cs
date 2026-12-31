
using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using JandaliCnc4Axis.Core.Settings;

namespace JandaliCnc4Axis.Application;

public sealed class MachineSetupDialog : Window
{
    private readonly ApplicationSettings _settings;
    private readonly ObservableCollection<WorkOffsetRow> _offsets = new();
    private readonly ObservableCollection<ToolRegisterRow> _tools = new();
    private DataGrid? _offsetGrid;
    private DataGrid? _toolGrid;

    public MachineSetupDialog(ApplicationSettings settings, bool arabic)
    {
        _settings = settings;
        Title = arabic ? "إعدادات إزاحات العمل والأدوات" : "Work Offsets & Tool Table";
        Width = 760; Height = 650; MinWidth = 620; MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = arabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        Background = new SolidColorBrush(Color.FromRgb(15, 23, 42));
        Foreground = Brushes.White;

        for (var code = 54; code <= 59; code++)
        {
            settings.MachineSetup.WorkOffsets.TryGetValue(code.ToString(CultureInfo.InvariantCulture), out var value);
            value ??= new WorkOffsetSettings();
            _offsets.Add(new WorkOffsetRow { Code = code, Enabled = value.Enabled, X = value.X, Y = value.Y, Z = value.Z });
        }
        foreach (var item in settings.MachineSetup.ToolTable.OrderBy(x => int.Parse(x.Key, CultureInfo.InvariantCulture)))
            _tools.Add(new ToolRegisterRow { Tool = int.Parse(item.Key, CultureInfo.InvariantCulture), H = item.Value.H, D = item.Value.D });
        if (_tools.Count == 0) _tools.Add(new ToolRegisterRow { Tool = 1 });

        var root = new DockPanel { Margin = new Thickness(14) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var save = new Button { Content = arabic ? "حفظ الإعدادات" : "Save setup", MinWidth = 120, Margin = new Thickness(4), Padding = new Thickness(12, 7, 12, 7) };
        var cancel = new Button { Content = arabic ? "إلغاء" : "Cancel", MinWidth = 90, Margin = new Thickness(4), Padding = new Thickness(12, 7, 12, 7) };
        save.Click += Save_Click; cancel.Click += (_, _) => DialogResult = false;
        buttons.Children.Add(save); buttons.Children.Add(cancel); DockPanel.SetDock(buttons, Dock.Bottom); root.Children.Add(buttons);

        var content = new StackPanel();
        content.Children.Add(new TextBlock { Text = arabic ? "إزاحات أنظمة العمل — القيم بالملليمتر" : "Work coordinate offsets — values in millimetres", FontSize = 17, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8) });
        _offsetGrid = CreateGrid(_offsets, arabic ? new[] { ("Code", "نظام العمل"), ("Enabled", "تفعيل"), ("X", "X مم"), ("Y", "Y مم"), ("Z", "Z مم") } : new[] { ("Code", "WCS"), ("Enabled", "Enabled"), ("X", "X mm"), ("Y", "Y mm"), ("Z", "Z mm") });
        content.Children.Add(_offsetGrid);
        content.Children.Add(new TextBlock { Text = arabic ? "جدول الأدوات — H طول الأداة، D قطر الأداة (ملليمتر)" : "Tool table — H tool length, D tool diameter (millimetres)", FontSize = 17, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 18, 0, 8) });
        _toolGrid = CreateGrid(_tools, arabic ? new[] { ("Tool", "رقم الأداة"), ("H", "H طول مم"), ("D", "D قطر مم") } : new[] { ("Tool", "Tool #"), ("H", "H length mm"), ("D", "D diameter mm") });
        content.Children.Add(_toolGrid);
        var add = new Button { Content = arabic ? "إضافة أداة" : "Add tool", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 0), Padding = new Thickness(10, 4, 10, 4) };
        add.Click += (_, _) => _tools.Add(new ToolRegisterRow { Tool = _tools.Count == 0 ? 1 : _tools.Max(x => x.Tool) + 1 });
        content.Children.Add(add);
        content.Children.Add(new TextBlock { Text = arabic ? "فعّل نظام العمل بعد إدخال قياساته. القيم مرجعية للمحاكاة ومعاينة G-code فقط ولا تُرسل إلى لوحة التحكم." : "Enable a work system only after entering its measured offsets. These values are for G-code interpretation and simulation preview only; nothing is written to a controller.", TextWrapping = TextWrapping.Wrap, Foreground = Brushes.Gold, Margin = new Thickness(0, 14, 0, 0) });
        root.Children.Add(new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = root;
    }

    private static DataGrid CreateGrid<T>(ObservableCollection<T> rows, (string Property, string Header)[] columns)
    {
        var grid = new DataGrid { ItemsSource = rows, AutoGenerateColumns = false, CanUserAddRows = false, CanUserDeleteRows = false, Height = 190, Margin = new Thickness(0, 0, 0, 4), Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)), Foreground = Brushes.White, RowBackground = new SolidColorBrush(Color.FromRgb(30, 41, 59)), AlternatingRowBackground = new SolidColorBrush(Color.FromRgb(51, 65, 85)) };
        foreach (var column in columns)
            if (column.Property == "Enabled")
                grid.Columns.Add(new DataGridCheckBoxColumn { Header = column.Header, Binding = new Binding(column.Property) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged } });
            else
                grid.Columns.Add(new DataGridTextColumn { Header = column.Header, Binding = new Binding(column.Property) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.LostFocus }, IsReadOnly = column.Property == "Code" });
        return grid;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _offsetGrid?.CommitEdit(DataGridEditingUnit.Cell, true);
            _offsetGrid?.CommitEdit(DataGridEditingUnit.Row, true);
            _toolGrid?.CommitEdit(DataGridEditingUnit.Cell, true);
            _toolGrid?.CommitEdit(DataGridEditingUnit.Row, true);
            foreach (var row in _offsets)
                if (!double.IsFinite(row.X) || !double.IsFinite(row.Y) || !double.IsFinite(row.Z))
                    throw new InvalidOperationException("Work offsets must be finite numbers.");
            if (_tools.Any(x => x.Tool < 1 || x.Tool > 9999 || !double.IsFinite(x.H) || x.H < 0 || !double.IsFinite(x.D) || x.D < 0) ||
                _tools.Select(x => x.Tool).Distinct().Count() != _tools.Count)
                throw new InvalidOperationException("Tool numbers must be unique and H/D values finite and non-negative.");

            _settings.MachineSetup.WorkOffsets = _offsets.ToDictionary(
                row => row.Code.ToString(CultureInfo.InvariantCulture),
                row => new WorkOffsetSettings { Enabled = row.Enabled, X = row.X, Y = row.Y, Z = row.Z });
            _settings.MachineSetup.ToolTable = _tools.ToDictionary(
                row => row.Tool.ToString(CultureInfo.InvariantCulture),
                row => new ToolRegisterSettings { H = row.H, D = row.D });
            DialogResult = true;
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(this, ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    public sealed class WorkOffsetRow { public int Code { get; set; } public bool Enabled { get; set; } public double X { get; set; } public double Y { get; set; } public double Z { get; set; } }
    public sealed class ToolRegisterRow { public int Tool { get; set; } public double H { get; set; } public double D { get; set; } }
}
