using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nanavar.Core;
using Nanavar.Desktop;

namespace Nanavar.Tests;

[TestClass]
[DoNotParallelize]
public class WindowTests
{
    [STATestMethod]
    public void RendersEmptyAndPopulatedWindowsInBothDirections()
    {
        var directory = Directory.CreateTempSubdirectory("NanavarWindows");
        var original = Environment.GetEnvironmentVariable("NANAVAR_DATA");
        Environment.SetEnvironmentVariable("NANAVAR_DATA", directory.FullName);
        Exception? failure = null;
        try
        {
            var app = new App();
            app.InitializeComponent();
            app.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, async () =>
            {
                try
                {
                    var main = (MainWindow)app.MainWindow;
                    App.Data.Theme = Appearance.Light;
                    App.Data.Language = "en";
                    App.Data.Folder = "Downloads";
                    main.Restyle();
                    Render(main, "empty");
                    RenderBrand(main.Brand);
                    Assert.AreEqual("Downloads", main.Heading.Text);
                    var group = App.Data.Queues.Single();
                    var night = new TransferQueue { Name = "Overnight", Running = false };
                    App.Data.Queues.Add(night);
                    void Sample(string name, string tag, TransferState status, long size, int percent)
                    {
                        var queue = status is TransferState.Scheduled or TransferState.Queued ? night : group;
                        var job = Batch.CreateDownloads([new Uri("https://files.example.org/" + name)], directory.FullName,
                            App.Data, queue.Id, [tag], null, new()).Single();
                        job.State = status;
                        if (status == TransferState.Scheduled) job.StartAt = DateTimeOffset.Now.AddDays(1).Date.AddHours(23);
                        if (size > 0) job.Total = size << 20;
                        job.Bytes = (job.Total ?? 0) * percent / 100;
                        App.Data.Transfers.Add(job);
                    }
                    Sample("Alpine-lake.jpg", "Photos", TransferState.Done, 12, 100);
                    Sample("Design-assets.zip", "Work", TransferState.Done, 470, 100);
                    Sample("Field-recordings.flac", "Media", TransferState.Queued, 0, 0);
                    Sample("Desktop-tools.msi", "Work", TransferState.Scheduled, 0, 0);
                    Sample("Northern-lights-4K.mp4", "Media", TransferState.Paused, 3200, 64);
                    Sample("Project-archive.zip", "Work", TransferState.InProgress, 2048, 38);
                    App.Data.Transfers.Last().Speed = 12.5 * 1024 * 1024;
                    await Task.WhenAll(App.Data.Transfers.Select(job => FileTypeIcons.GetAsync(Path.GetExtension(job.Name))));
                    foreach (var language in new[] { "en", "fa" })
                    {
                        App.Data.Language = language;
                        App.Data.Theme = language == "en" ? Appearance.Light : Appearance.Dark;
                        main.Restyle();
                        Render(main, language);
                        Assert.AreEqual(6, main.Rows.Items.Count);
                        Assert.AreEqual(language == "fa" ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, main.Shell.FlowDirection);
                        var progress = Descendants<TransferProgressBar>(main.Rows).First();
                        Assert.AreEqual(38, progress.Target, 0.01);
                        var active = (TransferRow)progress.DataContext;
                        var originalBytes = active.Job.Bytes;
                        active.Job.Bytes = active.Job.Total!.Value / 2;
                        active.Refresh();
                        Assert.AreEqual(50d, progress.Target);
                        Assert.AreEqual(50d, progress.GetAnimationBaseValue(ProgressBar.ValueProperty));
                        if (SystemParameters.ClientAreaAnimation && progress.IsVisible)
                            Assert.IsTrue(progress.HasAnimatedProperties);
                        active.Job.Bytes = originalBytes;
                        active.Refresh();
                        Assert.AreEqual(38, progress.Value, 0.01);
                        var more = Descendants<Button>(main.Rows).First(button => button.Name == "MoreButton");
                        var menu = main.TransferMenu(more, PlacementMode.Bottom);
                        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                        menu.Closed += (_, _) => closed.TrySetResult();
                        menu.IsOpen = true;
                        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                        menu.UpdateLayout();
                        Assert.AreEqual(main.Shell.FlowDirection, menu.FlowDirection);
                        var items = menu.Items.OfType<MenuItem>().ToArray();
                        Assert.AreEqual(App.T("Details"), items[0].Header);
                        Assert.AreEqual(App.T("EditTags"), items[1].Header);
                        foreach (var item in items)
                        {
                            Assert.AreEqual(main.FontFamily, item.FontFamily);
                            Assert.AreNotEqual(item.FontFamily, ((TextBlock)item.Icon).FontFamily);
                        }
                        Capture(menu, menu.Background, language + "-menu");
                        menu.IsOpen = false;
                        // Let the popup release mouse capture and finish closing its
                        // native window before another dialog or dispatcher shutdown.
                        await closed.Task.WaitAsync(TimeSpan.FromSeconds(5));
                        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                        foreach (bool upload in new[] { false, true })
                        {
                            var form = new TransferDialog(main, upload, group, null, "", false);
                            form.Show();
                            var tabs = ((DockPanel)form.Content).Children.OfType<TabControl>().Single();
                            for (int i = 0; i < tabs.Items.Count; i++)
                            {
                                tabs.SelectedIndex = i;
                                Render(form, $"{language}-{(upload ? "up" : "down")}-{i}");
                            }
                            form.Close();
                        }
                        var previous = App.Data.Folder;
                        App.Data.Folder = directory.FullName;
                        var batch = new TransferDialog(main, false, night, "Media",
                            "https://example.org/a.zip\nhttps://example.org/b.zip\nhttps://example.org/a.zip", true);
                        batch.Apply!();
                        Assert.AreEqual(2, batch.Result.Count);
                        Assert.IsTrue(batch.Result.All(t => t.StartAt > DateTimeOffset.UtcNow &&
                            t.State == TransferState.Scheduled && t.QueueId == night.Id && t.Tags.Single() == "Media"));
                        batch.Close();
                        App.Data.Folder = previous;
                    }
                }
                catch (Exception ex) { failure = ex; }
                finally { app.Shutdown(); }
            });
            app.Run();
            if (failure != null) throw failure;
        }
        finally
        {
            Environment.SetEnvironmentVariable("NANAVAR_DATA", original);
            directory.Delete(true);
        }
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) yield return match;
            foreach (var element in Descendants<T>(child)) yield return element;
        }
    }

    private static void Render(Window window, string name)
    {
        window.UpdateLayout();
        var content = (FrameworkElement)window.Content;
        Assert.IsTrue(content.ActualWidth > 300 && content.ActualHeight > 250);
        Capture(content, window.Background, name);
    }

    private static void Capture(FrameworkElement content, Brush background, string name)
    {
        if (Environment.GetEnvironmentVariable("NANAVAR_PREVIEWS") is not { } folder) return;
        Directory.CreateDirectory(folder);
        var image = new RenderTargetBitmap((int)content.ActualWidth, (int)content.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            var bounds = new Rect(0, 0, image.Width, image.Height);
            context.DrawRectangle(background, null, bounds);
            context.DrawRectangle(new VisualBrush(content), null, bounds);
        }
        image.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        encoder.Save(file);
    }

    private static void RenderBrand(FrameworkElement brand)
    {
        if (Environment.GetEnvironmentVariable("NANAVAR_PREVIEWS") is not { } folder) return;
        using var file = File.Create(Path.Combine(folder, "Nanavar.ico"));
        using var writer = new BinaryWriter(file);
        int[] sizes = [16, 24, 32, 48, 64, 128, 256];
        writer.Write((ushort)0);
        writer.Write((ushort)1);
        writer.Write((ushort)sizes.Length);
        int offset = 6 + sizes.Length * 16;
        foreach (var size in sizes)
        {
            var image = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            var visual = new DrawingVisual();
            using (var context = visual.RenderOpen())
                context.DrawRectangle(new VisualBrush(brand), null, new Rect(0, 0, size, size));
            image.Render(visual);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using var buffer = new MemoryStream();
            encoder.Save(buffer);
            writer.Write((byte)size);
            writer.Write((byte)size);
            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((ushort)32);
            writer.Write((int)buffer.Length);
            writer.Write(offset);
            var next = file.Position;
            file.Position = offset;
            buffer.WriteTo(file);
            offset += (int)buffer.Length;
            file.Position = next;
        }
    }
}
