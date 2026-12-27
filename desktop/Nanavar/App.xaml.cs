using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using Nanavar.Core;

namespace Nanavar.Desktop;

public partial class App : Application
{
    public static Library Data { get; private set; } = null!;
    public static LibraryStore Store { get; private set; } = null!;
    public static bool Dark { get; private set; }
    public static bool Persian => Data.Language == "fa";
    public static Version Version => typeof(App).Assembly.GetName().Version!;
    public static string ReleaseRepository => Metadata("ReleaseRepository") is { Length: > 0 } repo ? repo : "avestura/nanavar";
    private static string? Metadata(string name) => typeof(App).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(a => a.Key == name)?.Value;
    private FileStream? instance;
    private static readonly Dictionary<string, string[]> Strings = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var directory = Metadata("Portable") == "true"
            ? Path.Combine(AppContext.BaseDirectory, "Nanavar.Data")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Nanavar");
        // Allow isolated UI and release smoke tests without touching the user's library.
        if (Environment.GetEnvironmentVariable("NANAVAR_DATA") is { Length: > 0 } testDir) directory = testDir;
        using var reader = new StreamReader(typeof(App).Assembly.GetManifestResourceStream("Strings")!);
        while (reader.ReadLine() is { } line)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var parts = line.Split('|');
            Strings.Add(parts[0], [parts[1], parts[2]]);
        }
        Data = new Library();
        try
        {
            Directory.CreateDirectory(directory);
            instance = File.Open(Path.Combine(directory, "instance.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            Store = new(directory);
            Data = Store.Load();
        }
        catch (Exception)
        {
            MessageBox.Show(T("OpenError"), "Nanavar", MessageBoxButton.OK, MessageBoxImage.Warning);
            Shutdown(1);
            return;
        }
        ApplyTheme();
        MainWindow = new MainWindow();
        MainWindow.Show();
        SystemEvents.UserPreferenceChanged += OnPreferenceChanged;
    }

    private void OnPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle)
            Dispatcher.BeginInvoke(() =>
            {
                if (MainWindow is MainWindow window) window.Restyle();
            });
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;
        instance?.Dispose();
        base.OnExit(e);
    }

    public static string T(string key) => Strings.TryGetValue(key, out var pair) ? pair[Persian ? 1 : 0] : key;
    public static Brush Brush(string key) => (Brush)Current.FindResource(key);

    private static bool IsDark() => Data.Theme == Appearance.Dark || (Data.Theme == Appearance.System &&
        (int?)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
            "AppsUseLightTheme", 1) == 0);

    public static void ApplyTheme()
    {
        Dark = IsDark();
#pragma warning disable WPF0001
        Current.ThemeMode = Dark ? ThemeMode.Dark : ThemeMode.Light;
#pragma warning restore WPF0001
        void Color(string key, string light, string dark, string? resource = null)
        {
            if (resource != null && Current.TryFindResource(resource) is Brush fluent)
            {
                Current.Resources[key] = fluent;
                return;
            }
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(Dark ? dark : light));
            brush.Freeze();
            Current.Resources[key] = brush;
        }
        Color("Canvas", "#F3F3F3", "#202020");
        Color("Layer", "#80FFFFFF", "#0DFFFFFF", "LayerFillColorDefaultBrush");
        Color("Card", "#B3FFFFFF", "#0DFFFFFF", "CardBackgroundFillColorDefaultBrush");
        Color("Ink", "#E4000000", "#FFFFFF", "TextFillColorPrimaryBrush");
        Color("Sub", "#9E000000", "#C5FFFFFF", "TextFillColorSecondaryBrush");
        Color("Line", "#0F000000", "#19000000", "CardStrokeColorDefaultBrush");
        Color("Divider", "#14000000", "#15FFFFFF", "DividerStrokeColorDefaultBrush");
        Color("Soft", "#09000000", "#0FFFFFFF", "SubtleFillColorSecondaryBrush");
        Color("Hover", "#10000000", "#15FFFFFF", "SubtleFillColorTertiaryBrush");
        Color("Accent", "#0067C0", "#60CDFF", "AccentFillColorDefaultBrush");
        Color("Good", "#0F7B0F", "#6CCB5F", "SystemFillColorSuccessBrush");
        Color("Danger", "#C42B1C", "#FF99A4", "SystemFillColorCriticalBrush");
        Color("Art", "#E6EFF9", "#213451");
        foreach (var key in Strings.Keys) Current.Resources["L." + key] = T(key);
    }
}
