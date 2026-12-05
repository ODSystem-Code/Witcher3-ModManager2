using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace WitcherWerkstatt;

internal static class WindowFrame
{
    private const int DarkMode = 20;
    private const int Border = 34;
    private const int Caption = 35;
    private const int CaptionText = 36;

    // DWM takes COLORREF values (red in the low byte).
    private const int DarkCaption = 0x181B1C;
    private const int LightText = 0xDCE9F3;
    private const int InactiveBorder = 0x2C3439;
    private const int ActiveBorder = 0x345166;

    internal static void Attach(Window window)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)) return;

        void SystemAppearanceChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
        {
            if (args.PropertyName == nameof(SystemParameters.HighContrast))
                window.Dispatcher.InvokeAsync(() => Apply(window));
        }

        window.SourceInitialized += (_, _) => Apply(window);
        window.Activated += (_, _) => Apply(window);
        window.Deactivated += (_, _) => Apply(window);
        SystemParameters.StaticPropertyChanged += SystemAppearanceChanged;
        window.Closed += (_, _) => SystemParameters.StaticPropertyChanged -= SystemAppearanceChanged;
    }

    internal static bool Apply(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return false;

        var highContrast = SystemParameters.HighContrast;
        Set(handle, DarkMode, highContrast ? 0 : 1);
        var captionSet = Set(handle, Caption, highContrast ? -1 : DarkCaption);
        var textSet = Set(handle, CaptionText, highContrast ? -1 : LightText);
        var borderSet = Set(handle, Border, highContrast ? -1 : window.IsActive ? ActiveBorder : InactiveBorder);
        return captionSet && textSet && borderSet;
    }

    private static bool Set(IntPtr handle, int attribute, int value) =>
        DwmSetWindowAttribute(handle, attribute, ref value, sizeof(int)) >= 0;

    [DllImport("dwmapi.dll", ExactSpelling = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
