using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace NoIntroRenamer.Plugin;

/// <summary>
/// Makes a window follow the user's Dialog Theme. LaunchBox styles every ordinary control in the app by itself, but not
/// the window or its main button. The names of those aren't in the SDK, so LaunchBox could change them. The window then
/// falls back to the default colors, and the button looks like any other.
/// </summary>
internal static class Theme
{
    public static void Apply(Window window, Button mainButton)
    {
        Set(window, Control.BackgroundProperty, Find("Brushes", "Layer0BackgroundBrush") ?? new SolidColorBrush(Color.FromRgb(0x2A, 0x2B, 0x34)));
        Set(window, Control.ForegroundProperty, Find("Brushes", "ForegroundBrush") ?? new SolidColorBrush(Color.FromRgb(0xF0, 0xF0, 0xF0)));
        if (Find("Styles", "AccentButton") is { } style) Set(mainButton, FrameworkElement.StyleProperty, style);
        window.SourceInitialized += (_, _) => ColorTitleBar(window);
    }

    // Windows draws the title bar, and makes it white unless told otherwise.
    private static void ColorTitleBar(Window window)
    {
        if (window.Background is not SolidColorBrush { Color: var color }) return;
        var handle = new WindowInteropHelper(window).Handle;
        var isDark = color.R + color.G + color.B < 3 * 128 ? 1 : 0;
        var blueGreenRed = color.B << 16 | color.G << 8 | color.R;
        _ = DwmSetWindowAttribute(handle, UseDarkMode, ref isDark, sizeof(int)); // for white text and buttons
        _ = DwmSetWindowAttribute(handle, CaptionColor, ref blueGreenRed, sizeof(int)); // Windows 11 only
    }

    private const int UseDarkMode = 20;
    private const int CaptionColor = 35;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    private static void Set(FrameworkElement element, DependencyProperty property, object value) => element.SetValue(property, value);

    private static object? Find(string group, string name)
    {
        var key = Type.GetType($"Unbroken.LaunchBox.Windows.Desktop.DialogTheming.{group}, LaunchBox")?.GetProperty(name)?.GetValue(null);
        return key is null ? null : Application.Current.TryFindResource(key);
    }
}
