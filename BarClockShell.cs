/* MIT License · Copyright (c) 2026 Elena Me, SiaGlobe, SiaPLC. Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using BarClockAvalonia.Controls;
using SiaGlobe.UI.Kit;
using SiaGlobe.UI.Kit.Composition;
using SiaGlobe.UI.Kit.Contracts;
using SiaGlobe.UI.Kit.Windows;

namespace BarClockAvalonia;
public partial class App : Application
{
    internal static bool IsShuttingDown; private TrayIcon? _tray; private MainWindow? _win;
    public override void Initialize() => AvaloniaXamlLoader.Load(this);
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown; string dir = AppContext.BaseDirectory; var host = new BarClockHost(Path.Combine(dir, "lang")); var asm = typeof(App).Assembly; string mr = asm.GetManifestResourceNames().Single(n => n.EndsWith("ui.manifest.json", StringComparison.Ordinal)); string json; using (var s = asm.GetManifestResourceStream(mr)!) using (var r = new StreamReader(s, Encoding.UTF8)) json = r.ReadToEnd(); var rt = SiaUiBootstrap.Use(SiaManifestLoader.Load(json), host, Path.Combine(dir, "ui.json"), Path.Combine(dir, "config.json")); rt.ApplyToApplication(); _win = new MainWindow(rt, host); desktop.MainWindow = _win; var menu = new NativeMenu(); var open = new NativeMenuItem(host["tray.open"]); open.Click += (_, _) => ShowWindow(); menu.Add(open); menu.Add(new NativeMenuItemSeparator()); var exit = new NativeMenuItem(host["tray.exit"]); exit.Click += (_, _) => { IsShuttingDown = true; desktop.Shutdown(); }; menu.Add(exit); _tray = new TrayIcon { ToolTipText = host["tray.tooltip"], Menu = menu, IsVisible = true }; _tray.Clicked += (_, _) => ShowWindow(); var icons = new TrayIcons(); TrayIcon.SetIcons(this, icons); icons.Add(_tray); _win.Show(); desktop.Exit += (_, _) => { _win?.StopWork(); _tray?.Dispose(); };
        }
        base.OnFrameworkInitializationCompleted();
    }
    internal void ShowWindow() { if (_win is null) return; if (!_win.IsVisible) _win.Show(); _win.WindowState = WindowState.Normal; _win.WindowState = WindowState.Maximized; _win.Activate(); }
}
public sealed class BarClockHost : ISiaProgramHost
{
    private readonly Dictionary<string, Dictionary<string, string>> _t = new(StringComparer.OrdinalIgnoreCase); private string _l = "ru";
    public BarClockHost(string dir) { foreach (var c in new[] { "ru", "en", "zh" }) { string p = Path.Combine(dir, c + ".json"); if (!File.Exists(p)) continue; try { using var d = JsonDocument.Parse(File.ReadAllText(p)); var t = new Dictionary<string, string>(); foreach (var x in d.RootElement.GetProperty("strings").EnumerateObject()) t[x.Name] = x.Value.GetString() ?? x.Name; _t[c] = t; } catch { } } }
    public string this[string k] { get { if (_t.TryGetValue(_l, out var t) && t.TryGetValue(k, out var v)) return v; if (_t.TryGetValue("ru", out var r) && r.TryGetValue(k, out var f)) return f; return k; } }
    public string ApplicationId => "SiaBarClock"; public string Version => Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.1.27";
    public string BuildMode
    {
        get
        {
#if DEBUG
            return "debug";
#else
            return "release";
#endif
        }
    }
    public string BuildTime => "—"; public string BookNumber => "SiaBarClock"; public string GetText(string k) => this[k]; public string FormatText(string k, params object[] a) { try { return string.Format(CultureInfo.InvariantCulture, this[k], a); } catch { return this[k]; } }
    public void SetLanguage(string l) { l = (l ?? "").ToLowerInvariant(); if (_t.ContainsKey(l)) _l = l; } public string PipeName => "sia.barclock"; public int CommandCount => 0; public event Action<int>? CommandCountChanged { add { } remove { } }
    public string? ExecuteCommand(string cmd) { if (cmd != SiaBuiltInCommands.UpdatesCheck) return null; return BarClockUpdate.TryOpen() ? this["settings.update_started"] : this["settings.update_missing"]; }
    public void WriteLog(string m) { }
}
internal static class BarClockUpdate { public static bool TryOpen() { try { string a = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar); string root = Directory.GetParent(a)?.FullName ?? a; string setup = Path.Combine(root, "SiaSetup-Utils-User.exe"); if (!File.Exists(setup)) return false; System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(setup) { WorkingDirectory = root, UseShellExecute = true }); return true; } catch { return false; } } }
public sealed class MainWindow : SiaShellWindow
{
    private readonly BarClockHost _host; private readonly SevenSegmentDisplay _clock = new() { Width = 760, Height = 190, HorizontalAlignment = HorizontalAlignment.Left }; private readonly TextBlock _date = new(), _weather = new(), _hint = new(); private readonly DispatcherTimer _timer; private System.Net.HttpListener? _http;
    public MainWindow(SiaUiRuntime rt, BarClockHost host) : base(rt)
    {
        _host = host; Width = 1180; Height = 860; MinWidth = 940; MinHeight = 680; Body = BuildBody(); _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; _timer.Tick += (_, _) => Tick(); Opened += async (_, _) => { ApplyTexts(); Tick(); _timer.Start(); StartApi(); await RefreshWeatherAsync(); }; Closing += (_, e) => { if (!App.IsShuttingDown) { e.Cancel = true; Hide(); } };
    }
    protected override void OnRuntimeChanged() { base.OnRuntimeChanged(); ApplyTexts(); }
    private Control BuildBody()
    {
        var root = new StackPanel { Margin = new Thickness(24, 20, 24, 24), Spacing = 12 }; _date.FontSize = 24; _weather.FontSize = 20; _weather.TextWrapping = Avalonia.Media.TextWrapping.Wrap; _hint.FontSize = 17; _hint.TextWrapping = Avalonia.Media.TextWrapping.Wrap; root.Children.Add(_clock); root.Children.Add(_date); root.Children.Add(_weather); root.Children.Add(_hint); return new ScrollViewer { Content = root, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
    }
    private void ApplyTexts() { _hint.Text = _host["main.ready"]; if (string.IsNullOrEmpty(_weather.Text)) _weather.Text = _host["main.weather_wait"]; }
    private void Tick() { var now = DateTime.Now; _clock.Time = now.ToString("HH:mm"); _clock.ColonOn = now.Second % 2 == 0; _date.Text = now.ToString("dddd, d MMMM yyyy", CultureInfo.CurrentCulture); }
    private async Task RefreshWeatherAsync() { try { var w = await WeatherFeed.LoadAsync("http://127.0.0.1:48822", default); _weather.Text = w is null ? _host["main.weather_none"] : $"{w.Temperature} · {w.Condition} · {w.Humidity} · {w.Range} · {w.Wind}"; } catch { _weather.Text = _host["main.weather_none"]; } }
    private void StartApi() { try { _http = new System.Net.HttpListener(); _http.Prefixes.Add("http://127.0.0.1:48892/"); _http.Start(); _ = Task.Run(ApiLoopAsync); } catch { _http = null; } }
    private async Task ApiLoopAsync()
    {
        while (_http is { IsListening: true })
        {
            System.Net.HttpListenerContext ctx; try { ctx = await _http.GetContextAsync(); } catch { break; }
            try { string path = ctx.Request.Url?.AbsolutePath ?? "/"; string body = "{\"ok\":false}"; int code = 404; if (path == "/api/version") { body = new JsonObject { ["program"] = "SiaBarClock", ["version"] = _host.Version }.ToJsonString(); code = 200; } else if (path == "/api/shot") { string pathOut = ctx.Request.QueryString["out"] ?? ""; body = Dispatcher.UIThread.InvokeAsync(() => Shot(pathOut)).GetAwaiter().GetResult().ToJsonString(); code = 200; } byte[] b = Encoding.UTF8.GetBytes(body); ctx.Response.StatusCode = code; ctx.Response.ContentType = "application/json; charset=utf-8"; await ctx.Response.OutputStream.WriteAsync(b); ctx.Response.Close(); } catch { try { ctx.Response.Close(); } catch { } }
        }
    }
    private JsonObject Shot(string path) { try { int w = Math.Max(1, (int)Math.Ceiling(Bounds.Width)), h = Math.Max(1, (int)Math.Ceiling(Bounds.Height)); using var bmp = new RenderTargetBitmap(new PixelSize(w, h), new Vector(96, 96)); bmp.Render(this); string full = Path.GetFullPath(path); Directory.CreateDirectory(Path.GetDirectoryName(full)!); bmp.Save(full); return new JsonObject { ["ok"] = true, ["path"] = full }; } catch (Exception ex) { return new JsonObject { ["ok"] = false, ["error"] = ex.Message }; } }
    public void StopWork() { _timer.Stop(); try { _http?.Stop(); } catch { } _http = null; }
}
