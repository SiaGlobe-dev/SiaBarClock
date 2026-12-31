/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using Avalonia;

namespace BarClockAvalonia;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        try
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        catch (Exception ex)
        {
            // окно без консоли: любая ошибка запуска — в лог рядом с TEMP
            try
            {
                File.WriteAllText(
                    Path.Combine(Path.GetTempPath(), "SiaBarClock-crash.log"),
                    $"{DateTime.Now:O}\n{ex}");
            }
            catch
            {
                // логировать некуда — молча выходим
            }
            throw;
        }
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .With(new Win32PlatformOptions
            {
                RenderingMode = new[] { Win32RenderingMode.AngleEgl, Win32RenderingMode.Software }
            })
            .LogToTrace();
}
