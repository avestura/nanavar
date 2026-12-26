using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Nanavar.Core;
using static Nanavar.Desktop.App;
using static Nanavar.Desktop.Form;
using static Nanavar.Desktop.Ui;

namespace Nanavar.Desktop;

public partial class MainWindow
{
    private void Settings(object sender, RoutedEventArgs e)
    {
        var dialog = new Form(this, "Settings", height: 635);
        var panel = dialog.ContentPanel;
        var (left, right) = Pair(panel);
        var language = Choice(left, "Language", ["English", "فارسی"], Persian ? 1 : 0);
        var theme = Choice(right, "Theme", Enum.GetNames<Appearance>().Select(T), (int)Data.Theme);
        var folder = Browse(panel, "Destination", Data.Folder, true);
        var limit = Number(panel, "GlobalLimit", Data.GlobalLimit);
        var proxy = Box(panel, "Proxy", Data.Proxy, true);
        Note(panel, "ProxyHelp");
        var automatic = Check(panel, "CheckOnLaunch", Data.AutoUpdateCheck);
        var check = Button(Label("\uE895", T("CheckUpdates")));
        check.Margin = new Thickness(0, 12, 0, 4);
        check.Click += async (_, _) =>
        {
            check.IsEnabled = false;
            await CheckUpdate(true);
            check.IsEnabled = true;
        };
        panel.Children.Add(check);
        Note(panel, $"Nanavar   v{App.Version.ToString(3)}   ·   {ReleaseRepository}");
        dialog.Apply = () =>
        {
            var value = Read(limit);
            if (value is < 1 or > 32) throw new InputError("InvalidLimit");
            if (!Path.IsPathFullyQualified(folder.Text) || File.Exists(folder.Text)) throw new InputError("InvalidFolder");
            new TransferOptions { Proxy = proxy.Text.Trim() }.Validate();
            Data.GlobalLimit = value;
            Data.Folder = folder.Text;
            Data.Proxy = proxy.Text.Trim();
            Data.Theme = (Appearance)theme.SelectedIndex;
            Data.Language = language.SelectedIndex == 0 ? "en" : "fa";
            Data.AutoUpdateCheck = automatic.IsChecked == true;
        };
        if (dialog.ShowDialog() == true) { Save(); Restyle(); }
    }

    private void ConfigureQueue(TransferQueue? existing)
    {
        var group = existing ?? new TransferQueue();
        var dialog = new Form(this, existing == null ? "AddQueue" : "EditQueue", height: 410);
        var parent = dialog.ContentPanel;
        var name = Box(parent, "QueueName", existing == null ? "" : QueueName(group));
        var limit = Number(parent, "Limit", group.Limit);
        var start = Check(parent, "RunEnabled", group.Running);
        Note(parent, "QueueHelp");
        dialog.Apply = () =>
        {
            var n = Read(limit);
            var title = name.Text.Trim();
            if (n is < 1 or > 32) throw new InputError("InvalidLimit");
            if (title.Length is 0 or > 60 || Data.Queues.Any(q => q != group && QueueName(q).Equals(title, StringComparison.OrdinalIgnoreCase)))
                throw new InputError("InvalidName");
            if (title != QueueName(group)) group.Name = title;
            group.Limit = n;
            if (existing == null) Data.Queues.Add(group);
            manager.SetRunning(group, start.IsChecked!.Value);
        };
        if (dialog.ShowDialog() == true) { Navigate("Queue", group); Changed(); }
    }

    private void EditJob(Transfer job)
    {
        var dialog = new Form(this, "EditTags", height: 490);
        var panel = dialog.ContentPanel;
        var group = Choice(panel, "Queue", Data.Queues.Select(QueueName), Data.Queues.FindIndex(q => q.Id == job.QueueId));
        group.IsEnabled = !manager.IsBusy(job);
        var tags = Box(panel, "TagsInput", string.Join(", ", job.Tags));
        var later = !manager.IsBusy(job) && job.State != TransferState.Done
            ? Schedule(panel, job.StartAt > DateTimeOffset.Now ? job.StartAt : null) : null;
        dialog.Apply = () =>
        {
            var when = later?.Invoke();
            if (later != null && (when != null || job.State == TransferState.Scheduled))
            {
                job.StartAt = when;
                manager.Resume(job);
            }
            if (!manager.IsBusy(job)) job.QueueId = Data.Queues[group.SelectedIndex].Id;
            job.Tags = Batch.Tags(tags.Text);
        };
        if (dialog.ShowDialog() == true) Changed();
    }

    private void Export(Transfer job)
    {
        var save = new SaveFileDialog { FileName = job.Name + ".manifest.json", Filter = "JSON|*.json", DefaultExt = ".json" };
        if (save.ShowDialog(this) != true) return;
        try { File.Copy(Store.Manifest(job.Id), save.FileName, true); }
        catch { Alert(T("DiskError")); }
    }

    private void Details(Transfer job)
    {
        var dialog = new Form(this, "Details", "Close", height: 560);
        var panel = dialog.ContentPanel;
        var title = Text(job.Name, 19);
        title.FontWeight = FontWeights.SemiBold;
        panel.Children.Add(title);
        void Show(string label, string text) => Field(panel, label, Text(text, 14, "Sub"));
        Show("Status", T(job.State.ToString()) + "   " + new TransferRow(job).Caption);
        Show("Queue", QueueName(Data.Queues.Single(q => q.Id == job.QueueId)));
        Show("LocalPath", job.LocalPath);
        Show("Remote", job.Remote.GetLeftPart(UriPartial.Path));
        var o = job.Options;
        Show("Performance", $"{o.Connections} {T("Workers")}   ·   {o.ChunkMb} MB   ·   {job.Blocks} {T("Blocks")}");
        if (!job.Upload)
        {
            Show("Network", $"{T(job.Streaming ? "Single" : "Parallel")}   ·   {T("Retries")} {job.Retries}   ·   {T("Peer")} {Size(job.PeerBytes)}");
            if (job.Streaming) Note(panel, "StreamHelp");
        }
        if (File.Exists(Store.Manifest(job.Id)) && !manager.IsBusy(job))
        {
            var export = Button(Label("\uE74E", T("Export")), "Action", () => Export(job));
            export.Margin = new Thickness(0, 15, 0, 0);
            panel.Children.Add(export);
        }
        dialog.ShowDialog();
    }
}
