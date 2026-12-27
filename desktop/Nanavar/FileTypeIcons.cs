using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Nanavar.Desktop;

internal static class FileTypeIcons
{
    // Called on the dispatcher only. Query each extension once, without ever
    // giving the shell a downloaded file, its folder or a remote URL.
    private static readonly Dictionary<string, Task<ImageSource?>> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static Task<ImageSource?> GetAsync(string extension)
    {
        if (extension.Length > 20 || extension.Skip(1).Any(c => !char.IsLetterOrDigit(c))) extension = "";
        if (!Cache.TryGetValue(extension, out var task))
            Cache.Add(extension, task = Task.Run(() => Load(extension)));
        return task;
    }

    private static ImageSource? Load(string extension)
    {
        const uint normalFile = 0x80, icon = 0x100, useFileAttributes = 0x10;
        // Shell handlers for packaged applications need COM even on a worker
        // that has never used COM before. Balance both S_OK and S_FALSE.
        int initialized = CoInitializeEx(0, 0);
        FileInfo info = default;
        try
        {
            if (SHGetFileInfo("file" + extension, normalFile, out info, (uint)Marshal.SizeOf<FileInfo>(),
                icon | useFileAttributes) == 0 || info.Icon == 0) return null;
            var source = Imaging.CreateBitmapSourceFromHIcon(info.Icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return source;
        }
        finally
        {
            if (info.Icon != 0) DestroyIcon(info.Icon);
            if (initialized >= 0) CoUninitialize();
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct FileInfo
    {
        public nint Icon;
        public int Index;
        public uint Attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string Type;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern nuint SHGetFileInfo(string path, uint attributes, out FileInfo info, uint size, uint flags);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(nint icon);

    [DllImport("ole32.dll")]
    private static extern int CoInitializeEx(nint reserved, uint flags);

    [DllImport("ole32.dll")]
    private static extern void CoUninitialize();
}
