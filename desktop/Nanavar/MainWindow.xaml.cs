using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Nanavar.Core;
using static Nanavar.Desktop.App;
using static Nanavar.Desktop.Ui;

namespace Nanavar.Desktop;

public partial class MainWindow : Window
{
    private readonly QueueManager manager = new(Data, new TransferEngine(Store));
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private readonly Stopwatch chartClock = Stopwatch.StartNew();
    private string page = "Downloads";
    private TransferQueue? queue;
    private string? tag;
    private bool newest = true, building, closing, closed, failedSave;
    private Uri? update;
    private readonly Queue<double> history = new(51);
    private TransferRow[] rows = [];
    private static readonly string[] statuses = ["AllStates", "InProgress", "Queued", "Paused", "Scheduled", "Done", "Error"];

    public MainWindow()
    {
        InitializeComponent();
        Restyle();
        timer.Tick += (_, _) => Tick();
        timer.Start();
        Loaded += async (_, _) =>
        {
            Tick();
            if (Data.AutoUpdateCheck) await CheckUpdate(false);
        };
    }

    public void Restyle()
    {
        ApplyTheme();
        // Mirror content and controls, but keep the order of mixed-direction units.
        Shell.FlowDirection = Persian ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        FontFamily = new FontFamily(Persian ? "Segoe UI, Tahoma" : "Segoe UI Variable Text, Segoe UI");
        Upload.Content = Label("\uE898", T("Upload"));
        Download.Content = Label("\uE710", T("NewDownload"));
        Download.ToolTip = "Ctrl + N";
        SettingsButton.Content = Label("\uE713", T("Settings"));
        Theme.Content = Icon(Dark ? "\uE706" : "\uE708", 17);
        Theme.ToolTip = T(Dark ? "Light" : "Dark");
        Update.Content = Label("\uE895", T("UpdateReady"));
        building = true;
        var index = Filter.SelectedIndex;
        Filter.ItemsSource = statuses.Select(T).ToArray();
        Filter.SelectedIndex = Math.Max(0, index);
        building = false;
        Refresh();
        RefreshActivity();
    }

    private void Navigate(string view, TransferQueue? group = null, string? category = null)
    {
        building = true;
        page = view;
        queue = group;
        tag = category;
        Filter.SelectedIndex = 0;
        Search.Clear();
        building = false;
        Refresh();
    }

    private void Navigation()
    {
        void Add(Panel panel, string glyph, string title, int count, bool chosen, Action click, bool hasCount = true)
        {
            var dock = new DockPanel();
            var icon = Icon(glyph);
            icon.Margin = new Thickness(0, 0, 14, 0);
            dock.Children.Add(icon);
            if (hasCount)
            {
                var badge = Text(count.ToString(), 12, "Sub");
                DockPanel.SetDock(badge, Dock.Right);
                badge.Margin = new Thickness(6, 0, 0, 0);
                dock.Children.Add(badge);
            }
            dock.Children.Add(new TextBlock { Text = title, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            var button = Button(dock, "Nav", click);
            if (chosen) button.Tag = "Selected";
            panel.Children.Add(button);
        }

        Views.Children.Clear();
        foreach (var (key, icon) in new[] { ("Downloads", "\uE896"), ("Uploads", "\uE898"), ("Scheduled", "\uE823"), ("Done", "\uE73E"), ("Error", "\uE783") })
        {
            Add(Views, icon, T(key), Data.Transfers.Count(t => MatchesPage(t, key)), page == key, () => Navigate(key));
        }
        Queues.Children.Clear();
        foreach (var group in Data.Queues)
        {
            Add(Queues, group.Running ? "\uE8FD" : "\uE769", QueueName(group),
                Data.Transfers.Count(t => t.QueueId == group.Id && t.State != TransferState.Done), queue == group,
                () => Navigate("Queue", group));
        }
        Tags.Children.Clear();
        foreach (var category in Data.Transfers.SelectMany(t => t.Tags).Distinct(StringComparer.OrdinalIgnoreCase).Order())
            Add(Tags, "\uE8EC", category, Data.Transfers.Count(t => t.Tags.Contains(category, StringComparer.OrdinalIgnoreCase)),
                tag == category, () => Navigate("Tags", category: category));
        TagHeading.Visibility = Tags.Children.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        QueueTools.Visibility = queue == null ? Visibility.Collapsed : Visibility.Visible;
        if (queue != null)
        {
            QueueInfo.Text = $"{T(queue.Running ? "Running" : "Stopped")}   ·   {T("Limit")}  {queue.Limit}";
            QueueRun.Content = Label(queue.Running ? "\uE769" : "\uE768", T(queue.Running ? "StopQueue" : "StartQueue"));
        }
    }

    private bool MatchesPage(Transfer t, string key) => key switch
    {
        "Downloads" => !t.Upload,
        "Uploads" => t.Upload,
        "Queue" => t.QueueId == queue?.Id,
        "Tags" => tag != null && t.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase),
        _ => t.State.ToString() == key
    };

    private void Refresh()
    {
        Navigation();
        Heading.Text = queue != null ? QueueName(queue) : tag ?? T(page);
        RefreshRows();
    }

    private void RefreshRows()
    {
        if (building || !IsInitialized) return;
        Hint.Visibility = string.IsNullOrEmpty(Search.Text) ? Visibility.Visible : Visibility.Collapsed;
        Clear.Visibility = Hint.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        var filter = Filter.SelectedIndex;
        var list = Data.Transfers.Where(t => MatchesPage(t, page) &&
            (filter <= 0 || t.State.ToString() == statuses[filter]) &&
            $"{t.Name} {t.Remote.Host} {string.Join(" ", t.Tags)}".Contains(Search.Text.Trim(), StringComparison.OrdinalIgnoreCase));
        rows = (newest ? list.Reverse() : list).Select(t => new TransferRow(t)).ToArray();
        Rows.ItemsSource = rows;
        Sort.Content = Icon(newest ? "\uE74B" : "\uE74A");
        Sort.ToolTip = T(newest ? "Newest" : "Oldest");
        Rows.Visibility = rows.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        Empty.Visibility = rows.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var filtered = filter > 0 || Search.Text != "";
        var emptyKey = filtered ? "NoResults" : page;
        EmptyTitle.Text = T("Empty" + emptyKey);
        EmptyBody.Text = T("Body" + emptyKey);
        Paste.Content = filtered ? Label("\uE711", T("Reset")) :
            page == "Uploads" ? Label("\uE898", T("Upload")) : Label("\uE77F", T("Paste") + "    Ctrl + V");
        Paste.Visibility = !filtered && page is "Error" or "Done" ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Tick()
    {
        if (closing) return;
        if (manager.Tick(DateTimeOffset.UtcNow)) { Save(); Refresh(); }
        var interval = TimeSpan.FromMilliseconds(manager.Active > 0 ? 150 : 400);
        if (timer.Interval != interval) timer.Interval = interval;
        foreach (var row in rows.Where(r => manager.IsBusy(r.Job))) row.Refresh();
        RefreshActivity();
    }

    private void RefreshActivity()
    {
        double down = Data.Transfers.Where(t => !t.Upload).Sum(t => t.Speed);
        double up = Data.Transfers.Where(t => t.Upload).Sum(t => t.Speed);
        UpRate.Text = Speed(up);
        DownRate.Text = Speed(down);
        int active = Data.Transfers.Count(t => t.State is TransferState.InProgress or TransferState.Pausing);
        Activity.Text = active == 0 ? T("Idle") : $"{active}  {T("Active")}";
        if (chartClock.ElapsedMilliseconds >= 400)
        {
            chartClock.Restart();
            history.Enqueue(down + up);
            if (history.Count > 51) history.Dequeue();
        }
        if (history.Count == 0) return;
        var max = Math.Max(1, history.Max());
        Chart.Points = new PointCollection(history.Select((p, i) => new Point((51 - history.Count + i) * 2, 23 - 21 * p / max)));
    }

    private void Save()
    {
        try { Store.Save(Data); failedSave = false; }
        catch (Exception)
        {
            if (!failedSave) { failedSave = true; Alert(T("SaveError")); }
        }
    }

    private void Changed() { Save(); Refresh(); Tick(); }
    private void Alert(string message) => MessageBox.Show(this, message, "Nanavar", MessageBoxButton.OK, MessageBoxImage.Information);

    private void Add(bool upload, string links = "")
    {
        var dialog = new TransferDialog(this, upload, queue ?? Data.Queues.First(), tag, links, page == "Scheduled");
        if (dialog.ShowDialog() != true) return;
        Data.Transfers.AddRange(dialog.Result);
        if (queue == null || queue.Id != dialog.Result.First().QueueId)
            Navigate(upload ? "Uploads" : "Downloads");
        Changed();
    }

    private void PasteLinks()
    {
        string text;
        try { text = Clipboard.GetText(); }
        catch (Exception) { Alert(T("ClipboardError")); return; }
        Add(false, text);
    }

    private void AddDownload(object sender, RoutedEventArgs e) => Add(false);
    private void AddUpload(object sender, RoutedEventArgs e) => Add(true);
    private void EmptyAction(object sender, RoutedEventArgs e)
    {
        if (Filter.SelectedIndex > 0 || Search.Text != "") { Search.Clear(); Filter.SelectedIndex = 0; }
        else if (page == "Uploads") Add(true);
        else PasteLinks();
    }
    private void OnKey(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Control) return;
        switch (e.Key)
        {
            case Key.N: Add(false); break;
            case Key.V when !Search.IsKeyboardFocusWithin: PasteLinks(); break;
            case Key.F: Search.Focus(); Search.SelectAll(); break;
            default: return;
        }
        e.Handled = true;
    }
    private void OnDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.UnicodeText) is string text) Add(false, text);
    }
    private void ToggleSort(object sender, RoutedEventArgs e) { newest = !newest; RefreshRows(); }
    private void FilterChanged(object sender, SelectionChangedEventArgs e) => RefreshRows();
    private void SearchChanged(object sender, TextChangedEventArgs e) => RefreshRows();
    private void ClearSearch(object sender, RoutedEventArgs e) => Search.Clear();
    private void Folder(object sender, RoutedEventArgs e) => OpenFolder(Data.Folder);
    private void OpenFolder(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            var info = new ProcessStartInfo("explorer.exe");
            info.ArgumentList.Add(path);
            Process.Start(info);
        }
        catch { Alert(T("InvalidFolder")); }
    }

    private void CreateQueue(object sender, RoutedEventArgs e) => ConfigureQueue(null);
    private void EditQueue(object sender, RoutedEventArgs e) => ConfigureQueue(queue);
    private void RunQueue(object sender, RoutedEventArgs e)
    {
        manager.SetRunning(queue!, !queue!.Running);
        Changed();
    }

    private void ActionFor(Transfer job)
    {
        if (job.State == TransferState.Done) { OpenFolder(Path.GetDirectoryName(job.LocalPath)!); return; }
        if (job.State is TransferState.InProgress or TransferState.Queued) manager.Pause(job);
        else
        {
            manager.Resume(job, startNow: true);
            manager.SetRunning(Data.Queues.Single(q => q.Id == job.QueueId), true);
        }
        Changed();
    }

    private void RowAction(object sender, RoutedEventArgs e) => ActionFor(((TransferRow)((Button)sender).DataContext).Job);
    private void DetailsClick(object sender, MouseButtonEventArgs e)
    {
        if (!e.Handled) Details(((TransferRow)((Border)sender).DataContext).Job);
    }

    private void RowMenu(object sender, RoutedEventArgs e) =>
        TransferMenu((Button)sender, PlacementMode.Bottom).IsOpen = true;

    private void RowRightClick(object sender, MouseButtonEventArgs e)
    {
        TransferMenu((Border)sender, PlacementMode.MousePoint).IsOpen = true;
        e.Handled = true;
    }

    internal ContextMenu TransferMenu(FrameworkElement target, PlacementMode placement)
    {
        var job = ((TransferRow)target.DataContext).Job;
        // A popup can inherit its placement target's icon font. Only the icon
        // elements should ever use Segoe Fluent Icons, including in RTL menus.
        var menu = new ContextMenu
        {
            FontFamily = FontFamily, FontSize = 14, FlowDirection = Shell.FlowDirection,
            PlacementTarget = target, Placement = placement, MinWidth = 210
        };
        void Item(string key, string glyph, Action click)
        {
            var item = new MenuItem { Header = T(key), FontFamily = FontFamily, Icon = Icon(glyph) };
            item.Click += (_, _) => click();
            menu.Items.Add(item);
        }
        Item("Details", "\uE946", () => Details(job));
        Item("EditTags", "\uE8EC", () => EditJob(job));
        if (File.Exists(Store.Manifest(job.Id)) && !manager.IsBusy(job))
            Item("Export", "\uE74E", () => Export(job));
        if (!manager.IsBusy(job))
        {
            menu.Items.Add(new Separator());
            Item("Remove", "\uE74D", () =>
            {
                if (MessageBox.Show(this, T("ConfirmRemove"), "Nanavar", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
                try { Store.Forget(job); Data.Transfers.Remove(job); Changed(); }
                catch { Alert(T("DiskError")); }
            });
        }
        return menu;
    }

    private void ToggleTheme(object sender, RoutedEventArgs e)
    {
        Data.Theme = Dark ? Appearance.Light : Appearance.Dark;
        Save();
        Restyle();
    }

    private async Task CheckUpdate(bool show)
    {
        try
        {
            update = await Releases.CheckAsync(ReleaseRepository, App.Version);
            Update.Visibility = update == null ? Visibility.Collapsed : Visibility.Visible;
            if (show) MessageBox.Show(T(update == null ? "UpToDate" : "UpdateReady"), "Nanavar");
        }
        catch { if (show) MessageBox.Show(T("UpdateFailed"), "Nanavar"); }
    }
    private void OpenRelease(object sender, RoutedEventArgs e)
    {
        if (update != null) Process.Start(new ProcessStartInfo(update.AbsoluteUri) { UseShellExecute = true });
    }
    protected override async void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (closed) return;
        e.Cancel = true;
        if (closing) return;
        closing = true;
        timer.Stop();
        IsEnabled = false;
        await manager.StopAsync();
        Save();
        closed = true;
        _ = Dispatcher.BeginInvoke(Close);
    }
}
