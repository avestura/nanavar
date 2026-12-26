using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using Nanavar.Core;
using static Nanavar.Desktop.App;
using static Nanavar.Desktop.Ui;

namespace Nanavar.Desktop;

internal class Form : Window
{
    protected readonly StackPanel Body = new();
    private readonly TextBlock error = Text("", 13, "Danger");
    private readonly TabControl tabs = new() { BorderThickness = default, Background = Brushes.Transparent, Padding = default };
    private readonly DockPanel layout = new();
    protected readonly Button Confirm;
    public Action? Apply { get; set; }

    public Form(Window owner, string title, string ok = "Save", int width = 530, int height = 510)
    {
        Owner = owner;
        Title = T(title);
        FontFamily = owner.FontFamily;
        FontSize = 14;
        Background = Brush("Canvas");
        Foreground = Brush("Ink");
        layout.FlowDirection = Persian ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        Width = Math.Min(width, SystemParameters.WorkArea.Width - 16);
        Height = Math.Min(height, SystemParameters.WorkArea.Height - 16);
        MinWidth = Math.Min(width, 485);
        MinHeight = 350;
        Content = layout;
        var footer = new DockPanel { Margin = new Thickness(22, 14, 22, 16) };
        Confirm = Button(T(ok), "Primary", Commit);
        Confirm.MinWidth = 105;
        DockPanel.SetDock(Confirm, Dock.Right);
        footer.Children.Add(Confirm);
        if (ok != "Close")
        {
            var cancel = Button(T("Cancel"));
            cancel.IsCancel = true;
            cancel.MinWidth = 85;
            cancel.Margin = new Thickness(6, 0, 10, 0);
            DockPanel.SetDock(cancel, Dock.Right);
            footer.Children.Add(cancel);
        }
        footer.Children.Add(error);
        var bottom = new Border { Background = Brush("Card"), BorderThickness = new Thickness(0, 1, 0, 0), BorderBrush = Brush("Line"), Child = footer };
        DockPanel.SetDock(bottom, Dock.Bottom);
        layout.Children.Add(bottom);
        layout.Children.Add(Scroll(Body));
    }

    private void Commit()
    {
        try
        {
            Apply?.Invoke();
            DialogResult = true;
        }
        catch (InputError e) { error.Text = T(e.Message); }
        catch (Exception e) when (e is ArgumentException or FormatException or OverflowException)
        { error.Text = T("CheckInput"); }
    }

    private static ScrollViewer Scroll(StackPanel panel)
    {
        panel.Margin = new Thickness(22, 10, 22, 22);
        return new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = panel
        };
    }

    public StackPanel Page(string key)
    {
        if (tabs.Items.Count == 0)
        {
            layout.Children.RemoveAt(layout.Children.Count - 1);
            layout.Children.Add(tabs);
            tabs.Margin = new Thickness(0, 10, 0, 0);
        }
        var panel = new StackPanel();
        tabs.Items.Add(new TabItem { Header = T(key), Content = Scroll(panel), Padding = new Thickness(13, 9, 13, 9) });
        return panel;
    }

    public StackPanel ContentPanel => Body;
    public static void Field(Panel parent, string key, FrameworkElement element)
    {
        var title = Text(T(key), 13);
        title.FontWeight = FontWeights.SemiBold;
        title.Margin = new Thickness(0, 12, 0, 6);
        parent.Children.Add(title);
        parent.Children.Add(element);
        System.Windows.Automation.AutomationProperties.SetName(element, T(key));
    }
    public static TextBlock Note(Panel parent, string key)
    {
        var note = Text(T(key), 13, "Sub");
        note.Margin = new Thickness(0, 6, 0, 3);
        parent.Children.Add(note);
        return note;
    }
    public static TextBox Box(Panel parent, string key, string value = "", bool ltr = false)
    {
        var input = new TextBox { Text = value, MinHeight = 35, VerticalContentAlignment = VerticalAlignment.Center };
        if (ltr) input.FlowDirection = FlowDirection.LeftToRight;
        Field(parent, key, input);
        return input;
    }
    public static TextBox Number(Panel parent, string key, int value)
        => Box(parent, key, value.ToString(CultureInfo.InvariantCulture), true);
    public static int Read(TextBox box)
    {
        var text = new string(box.Text.Trim().Select(c => char.IsDigit(c) ? (char)('0' + char.GetNumericValue(c)) : c).ToArray());
        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int value))
        {
            box.Focus();
            throw new InputError("NumberError");
        }
        return value;
    }
    public static CheckBox Check(Panel parent, string key, bool value = false)
    {
        var check = new CheckBox { Content = Text(T(key)), IsChecked = value, Margin = new Thickness(0, 12, 0, 0) };
        parent.Children.Add(check);
        return check;
    }
    public static ComboBox Choice(Panel parent, string key, IEnumerable<string> items, int index = 0)
    {
        var input = new ComboBox { ItemsSource = items.ToArray(), SelectedIndex = index, MinHeight = 35, HorizontalAlignment = HorizontalAlignment.Stretch };
        Field(parent, key, input);
        return input;
    }
    public static (StackPanel, StackPanel) Pair(Panel parent)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new());
        grid.ColumnDefinitions.Add(new());
        var first = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
        var second = new StackPanel { Margin = new Thickness(8, 0, 0, 0) };
        Grid.SetColumn(second, 1);
        grid.Children.Add(first);
        grid.Children.Add(second);
        parent.Children.Add(grid);
        return (first, second);
    }
    public static TextBox Browse(Panel parent, string key, string initial, bool folder = false, bool json = false)
    {
        var dock = new DockPanel();
        var box = new TextBox { Text = initial, FlowDirection = FlowDirection.LeftToRight, VerticalContentAlignment = VerticalAlignment.Center };
        var browse = Button(Icon("\uED25"), "Action", () =>
        {
            if (folder)
            {
                var dialog = new OpenFolderDialog { InitialDirectory = box.Text };
                if (dialog.ShowDialog() == true) box.Text = dialog.FolderName;
            }
            else
            {
                var dialog = new OpenFileDialog { Filter = json ? "JSON|*.json" : "*.*|*.*" };
                if (dialog.ShowDialog() == true) box.Text = dialog.FileName;
            }
        });
        browse.ToolTip = T("Browse");
        browse.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(browse, Dock.Right);
        dock.Children.Add(browse);
        dock.Children.Add(box);
        Field(parent, key, dock);
        return box;
    }

    public static Func<DateTimeOffset?> Schedule(Panel parent, DateTimeOffset? initial)
    {
        var later = Check(parent, "Later", initial != null);
        var section = new StackPanel { Visibility = initial != null ? Visibility.Visible : Visibility.Collapsed };
        parent.Children.Add(section);
        later.Click += (_, _) => section.Visibility = later.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        var (left, right) = Pair(section);
        var when = initial?.LocalDateTime ?? DateTime.Now.AddHours(1);
        var day = new DatePicker { SelectedDate = when, MinHeight = 35, DisplayDateStart = DateTime.Today };
        Field(left, "Date", day);
        var time = Box(right, "Time", when.ToString("HH:mm", CultureInfo.InvariantCulture), true);
        Note(section, "LaterHelp");
        return () =>
        {
            if (later.IsChecked != true) return null;
            var input = new string(time.Text.Select(c => char.IsDigit(c) ? (char)('0' + char.GetNumericValue(c)) : c).ToArray());
            if (day.SelectedDate == null || !TimeOnly.TryParseExact(input, ["HH:mm", "H:mm"],
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)) throw new InputError("InvalidTime");
            var local = DateTime.SpecifyKind(day.SelectedDate.Value.Date + t.ToTimeSpan(), DateTimeKind.Unspecified);
            if (local <= DateTime.Now || TimeZoneInfo.Local.IsInvalidTime(local)) throw new InputError("InvalidTime");
            return new DateTimeOffset(local).ToUniversalTime();
        };
    }
}
