using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using OpenAlfred.Core;

namespace OpenAlfred.App.Services;

/// <summary>仅为可见的应用结果读取 Shell 图标，失败时保留模板中的默认图标。</summary>
public sealed class AppIcon : System.Windows.Controls.Image
{
    private static readonly Dictionary<string, Task<BitmapSource?>> Cache = new(StringComparer.OrdinalIgnoreCase);

    public AppIcon()
    {
        Loaded += (_, _) => Refresh();
        DataContextChanged += (_, _) => Refresh();
    }

    private async void Refresh()
    {
        Source = null;
        if (!IsLoaded || DataContext is not QueryResult { Source: "app", Payload: string path } item) return;

        if (!Cache.TryGetValue(path, out var task))
        {
            if (Cache.Count >= 128) Cache.Remove(Cache.Keys.First());
            Cache[path] = task = Task.Run(() => ReadIcon(path));
        }

        var icon = await task;
        if (ReferenceEquals(DataContext, item)) Source = icon;
    }

    private static BitmapSource? ReadIcon(string path)
    {
        var info = new ShellFileInfo();
        try
        {
            const uint shgfiIcon = 0x100;
            if (SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf<ShellFileInfo>(), shgfiIcon) == IntPtr.Zero
                || info.Icon == IntPtr.Zero) return null;
            var bitmap = Imaging.CreateBitmapSourceFromHIcon(info.Icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            bitmap.Freeze();
            return bitmap;
        }
        catch (Exception) { return null; }
        finally
        {
            if (info.Icon != IntPtr.Zero) DestroyIcon(info.Icon);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShellFileInfo
    {
        public IntPtr Icon;
        public int Index;
        public uint Attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string DisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string TypeName;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SHGetFileInfo(string path, uint attributes, ref ShellFileInfo info, uint size, uint flags);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);
}
