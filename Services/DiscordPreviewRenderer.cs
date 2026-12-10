using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using WpfBrush = System.Windows.Media.Brush;
using WpfColor = System.Windows.Media.Color;
using WpfFontFamily = System.Windows.Media.FontFamily;

namespace DiscordTextStudio.Services;

public static partial class DiscordPreviewRenderer
{
    private static readonly WpfBrush TextNormal = Freeze("#DBDEE1");
    private static readonly WpfBrush TextMuted = Freeze("#949BA4");
    private static readonly WpfBrush CodeBg = Freeze("#1E1F22");
    private static readonly WpfBrush SpoilerBg = Freeze("#1E1F22");
    private static readonly WpfBrush TimestampBg = Freeze("#3E424E");
    private static readonly WpfBrush QuoteBorder = Freeze("#4E5058");
    private static readonly WpfBrush LinkBrush = Freeze("#00A8FC");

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
            FontFamily = new WpfFontFamily("Segoe UI"),
            FontSize = 14,
            Foreground = TextNormal
        };

        if (string.IsNullOrEmpty(markdown))
        {
            var emptyPara = new Paragraph(new Run("Начни печатать слева — здесь появится точный предпросмотр сообщения в Discord...")
            {
                Foreground = TextMuted,
                FontStyle = FontStyles.Italic
            })
            { Margin = new Thickness(0) };
            doc.Blocks.Add(emptyPara);
            return doc;
        }

        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        int i = 0;

        while (i < lines.Length)
        {
            var line = lines[i];

            // Code block ```lang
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
                if (i < lines.Length) i++; // skip closing ```

                var codePara = new Paragraph
                {
                    Background = CodeBg,
                    Padding = new Thickness(10, 8, 10, 8),
                    Margin = new Thickness(0, 4, 0, 4),
                    FontFamily = new WpfFontFamily("Consolas"),
                    FontSize = 13
                };

                var codeContent = string.Join('\n', codeLines);
                if (string.Equals(lang, "ansi", StringComparison.OrdinalIgnoreCase))
                {
                    RenderAnsiInlines(codePara.Inlines, codeContent);
                }
                else if (string.Equals(lang, "diff", StringComparison.OrdinalIgnoreCase))
                {
                    RenderDiffInlines(codePara.Inlines, codeContent);
                }
                else
                {
                    codePara.Inlines.Add(new Run(codeContent) { Foreground = TextNormal });
                }

                doc.Blocks.Add(codePara);
                continue;
            }

            // Multi-line quote >>>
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

            // Single-line quote >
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

            // Headings & Subtext
            var p = new Paragraph { Margin = new Thickness(0, 1, 0, 2) };
            if (line.StartsWith("### ", StringComparison.Ordinal))
            {
                RenderInlineMarkdown(p.Inlines, line[4..], 16, TextNormal, FontWeights.Bold);
            }
            else if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                RenderInlineMarkdown(p.Inlines, line[3..], 19, TextNormal, FontWeights.Bold);
            }
            else if (line.StartsWith("# ", StringComparison.Ordinal))
            {
                RenderInlineMarkdown(p.Inlines, line[2..], 23, TextNormal, FontWeights.Bold);
            }
            else if (line.StartsWith("-# ", StringComparison.Ordinal))
            {
                RenderInlineMarkdown(p.Inlines, line[3..], 12, TextMuted);
            }
            else if (line.StartsWith("- ", StringComparison.Ordinal))
            {
                p.Inlines.Add(new Run("  •  ") { Foreground = TextNormal, FontWeight = FontWeights.Bold });
                RenderInlineMarkdown(p.Inlines, line[2..], 14, TextNormal);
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
        var diffGreen = Freeze("#859900");
        var diffRed = Freeze("#DC322F");
        var diffYellow = Freeze("#B58900");

        var lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var trimmed = line.TrimStart();
            var brush = trimmed.StartsWith('+') ? diffGreen
                : trimmed.StartsWith('-') ? diffRed
                : trimmed.StartsWith('!') ? diffYellow
                : trimmed.StartsWith('#') ? TextMuted
                : TextNormal;

            inlines.Add(new Run(i > 0 ? "\n" + line : line) { Foreground = brush });
        }
    }

    private static void RenderAnsiInlines(InlineCollection inlines, string text)
    {
        // Matches ESC[...m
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
                var segment = text[lastIndex..m.Index];
                inlines.Add(CreateAnsiRun(segment, currentFg, currentBg, isBold, isUnderline));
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
        30 => Freeze("#4F545C"),
        31 => Freeze("#DC322F"),
        32 => Freeze("#859900"),
        33 => Freeze("#B58900"),
        34 => Freeze("#268BD2"),
        35 => Freeze("#D33682"),
        36 => Freeze("#2AA198"),
        37 => Freeze("#FFFFFF"),
        _ => TextNormal
    };

    private static WpfBrush GetAnsiBgBrush(int code) => code switch
    {
        40 => Freeze("#002B36"),
        41 => Freeze("#CB4B16"),
        42 => Freeze("#586E75"),
        43 => Freeze("#657B83"),
        44 => Freeze("#839496"),
        45 => Freeze("#6C71C4"),
        46 => Freeze("#93A1A1"),
        47 => Freeze("#FDF6E3"),
        _ => CodeBg
    };

    private static void RenderInlineMarkdown(
        InlineCollection inlines,
        string text,
        double fontSize,
        WpfBrush defaultFg,
        FontWeight? baseWeight = null)
    {
        var regex = InlineTokenRegex();
        int lastIndex = 0;

        foreach (Match m in regex.Matches(text))
        {
            if (m.Index > lastIndex)
            {
                inlines.Add(new Run(text[lastIndex..m.Index])
                {
                    FontSize = fontSize,
                    Foreground = defaultFg,
                    FontWeight = baseWeight ?? FontWeights.Normal
                });
            }

            if (m.Groups["code"].Success)
            {
                inlines.Add(new Run($" {m.Groups["code"].Value} ")
                {
                    FontFamily = new WpfFontFamily("Consolas"),
                    FontSize = Math.Max(11, fontSize - 1),
                    Background = CodeBg,
                    Foreground = TextNormal
                });
            }
            else if (m.Groups["bolditalic"].Success)
            {
                inlines.Add(new Run(m.Groups["bolditalic"].Value)
                {
                    FontSize = fontSize,
                    Foreground = defaultFg,
                    FontWeight = FontWeights.Bold,
                    FontStyle = FontStyles.Italic
                });
            }
            else if (m.Groups["bold"].Success)
            {
                inlines.Add(new Run(m.Groups["bold"].Value)
                {
                    FontSize = fontSize,
                    Foreground = defaultFg,
                    FontWeight = FontWeights.Bold
                });
            }
            else if (m.Groups["underline"].Success)
            {
                inlines.Add(new Run(m.Groups["underline"].Value)
                {
                    FontSize = fontSize,
                    Foreground = defaultFg,
                    FontWeight = baseWeight ?? FontWeights.Normal,
                    TextDecorations = TextDecorations.Underline
                });
            }
            else if (m.Groups["italic"].Success)
            {
                inlines.Add(new Run(m.Groups["italic"].Value)
                {
                    FontSize = fontSize,
                    Foreground = defaultFg,
                    FontWeight = baseWeight ?? FontWeights.Normal,
                    FontStyle = FontStyles.Italic
                });
            }
            else if (m.Groups["strike"].Success)
            {
                inlines.Add(new Run(m.Groups["strike"].Value)
                {
                    FontSize = fontSize,
                    Foreground = defaultFg,
                    TextDecorations = TextDecorations.Strikethrough
                });
            }
            else if (m.Groups["spoiler"].Success)
            {
                inlines.Add(new Run($" {m.Groups["spoiler"].Value} ")
                {
                    FontSize = fontSize,
                    Background = SpoilerBg,
                    Foreground = TextMuted
                });
            }
            else if (m.Groups["ts"].Success && long.TryParse(m.Groups["ts"].Value, out long unix))
            {
                var dt = DateTimeOffset.FromUnixTimeSeconds(unix).ToLocalTime();
                var style = m.Groups["tsstyle"].Success ? m.Groups["tsstyle"].Value : "f";
                var formatted = style switch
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
            inlines.Add(new Run(text[lastIndex..])
            {
                FontSize = fontSize,
                Foreground = defaultFg,
                FontWeight = baseWeight ?? FontWeights.Normal
            });
        }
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

    [GeneratedRegex(
        @"`(?<code>[^`]+)`|" +
        @"\*\*\*(?<bolditalic>[^*]+)\*\*\*|" +
        @"\*\*(?<bold>[^*]+)\*\*|" +
        @"__(?<underline>[^_]+)__|" +
        @"\*(?<italic>[^*]+)\*|" +
        @"~~(?<strike>[^~]+)~~|" +
        @"\|\|(?<spoiler>[^|]+)\|\||" +
        @"<t:(?<ts>\d+)(?::(?<tsstyle>[tTdDfFR]))?>|" +
        @"\[(?<linktext>[^\]]+)\]\((?<linkurl>[^)]+)\)")]
    private static partial Regex InlineTokenRegex();
}
