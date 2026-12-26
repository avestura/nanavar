using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Nanavar.Core;
using static Nanavar.Desktop.App;

namespace Nanavar.Desktop;

internal static class Ui
{
    public static TextBlock Text(string value, double size = 14, string ink = "Ink") => new()
    {
        Text = value, FontSize = size, Foreground = Brush(ink),
        VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap
    };

    public static TextBlock Icon(string glyph, double size = 16) => new()
    {
        Text = glyph, VerticalAlignment = VerticalAlignment.Center, FontSize = size,
        FontFamily = (FontFamily)Application.Current.FindResource("Icons"), FlowDirection = FlowDirection.LeftToRight
    };

    public static StackPanel Label(string glyph, string title)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        panel.Children.Add(Icon(glyph));
        panel.Children.Add(new TextBlock { Text = title, Margin = new Thickness(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        return panel;
    }

    public static Button Button(object content, string style = "Action", Action? click = null)
    {
        var button = new Button { Content = content, Style = (Style)Application.Current.FindResource(style) };
        if (click != null) button.Click += (_, _) => click();
        return button;
    }

    public static string Size(double value)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        var n = 0;
        while (value >= 1024 && n < 4) { value /= 1024; n++; }
        return $"{value:0.#} {units[n]}";
    }

    public static string Speed(double value) => value < 1 ? "0 MB/s" : Size(value) + "/s";
    public static string QueueName(TransferQueue queue) => queue.Name == "" ? T("Default") : queue.Name;
    public static string Time(DateTimeOffset time) => time.LocalDateTime.ToString("g", new System.Globalization.CultureInfo(Persian ? "fa-IR" : "en-US"));
}

public sealed class TransferRow(Transfer job) : INotifyPropertyChanged
{
    public Transfer Job => job;
    public string Name => job.Name;
    public TextAlignment Alignment => Persian ? TextAlignment.Right : TextAlignment.Left;
    public string Icon => job.Upload ? "\uE898" : Path.GetExtension(Name).ToLowerInvariant() switch
    {
        ".zip" or ".rar" or ".7z" or ".gz" => "\uF012",
        ".mp4" or ".mkv" or ".webm" => "\uE714",
        ".png" or ".jpg" or ".webp" or ".gif" => "\uEB9F",
        ".mp3" or ".wav" or ".flac" => "\uE8D6",
        ".exe" or ".msi" or ".msix" => "\uECAA",
        _ => "\uE8A5"
    };
    public string Status => T(job.State.ToString()) + (job.State == TransferState.InProgress && job.Total > 0 ? $"  {Percent:0.#}%" : "");
    private (string Ink, string Fill) FileColors => Icon switch
    {
        "\uF012" => ("Amber", "Sand"),
        "\uE714" or "\uE8D6" => ("Violet", "Lilac"),
        "\uEB9F" or "\uE898" => ("Good", "Mint"),
        _ => ("Accent", "Soft")
    };
    public Brush IconBrush => App.Brush(FileColors.Ink);
    public Brush TileBrush => App.Brush(FileColors.Fill);
    public Brush Color => App.Brush(job.State switch
    {
        TransferState.Done => "Good", TransferState.Error => "Danger",
        TransferState.InProgress => "Accent", TransferState.Scheduled => "Violet", _ => "Sub"
    });
    public string Caption
    {
        get
        {
            var parts = new List<string>();
            if (job.Error != null) parts.Add(T(job.Error));
            if (job.State == TransferState.Scheduled && job.StartAt != null) parts.Add(Ui.Time(job.StartAt.Value));
            if (job.Total != null || job.Bytes > 0)
                parts.Add(job.Total != null && job.State != TransferState.Done ?
                    $"{Ui.Size(job.Bytes)} / {Ui.Size(job.Total.Value)}" : Ui.Size(job.Bytes));
            if (job.State == TransferState.InProgress)
            {
                parts.Add(Ui.Speed(job.Speed));
                var seconds = (job.Total - job.Bytes) / job.Speed;
                if (seconds is > 0 and < 864000) parts.Add($"{T("Remaining")} {TimeSpan.FromSeconds((int)seconds.Value):g}");
            }
            parts.Add(job.Remote.Host);
            parts.AddRange(job.Tags.Select(tag => "#" + tag));
            return string.Join("   ·   ", parts);
        }
    }
    public double Percent => job.Percent;
    public bool Indeterminate => job.Total == null;
    public Visibility ProgressVisible => job.State == TransferState.InProgress ||
        (job.State == TransferState.Paused && job.Bytes > 0) ? Visibility.Visible : Visibility.Collapsed;
    public bool Available => !job.State.Equals(TransferState.Pausing) && !(job.State == TransferState.Queued &&
        Data.Queues.All(q => q.Id != job.QueueId || !q.Running));
    public string ActionIcon => job.State switch
    {
        TransferState.Done => "\uED25", TransferState.Error => "\uE72C",
        TransferState.Paused or TransferState.Scheduled => "\uE768", _ => "\uE769"
    };
    public string ActionText => T(job.State switch
    {
        TransferState.Done => "OpenFolder", TransferState.Error => "Retry",
        TransferState.Paused => "Resume", TransferState.Scheduled => "StartNow", _ => "Pause"
    });
    public event PropertyChangedEventHandler? PropertyChanged;
    public void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
}
