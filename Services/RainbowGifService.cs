using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WpfColor = System.Windows.Media.Color;
using WpfPoint = System.Windows.Point;
using WpfFontFamily = System.Windows.Media.FontFamily;

namespace DiscordTextStudio.Services;

public static class RainbowGifService
{
    private static readonly string TempGifDir = Path.Combine(Path.GetTempPath(), "DiscordTextStudio");

    public static string GenerateRainbowGifToTempFile(
        string text,
        AnsiRainbowPalette palette = AnsiRainbowPalette.Rainbow,
        bool neonCard = false,
        bool fast = false)
    {
        Directory.CreateDirectory(TempGifDir);
        CleanupOldGifs();

        var bytes = RenderRainbowGifBytes(text, palette, neonCard, fast);
        var filePath = Path.Combine(TempGifDir, $"rainbow_{DateTime.Now:yyyyMMdd_HHmmss_fff}.gif");
        File.WriteAllBytes(filePath, bytes);
        return filePath;
    }

    public static byte[] RenderRainbowGifBytes(
        string text,
        AnsiRainbowPalette palette = AnsiRainbowPalette.Rainbow,
        bool neonCard = false,
        bool fast = false)
    {
        var clean = DiscordMarkdown.StripFormatting(text).Trim();
        if (string.IsNullOrWhiteSpace(clean))
            clean = "Discord Text Studio";

        int frameCount = fast ? 18 : 24;
        ushort delayCs = (ushort)(fast ? 4 : 5); // 40ms or 50ms per frame

        var typeface = new Typeface(new WpfFontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        const double fontSize = 30.0;
        const double maxTextWidth = 680.0;

        var measureFt = CreateFormattedText(clean, typeface, fontSize, maxTextWidth, System.Windows.Media.Brushes.White);
        double padX = neonCard ? 28 : 20;
        double padY = neonCard ? 18 : 14;
        int width = Math.Clamp((int)Math.Ceiling(measureFt.Width) + (int)(padX * 2), 140, 740);
        int height = Math.Clamp((int)Math.Ceiling(measureFt.Height) + (int)(padY * 2), 60, 420);

        var paletteColors = GetGradientColors(palette);
        var encoder = new GifBitmapEncoder();

        var bgBrush = new SolidColorBrush(neonCard ? WpfColor.FromRgb(0x14, 0x16, 0x1D) : WpfColor.FromRgb(0x31, 0x33, 0x38));
        bgBrush.Freeze();

        for (int i = 0; i < frameCount; i++)
        {
            double phase = (double)i / frameCount;
            var rainbowBrush = BuildSeamlessRainbowBrush(paletteColors, phase);

            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                if (neonCard)
                {
                    var outerBg = new SolidColorBrush(WpfColor.FromRgb(0x31, 0x33, 0x38));
                    outerBg.Freeze();
                    dc.DrawRectangle(outerBg, null, new Rect(0, 0, width, height));

                    var borderPen = new System.Windows.Media.Pen(rainbowBrush, 2.2);
                    borderPen.Freeze();
                    dc.DrawRoundedRectangle(bgBrush, borderPen, new Rect(3, 3, width - 6, height - 6), 12, 12);
                }
                else
                {
                    dc.DrawRectangle(bgBrush, null, new Rect(0, 0, width, height));
                }

                var ft = CreateFormattedText(clean, typeface, fontSize, maxTextWidth, rainbowBrush);
                double textX = (width - ft.Width) / 2.0;
                double textY = (height - ft.Height) / 2.0;
                dc.DrawText(ft, new WpfPoint(textX, textY));
            }

            var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(visual);
            rtb.Freeze();
            encoder.Frames.Add(BitmapFrame.Create(rtb));
        }

        using var ms = new MemoryStream();
        encoder.Save(ms);
        var result = PatchGifLoopAndDelay(ms.ToArray(), delayCs);
        DiscordTextStudio.Native.Win32.TrimWorkingSet();
        return result;
    }

    private static FormattedText CreateFormattedText(
        string text,
        Typeface typeface,
        double fontSize,
        double maxWidth,
        System.Windows.Media.Brush foreground)
    {
        var ft = new FormattedText(
            text,
            System.Globalization.CultureInfo.CurrentUICulture,
            System.Windows.FlowDirection.LeftToRight,
            typeface,
            fontSize,
            foreground,
            1.0)
        {
            MaxTextWidth = maxWidth,
            TextAlignment = TextAlignment.Center
        };
        return ft;
    }

    private static WpfColor[] GetGradientColors(AnsiRainbowPalette palette) => palette switch
    {
        AnsiRainbowPalette.Sunset =>
        [
            WpfColor.FromRgb(0xFF, 0x4D, 0x4D),
            WpfColor.FromRgb(0xFF, 0xA6, 0x2B),
            WpfColor.FromRgb(0xFF, 0x5E, 0xB3),
            WpfColor.FromRgb(0xA8, 0x55, 0xF7)
        ],
        AnsiRainbowPalette.Cyber =>
        [
            WpfColor.FromRgb(0x00, 0xF5, 0xD4),
            WpfColor.FromRgb(0x3B, 0x82, 0xF6),
            WpfColor.FromRgb(0xEC, 0x48, 0x99),
            WpfColor.FromRgb(0x8B, 0x5C, 0xF6)
        ],
        AnsiRainbowPalette.Toxic =>
        [
            WpfColor.FromRgb(0x22, 0xC5, 0x5E),
            WpfColor.FromRgb(0xEA, 0xB3, 0x08),
            WpfColor.FromRgb(0x06, 0xB6, 0xD4),
            WpfColor.FromRgb(0x4A, 0xDE, 0x80)
        ],
        _ =>
        [
            WpfColor.FromRgb(0xFF, 0x4B, 0x4B),
            WpfColor.FromRgb(0xFF, 0xB8, 0x33),
            WpfColor.FromRgb(0x4A, 0xDE, 0x80),
            WpfColor.FromRgb(0x22, 0xD3, 0xEE),
            WpfColor.FromRgb(0x60, 0xA5, 0xFA),
            WpfColor.FromRgb(0xE8, 0x79, 0xF9)
        ]
    };

    private static LinearGradientBrush BuildSeamlessRainbowBrush(WpfColor[] colors, double phase)
    {
        var stops = new GradientStopCollection();
        int n = colors.Length;
        for (int i = 0; i <= n; i++)
        {
            var c = colors[i % n];
            stops.Add(new GradientStop(c, (double)i / n));
        }

        var brush = new LinearGradientBrush(stops)
        {
            MappingMode = BrushMappingMode.RelativeToBoundingBox,
            SpreadMethod = GradientSpreadMethod.Repeat,
            StartPoint = new WpfPoint(phase, 0.0),
            EndPoint = new WpfPoint(phase + 1.0, 0.15)
        };
        brush.Freeze();
        return brush;
    }

    private static byte[] PatchGifLoopAndDelay(byte[] gif, ushort delayCs)
    {
        if (gif.Length < 14) return gif;

        int pos = 13;
        if ((gif[10] & 0x80) != 0)
        {
            int gctSize = 3 * (1 << ((gif[10] & 0x07) + 1));
            pos += gctSize;
        }
        if (pos > gif.Length) return gif;

        byte[] netscapeExt =
        [
            0x21, 0xFF, 0x0B,
            (byte)'N', (byte)'E', (byte)'T', (byte)'S', (byte)'C', (byte)'A', (byte)'P', (byte)'E',
            (byte)'2', (byte)'.', (byte)'0',
            0x03, 0x01, 0x00, 0x00, 0x00
        ];

        using var outMs = new MemoryStream(gif.Length + netscapeExt.Length + 256);
        outMs.Write(gif, 0, pos);
        outMs.Write(netscapeExt, 0, netscapeExt.Length);

        // Walk GIF blocks, ensure every frame has a Graphic Control Extension with delayCs
        int p = pos;
        byte delayLo = (byte)(delayCs & 0xFF);
        byte delayHi = (byte)((delayCs >> 8) & 0xFF);
        bool hasGceForNextImage = false;

        while (p < gif.Length)
        {
            byte block = gif[p];
            if (block == 0x3B)
            {
                outMs.WriteByte(0x3B);
                break;
            }

            if (block == 0x21)
            {
                if (p + 2 >= gif.Length) break;
                int start = p;
                byte label = gif[p + 1];
                bool isGce = label == 0xF9 && p + 7 < gif.Length && gif[p + 2] == 0x04;

                p += 2;
                while (p < gif.Length)
                {
                    int subLen = gif[p];
                    p++;
                    if (subLen == 0) break;
                    p += subLen;
                }

                int len = Math.Min(p, gif.Length) - start;
                if (isGce && len >= 8)
                {
                    var gce = new byte[len];
                    Buffer.BlockCopy(gif, start, gce, 0, len);
                    gce[4] = delayLo;
                    gce[5] = delayHi;
                    outMs.Write(gce, 0, len);
                    hasGceForNextImage = true;
                }
                else
                {
                    outMs.Write(gif, start, len);
                }
            }
            else if (block == 0x2C)
            {
                if (!hasGceForNextImage)
                {
                    outMs.Write([0x21, 0xF9, 0x04, 0x04, delayLo, delayHi, 0x00, 0x00], 0, 8);
                }
                hasGceForNextImage = false;

                if (p + 10 >= gif.Length) break;
                int start = p;
                byte packed = gif[p + 9];
                p += 10;
                if ((packed & 0x80) != 0)
                {
                    int lctSize = 3 * (1 << ((packed & 0x07) + 1));
                    p += lctSize;
                }
                if (p >= gif.Length) break;
                p++; // LZW minimum code size
                while (p < gif.Length)
                {
                    int subLen = gif[p];
                    p++;
                    if (subLen == 0) break;
                    p += subLen;
                }

                int len = Math.Min(p, gif.Length) - start;
                outMs.Write(gif, start, len);
            }
            else
            {
                outMs.Write(gif, p, gif.Length - p);
                break;
            }
        }

        return outMs.ToArray();
    }

    private static void CleanupOldGifs()
    {
        try
        {
            var cutoff = DateTime.UtcNow.AddMinutes(-30);
            foreach (var file in Directory.GetFiles(TempGifDir, "rainbow_*.gif"))
            {
                if (File.GetCreationTimeUtc(file) < cutoff)
                    File.Delete(file);
            }
        }
        catch { }
    }
}
