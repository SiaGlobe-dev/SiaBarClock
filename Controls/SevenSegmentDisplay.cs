/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace BarClockAvalonia.Controls;

/// <summary>
/// 7-сегментное табло HH:MM + мелкие секунды.
///
/// Геометрия сегментов повторяет CSS-кит оригинала (bar-clock-rs/assets/clock.css):
/// цифра — 0.56em в ширину и 1em в высоту, сегменты — те же полигоны.
/// Контрол рисуется в дизайнерских единицах (примерно 1000×260) и
/// масштабируется целиком через Viewbox в MainWindow.axaml.
/// </summary>
public sealed class SevenSegmentDisplay : Control
{
    public static readonly StyledProperty<string> TimeProperty =
        AvaloniaProperty.Register<SevenSegmentDisplay, string>(nameof(Time), "000000");

    public static readonly StyledProperty<bool> ColonOnProperty =
        AvaloniaProperty.Register<SevenSegmentDisplay, bool>(nameof(ColonOn), true);

    public static readonly StyledProperty<bool> ShowOffSegmentsProperty =
        AvaloniaProperty.Register<SevenSegmentDisplay, bool>(nameof(ShowOffSegments), true);

    public static readonly StyledProperty<Color> OnColorProperty =
        AvaloniaProperty.Register<SevenSegmentDisplay, Color>(
            nameof(OnColor), Color.FromRgb(0xFF, 0xD1, 0x66));

    public static readonly StyledProperty<double> BrightnessProperty =
        AvaloniaProperty.Register<SevenSegmentDisplay, double>(nameof(Brightness), 1.0);

    private IBrush _onBrush = new SolidColorBrush(Color.Parse("#FFD166"));
    private IBrush _offBrush = new SolidColorBrush(Color.Parse("#2B1C08"), 0.55);

    private static readonly char[] AllSegments = { 'a', 'b', 'c', 'd', 'e', 'f', 'g' };

    private static readonly Dictionary<char, string> SegmentMap = new()
    {
        ['0'] = "abcdef",
        ['1'] = "bc",
        ['2'] = "abged",
        ['3'] = "abgcd",
        ['4'] = "fbgc",
        ['5'] = "afgcd",
        ['6'] = "afgecd",
        ['7'] = "abc",
        ['8'] = "abcdefg",
        ['9'] = "abcfgd"
    };

    static SevenSegmentDisplay()
    {
        AffectsRender<SevenSegmentDisplay>(
            TimeProperty, ColonOnProperty, ShowOffSegmentsProperty,
            OnColorProperty, BrightnessProperty);
    }

    /// <summary>Шесть цифр без разделителей: HHMMSS.</summary>
    public string Time
    {
        get => GetValue(TimeProperty);
        set => SetValue(TimeProperty, value);
    }

    /// <summary>Горит ли двоеточие (мигает раз в секунду).</summary>
    public bool ColonOn
    {
        get => GetValue(ColonOnProperty);
        set => SetValue(ColonOnProperty, value);
    }

    /// <summary>Показывать погасшие сегменты (тусклые деления).</summary>
    public bool ShowOffSegments
    {
        get => GetValue(ShowOffSegmentsProperty);
        set => SetValue(ShowOffSegmentsProperty, value);
    }

    /// <summary>Цвет горящих сегментов, цифр и двоеточия.</summary>
    public Color OnColor
    {
        get => GetValue(OnColorProperty);
        set => SetValue(OnColorProperty, value);
    }

    /// <summary>Множитель яркости: 1 — как есть, меньше — темнее, больше — ярче.</summary>
    public double Brightness
    {
        get => GetValue(BrightnessProperty);
        set => SetValue(BrightnessProperty, value);
    }

    /// <summary>Пересчитать кисти под текущий цвет и яркость.</summary>
    private void UpdateBrushes()
    {
        var brightness = Math.Clamp(Brightness, 0.05, 2.0);
        var on = ScaleColor(OnColor, brightness);

        _onBrush = new SolidColorBrush(on);
                
        // погасшие — сильно притушенный вариант того же цвета
        _offBrush = new SolidColorBrush(ScaleColor(on, 0.17), 0.55);
    }

    private static Color ScaleColor(Color color, double factor)
    {
        static byte Channel(byte value, double f) =>
            (byte)Math.Clamp(Math.Round(value * f), 0, 255);

        return Color.FromArgb(
            color.A,
            Channel(color.R, factor),
            Channel(color.G, factor),
            Channel(color.B, factor));
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        var w = Bounds.Width;
        var h = Bounds.Height;
        if (w <= 0 || h <= 0)
        {
            return;
        }

        var time = (Time ?? string.Empty).Trim();
        if (time.Length < 6)
        {
            time = time.PadLeft(6, '0');
        }

        UpdateBrushes();

        // раскладка в «em» от высоты цифры
        const double digitScale = 0.56;
        const double marginScale = 0.045;
        const double colonScale = 0.10;
        const double colonMarginScale = 0.05;
        const double secondsScale = 0.55;
        const double secondsGapScale = 0.18;

        var dw = digitScale * h;
        var dm = marginScale * h;
        var groupW = 2 * dw + 4 * dm;

        var colonW = colonScale * h;
        var colonM = colonMarginScale * h;

        var sdw = digitScale * h * secondsScale;
        var sdm = marginScale * h * secondsScale;
        var secGroupW = 2 * sdw + 4 * sdm;
        var secGap = secondsGapScale * h;

        var total = 2 * groupW + colonW + 2 * colonM + secGap + secGroupW;
        var sx = Math.Min(1.0, w / total);
        var left = (w - total * sx) / 2;

        using var _ = context.PushTransform(
            Matrix.CreateScale(sx, 1.0) * Matrix.CreateTranslation(left, 0));

        var x = 0.0;

        DrawGroup(context, time[0], time[1], x, 0, h, dw, dm);
        x += groupW;

        DrawColon(context, x + colonM + colonW / 2, 0, h, colonW);
        x += colonW + 2 * colonM;

        DrawGroup(context, time[2], time[3], x, 0, h, dw, dm);
        x += groupW;

        x += secGap;
        var sh = h * secondsScale;
        var sy = (h - sh) / 2;
        DrawGroup(context, time[4], time[5], x, sy, sh, sdw, sdm);
    }

    private void DrawGroup(
        DrawingContext context,
        char first,
        char second,
        double x,
        double y,
        double h,
        double digitW,
        double margin)
    {
        DrawDigit(context, first, x + margin, y, h, digitW);
        DrawDigit(context, second, x + margin + digitW + 2 * margin, y, h, digitW);
    }

    private void DrawDigit(
        DrawingContext context,
        char digit,
        double x,
        double y,
        double h,
        double w)
    {
        var lit = SegmentMap.TryGetValue(digit, out var map) ? map : string.Empty;

        // погасшие сегменты — видны еле-еле, как на настоящем индикаторе
        if (ShowOffSegments)
        {
            foreach (var segment in AllSegments)
            {
                context.DrawGeometry(_offBrush, null, BuildGeometry(SegmentPoints(segment, x, y, w, h)));
            }
        }

        foreach (var segment in lit)
        {
            var points = SegmentPoints(segment, x, y, w, h);
            var cx = 0.0;
            var cy = 0.0;
            foreach (var p in points)
            {
                cx += p.X;
                cy += p.Y;
            }

            cx /= points.Length;
            cy /= points.Length;

            // мягкое свечение: два чуть увеличенных полигона
            context.DrawGeometry(_onBrush, null, BuildGeometry(points));
        }
    }

    private void DrawColon(DrawingContext context, double cx, double y, double h, double size)
    {
        var gap = 0.36 * h;
        var totalH = size * 2 + gap;
        var top = y + (h - totalH) / 2;
        var radius = size * 0.25;
        var brush = ColonOn ? _onBrush : _offBrush;

        // если погасшие сегменты скрыты, точки в «выключенной» фазе тоже не рисуем
        if (!ColonOn && !ShowOffSegments)
        {
            return;
        }

        var upper = new Rect(cx - size / 2, top, size, size);
        var lower = new Rect(cx - size / 2, top + size + gap, size, size);

        // без свечения/обводки — точки должны быть чистыми
        context.DrawRectangle(brush, null, new RoundedRect(upper, radius));
        context.DrawRectangle(brush, null, new RoundedRect(lower, radius));
    }

    private static Point[] SegmentPoints(char segment, double x, double y, double w, double h)
    {
        // горизонтальные: a (верх), g (середина), d (низ)
        switch (segment)
        {
            case 'a':
                return Horizontal(x, y, w, h, 0.011);
            case 'g':
                return Horizontal(x, y, w, h, 0.456);
            case 'd':
                return Horizontal(x, y, w, h, 0.900);
            case 'f':
                return Vertical(x, y, w, h, 0.078, 0.02);
            case 'b':
                return Vertical(x, y, w, h, 0.078, 0.82);
            case 'e':
                return Vertical(x, y, w, h, 0.522, 0.02);
            case 'c':
                return Vertical(x, y, w, h, 0.522, 0.82);
            default:
                return Array.Empty<Point>();
        }
    }

    private static Point[] Horizontal(double x, double y, double w, double h, double top)
    {
        var left = x + 0.14 * w;
        var sw = 0.72 * w;
        var sh = 0.089 * h;
        var cut = sh / 2.0; // срез ровно 45°
        var t = y + top * h;

        return new[]
        {
            new Point(left, t + sh * 0.5),
            new Point(left + cut, t),
            new Point(left + sw - cut, t),
            new Point(left + sw, t + sh * 0.5),
            new Point(left + sw - cut, t + sh),
            new Point(left + cut, t + sh)
        };
    }

    private static Point[] Vertical(double x, double y, double w, double h, double top, double leftFraction)
    {
        var sw = 0.16 * w;
        var sh = 0.40 * h;
        var cut = sw / 2.0; // срез ровно 45°
        var left = x + leftFraction * w;
        var t = y + top * h;

        return new[]
        {
            new Point(left + sw * 0.5, t),
            new Point(left + sw, t + cut),
            new Point(left + sw, t + sh - cut),
            new Point(left + sw * 0.5, t + sh),
            new Point(left, t + sh - cut),
            new Point(left, t + cut)
        };
    }

    private static Point[] Scale(Point[] points, double cx, double cy, double factor)
    {
        var result = new Point[points.Length];
        for (var i = 0; i < points.Length; i++)
        {
            result[i] = new Point(
                cx + (points[i].X - cx) * factor,
                cy + (points[i].Y - cy) * factor);
        }

        return result;
    }

    private static StreamGeometry BuildGeometry(Point[] points)
    {
        var geometry = new StreamGeometry();
        using var ctx = geometry.Open();
        if (points.Length < 3)
        {
            return geometry;
        }

        ctx.BeginFigure(points[0], true);
        for (var i = 1; i < points.Length; i++)
        {
            ctx.LineTo(points[i]);
        }

        ctx.EndFigure(true);
        return geometry;
    }
}
