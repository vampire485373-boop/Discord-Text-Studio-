using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using WpfBrush = System.Windows.Media.Brush;
using WpfColor = System.Windows.Media.Color;
using WpfFontFamily = System.Windows.Media.FontFamily;
using WpfFontStyle = System.Windows.FontStyle;

namespace DiscordTextStudio.Services;

public static partial class DiscordPreviewRenderer
{
    private static readonly WpfFontFamily SegoeUiFont = new("Segoe UI");
    private static readonly WpfFontFamily ConsolasFont = new("Consolas");

    private static readonly WpfBrush TextNormal = Freeze("#DBDEE1");
    private static readonly WpfBrush TextMuted = Freeze("#949BA4");
    private static readonly WpfBrush CodeBg = Freeze("#1E1F22");
    private static readonly WpfBrush SpoilerBg = Freeze("#1E1F22");
    private static readonly WpfBrush TimestampBg = Freeze("#3E424E");
    private static readonly WpfBrush QuoteBorder = Freeze("#4E5058");
    private static readonly WpfBrush LinkBrush = Freeze("#00A8FC");
    private static readonly WpfBrush DiffGreen = Freeze("#859900");
    private static readonly WpfBrush DiffRed = Freeze("#DC322F");
    private static readonly WpfBrush DiffYellow = Freeze("#B58900");
    private static readonly WpfBrush AnsiGray = Freeze("#4F545C");
    private static readonly WpfBrush AnsiBlue = Freeze("#268BD2");
    private static readonly WpfBrush AnsiPink = Freeze("#D33682");
    private static readonly WpfBrush AnsiCyan = Freeze("#2AA198");
    private static readonly WpfBrush AnsiWhite = Freeze("#FFFFFF");
    private static readonly WpfBrush AnsiBgDarkBlue = Freeze("#002B36");
    private static readonly WpfBrush AnsiBgOrange = Freeze("#CB4B16");
    private static readonly WpfBrush AnsiBgMarble = Freeze("#586E75");
    private static readonly WpfBrush AnsiBgTurquoise = Freeze("#657B83");
    private static readonly WpfBrush AnsiBgGray = Freeze("#839496");
    private static readonly WpfBrush AnsiBgIndigo = Freeze("#6C71C4");
    private static readonly WpfBrush AnsiBgLightGray = Freeze("#93A1A1");
    private static readonly WpfBrush AnsiBgWhite = Freeze("#FDF6E3");

    private static WpfBrush Freeze(string hex)
    {
        var b = new SolidColorBrush((WpfColor)System.Windows.Media.ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }

    public static FlowDocument Render(string markdown)
    {
        var doc = new FlowDocument
        {
            PagePadding = new Thickness(0),
            FontFamily = SegoeUiFont,
            FontSize = 14,
            Foreground = TextNormal
        };

        if (string.IsNullOrEmpty(markdown))
        {
            doc.Blocks.Add(new Paragraph(new Run("Начни печатать слева — здесь появится точный предпросмотр сообщения в Discord...")
            {
                Foreground = TextMuted,
                FontStyle = FontStyles.Italic
            })
            { Margin = new Thickness(0) });
            return doc;
        }

        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        int i = 0;

        while (i < lines.Length)
        {
            var line = lines[i];

            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
            {
                var lang = line.TrimStart()[3..].Trim();
                var codeLines = new List<string>();
                i++;
                while (i < lines.Length && !lines[i].TrimStart().StartsWith("```", StringComparison.Ordinal))
                {
                    codeLines.Add(lines[i]);
                    i++;
                }
                if (i < lines.Length) i++;

                var codePara = new Paragraph
                {
                    Background = CodeBg,
                    Padding = new Thickness(10, 8, 10, 8),
                    Margin = new Thickness(0, 4, 0, 4),
                    FontFamily = ConsolasFont,
                    FontSize = 13
                };

                var codeContent = string.Join('\n', codeLines);
                if (string.Equals(lang, "ansi", StringComparison.OrdinalIgnoreCase))
                    RenderAnsiInlines(codePara.Inlines, codeContent);
                else if (string.Equals(lang, "diff", StringComparison.OrdinalIgnoreCase))
                    RenderDiffInlines(codePara.Inlines, codeContent);
                else
                    codePara.Inlines.Add(new Run(codeContent) { Foreground = TextNormal });

                doc.Blocks.Add(codePara);
                continue;
            }

            if (line.StartsWith(">>> ", StringComparison.Ordinal))
            {
                var quoteText = line[4..] + (i + 1 < lines.Length ? "\n" + string.Join('\n', lines[(i + 1)..]) : "");
                var qp = new Paragraph
                {
                    BorderBrush = QuoteBorder,
                    BorderThickness = new Thickness(3, 0, 0, 0),
                    Padding = new Thickness(10, 2, 0, 2),
                    Margin = new Thickness(0, 2, 0, 2)
                };
                RenderInlineMarkdown(qp.Inlines, quoteText, 14, TextNormal);
                doc.Blocks.Add(qp);
                break;
            }

            if (line.StartsWith("> ", StringComparison.Ordinal))
            {
                var qp = new Paragraph
                {
                    BorderBrush = QuoteBorder,
                    BorderThickness = new Thickness(3, 0, 0, 0),
                    Padding = new Thickness(10, 1, 0, 1),
                    Margin = new Thickness(0, 1, 0, 1)
                };
                RenderInlineMarkdown(qp.Inlines, line[2..], 14, TextNormal);
                doc.Blocks.Add(qp);
                i++;
                continue;
            }

            var p = new Paragraph { Margin = new Thickness(0, 1, 0, 2) };
            var numMatch = NumberedListLineRegex().Match(line);

            if (line.StartsWith("### ", StringComparison.Ordinal))
                RenderInlineMarkdown(p.Inlines, line[4..], 16, TextNormal, FontWeights.Bold);
            else if (line.StartsWith("## ", StringComparison.Ordinal))
                RenderInlineMarkdown(p.Inlines, line[3..], 19, TextNormal, FontWeights.Bold);
            else if (line.StartsWith("# ", StringComparison.Ordinal))
                RenderInlineMarkdown(p.Inlines, line[2..], 23, TextNormal, FontWeights.Bold);
            else if (line.StartsWith("-# ", StringComparison.Ordinal))
                RenderInlineMarkdown(p.Inlines, line[3..], 12, TextMuted);
            else if (line.StartsWith("- ", StringComparison.Ordinal))
            {
                p.Inlines.Add(new Run("  •  ") { Foreground = TextNormal, FontWeight = FontWeights.Bold });
                RenderInlineMarkdown(p.Inlines, line[2..], 14, TextNormal);
            }
            else if (numMatch.Success)
            {
                p.Inlines.Add(new Run($"  {numMatch.Groups[1].Value}. ") { Foreground = TextNormal, FontWeight = FontWeights.SemiBold });
                RenderInlineMarkdown(p.Inlines, line[numMatch.Length..], 14, TextNormal);
            }
            else
            {
                RenderInlineMarkdown(p.Inlines, line, 14, TextNormal);
            }

            doc.Blocks.Add(p);
            i++;
        }

        return doc;
    }

    private static void RenderDiffInlines(InlineCollection inlines, string text)
    {
        var lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var trimmed = line.TrimStart();
            var brush = trimmed.StartsWith('+') ? DiffGreen
                : trimmed.StartsWith('-') ? DiffRed
                : trimmed.StartsWith('!') ? DiffYellow
                : trimmed.StartsWith('#') ? TextMuted
                : TextNormal;

            inlines.Add(new Run(i > 0 ? "\n" + line : line) { Foreground = brush });
        }
    }

    private static void RenderAnsiInlines(InlineCollection inlines, string text)
    {
        var regex = AnsiEscapeRegex();
        int lastIndex = 0;
        WpfBrush currentFg = TextNormal;
        WpfBrush? currentBg = null;
        bool isBold = false;
        bool isUnderline = false;

        foreach (Match m in regex.Matches(text))
        {
            if (m.Index > lastIndex)
            {
                inlines.Add(CreateAnsiRun(text[lastIndex..m.Index], currentFg, currentBg, isBold, isUnderline));
            }

            var codes = m.Groups[1].Value.Split(';', StringSplitOptions.RemoveEmptyEntries);
            if (codes.Length == 0)
            {
                currentFg = TextNormal;
                currentBg = null;
                isBold = false;
                isUnderline = false;
            }
            else
            {
                foreach (var c in codes)
                {
                    if (!int.TryParse(c, out int code)) continue;
                    switch (code)
                    {
                        case 0:
                            currentFg = TextNormal;
                            currentBg = null;
                            isBold = false;
                            isUnderline = false;
                            break;
                        case 1: isBold = true; break;
                        case 4: isUnderline = true; break;
                        case >= 30 and <= 37: currentFg = GetAnsiFgBrush(code); break;
                        case >= 40 and <= 47: currentBg = GetAnsiBgBrush(code); break;
                    }
                }
            }

            lastIndex = m.Index + m.Length;
        }

        if (lastIndex < text.Length)
        {
            inlines.Add(CreateAnsiRun(text[lastIndex..], currentFg, currentBg, isBold, isUnderline));
        }
    }

    private static Run CreateAnsiRun(string text, WpfBrush fg, WpfBrush? bg, bool bold, bool underline)
    {
        var run = new Run(text)
        {
            Foreground = fg,
            FontWeight = bold ? FontWeights.Bold : FontWeights.Normal
        };
        if (bg != null) run.Background = bg;
        if (underline) run.TextDecorations = TextDecorations.Underline;
        return run;
    }

    private static WpfBrush GetAnsiFgBrush(int code) => code switch
    {
        30 => AnsiGray,
        31 => DiffRed,
        32 => DiffGreen,
        33 => DiffYellow,
        34 => AnsiBlue,
        35 => AnsiPink,
        36 => AnsiCyan,
        37 => AnsiWhite,
        _ => TextNormal
    };

    private static WpfBrush GetAnsiBgBrush(int code) => code switch
    {
        40 => AnsiBgDarkBlue,
        41 => AnsiBgOrange,
        42 => AnsiBgMarble,
        43 => AnsiBgTurquoise,
        44 => AnsiBgGray,
        45 => AnsiBgIndigo,
        46 => AnsiBgLightGray,
        47 => AnsiBgWhite,
        _ => CodeBg
    };

    private static void RenderInlineMarkdown(
        InlineCollection inlines,
        string text,
        double fontSize,
        WpfBrush defaultFg,
        FontWeight? weight = null,
        WpfFontStyle? style = null,
        TextDecorationCollection? decorations = null,
        WpfBrush? background = null,
        int depth = 0)
    {
        if (depth > 4)
        {
            inlines.Add(MakeStyledRun(text, fontSize, defaultFg, weight, style, decorations, background));
            return;
        }

        var regex = InlineTokenRegex();
        int lastIndex = 0;

        foreach (Match m in regex.Matches(text))
        {
            if (m.Index > lastIndex)
            {
                inlines.Add(MakeStyledRun(text[lastIndex..m.Index], fontSize, defaultFg, weight, style, decorations, background));
            }

            if (m.Groups["code"].Success)
            {
                inlines.Add(new Run($" {m.Groups["code"].Value} ")
                {
                    FontFamily = ConsolasFont,
                    FontSize = Math.Max(11, fontSize - 1),
                    Background = CodeBg,
                    Foreground = TextNormal
                });
            }
            else if (m.Groups["bolditalic"].Success)
            {
                RenderInlineMarkdown(inlines, m.Groups["bolditalic"].Value, fontSize, defaultFg, FontWeights.Bold, FontStyles.Italic, decorations, background, depth + 1);
            }
            else if (m.Groups["bold"].Success)
            {
                RenderInlineMarkdown(inlines, m.Groups["bold"].Value, fontSize, defaultFg, FontWeights.Bold, style, decorations, background, depth + 1);
            }
            else if (m.Groups["underline"].Success)
            {
                RenderInlineMarkdown(inlines, m.Groups["underline"].Value, fontSize, defaultFg, weight, style, TextDecorations.Underline, background, depth + 1);
            }
            else if (m.Groups["italic"].Success)
            {
                RenderInlineMarkdown(inlines, m.Groups["italic"].Value, fontSize, defaultFg, weight, FontStyles.Italic, decorations, background, depth + 1);
            }
            else if (m.Groups["strike"].Success)
            {
                RenderInlineMarkdown(inlines, m.Groups["strike"].Value, fontSize, defaultFg, weight, style, TextDecorations.Strikethrough, background, depth + 1);
            }
            else if (m.Groups["spoiler"].Success)
            {
                RenderInlineMarkdown(inlines, $" {m.Groups["spoiler"].Value} ", fontSize, TextMuted, weight, style, decorations, SpoilerBg, depth + 1);
            }
            else if (m.Groups["ts"].Success && long.TryParse(m.Groups["ts"].Value, out long unix))
            {
                var dt = DateTimeOffset.FromUnixTimeSeconds(unix).ToLocalTime();
                var tsStyle = m.Groups["tsstyle"].Success ? m.Groups["tsstyle"].Value : "f";
                var formatted = tsStyle switch
                {
                    "t" => dt.ToString("HH:mm"),
                    "T" => dt.ToString("HH:mm:ss"),
                    "d" => dt.ToString("dd.MM.yyyy"),
                    "D" => dt.ToString("d MMMM yyyy"),
                    "R" => FormatRelative(dt),
                    _ => dt.ToString("d MMM yyyy, HH:mm")
                };
                inlines.Add(new Run($" {formatted} ")
                {
                    FontSize = fontSize,
                    Background = TimestampBg,
                    Foreground = TextNormal
                });
            }
            else if (m.Groups["linktext"].Success)
            {
                inlines.Add(new Run(m.Groups["linktext"].Value)
                {
                    FontSize = fontSize,
                    Foreground = LinkBrush,
                    TextDecorations = TextDecorations.Underline
                });
            }

            lastIndex = m.Index + m.Length;
        }

        if (lastIndex < text.Length)
        {
            inlines.Add(MakeStyledRun(text[lastIndex..], fontSize, defaultFg, weight, style, decorations, background));
        }
    }

    private static Run MakeStyledRun(
        string text,
        double fontSize,
        WpfBrush fg,
        FontWeight? weight,
        WpfFontStyle? style,
        TextDecorationCollection? decorations,
        WpfBrush? background)
    {
        var run = new Run(text)
        {
            FontSize = fontSize,
            Foreground = fg,
            FontWeight = weight ?? FontWeights.Normal,
            FontStyle = style ?? FontStyles.Normal
        };
        if (decorations != null) run.TextDecorations = decorations;
        if (background != null) run.Background = background;
        return run;
    }

    private static string FormatRelative(DateTimeOffset dt)
    {
        var diff = dt - DateTimeOffset.Now;
        if (Math.Abs(diff.TotalSeconds) < 60) return "прямо сейчас";
        if (diff.TotalMinutes >= 1 && diff.TotalHours < 1) return $"через {(int)diff.TotalMinutes} мин.";
        if (diff.TotalMinutes <= -1 && diff.TotalHours > -1) return $"{(int)-diff.TotalMinutes} мин. назад";
        if (diff.TotalHours >= 1 && diff.TotalDays < 1) return $"через {(int)diff.TotalHours} ч.";
        if (diff.TotalHours <= -1 && diff.TotalDays > -1) return $"{(int)-diff.TotalHours} ч. назад";
        if (diff.TotalDays >= 1) return $"через {(int)diff.TotalDays} д.";
        return $"{(int)-diff.TotalDays} д. назад";
    }

    [GeneratedRegex(@"\u001b\[([0-9;]*)m")]
    private static partial Regex AnsiEscapeRegex();

    [GeneratedRegex(@"^(\d+)\.\s+")]
    private static partial Regex NumberedListLineRegex();

    [GeneratedRegex(
        @"`(?<code>[^`]+)`|" +
        @"\*\*\*(?<bolditalic>.+?)\*\*\*|" +
        @"\*\*(?<bold>.+?)\*\*(?!\*)|" +
        @"__(?<underline>.+?)__(?!_)|" +
        @"\*(?<italic>.+?)\*(?!\*)|" +
        @"~~(?<strike>.+?)~~|" +
        @"\|\|(?<spoiler>.+?)\|\||" +
        @"<t:(?<ts>\d+)(?::(?<tsstyle>[tTdDfFR]))?>|" +
        @"\[(?<linktext>[^\]]+)\]\((?<linkurl>[^)]+)\)")]
    private static partial Regex InlineTokenRegex();
}
