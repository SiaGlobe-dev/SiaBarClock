/* MIT License · Copyright (c) 2026 Elena Me, SiaGlobe, SiaPLC. Source: http://siaplc.ru · Part of SIA GLOBE Ecosystem. · MANIFEST-CODE-MIT */
using System;
using System.IO;
using System.Text;

namespace BarClockAvalonia;

/// <summary>
/// Журнал программы: пишем рядом с exe (SiaBarClock.log), а если папка недоступна —
/// в %LOCALAPPDATA%\SiaBarClock\SiaBarClock.log. Строки с временем до миллисекунд,
/// сразу на диск: журнал нужен, когда программа падает или ведёт себя странно.
/// </summary>
internal static class Log
{
    private static readonly object Gate = new();
    private static string? _path;

    public static string Path_ => _path ?? "";

    public static void Init(string baseDir)
    {
        var candidates = new[]
        {
            System.IO.Path.Combine(baseDir, "SiaBarClock.log"),
            System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SiaBarClock", "SiaBarClock.log")
        };

        foreach (var path in candidates)
        {
            try
            {
                var dir = System.IO.Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                // Первая запись — и проверка, что писать можем.
                File.AppendAllText(path, "", new UTF8Encoding(false));
                _path = path;
                return;
            }
            catch
            {
                // пробуем следующее место
            }
        }
    }

    public static void Write(string message)
    {
        if (_path is null)
        {
            return;
        }

        var line = "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "] " + message + Environment.NewLine;

        lock (Gate)
        {
            try { File.AppendAllText(_path, line, new UTF8Encoding(false)); }
            catch { /* журнал не должен ронять программу */ }
        }
    }
}
