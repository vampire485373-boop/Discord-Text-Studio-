using System.Text;
using System.Text.RegularExpressions;

namespace DiscordTextStudio.Services;

public enum FormatAction
{
    Bold,
    Italic,
    BoldItalic,
    Underline,
    Strikethrough,
    Spoiler,
    InlineCode,
    CodeBlock,
    Quote,
    BlockQuote,
    Heading1,
    Heading2,
    Heading3,
    Subtext,
    BulletList,
    NumberedList,
    MaskedLink,
    ClearFormatting,
    DiffBlock,
    FrameBox
}

public enum UnicodeTextStyle
{
    SmallCaps,
    SerifBold,
    SerifItalic,
    Monospace,
    Circled,
    WideBrackets,
    JapaneseBrackets
}

public enum AnsiColor
{
    Gray = 30,
    Red = 31,
    Green = 32,
    Yellow = 33,
    Blue = 34,
    Pink = 35,
    Cyan = 36,
    White = 37
}

public enum AnsiBgColor
{
    None = 0,
    FireflyDarkBlue = 40,
    Orange = 41,
    MarbleBlue = 42,
    GreyishTurquoise = 43,
    Gray = 44,
    Indigo = 45,
    LightGray = 46,
    White = 47
}

public enum AnsiRainbowPalette
{
    Rainbow,
    Sunset,
    Cyber,
    Toxic
}

public static partial class DiscordMarkdown
{
    public static string Apply(string input, FormatAction action, string? clipboardHint = null)
    {
        if (string.IsNullOrEmpty(input))
            return action == FormatAction.MaskedLink && IsHttpUrl(clipboardHint)
                ? $"[ссылка]({clipboardHint!.Trim()})"
                : GetEmptyPlaceholder(action);

        return action switch
        {
            FormatAction.Bold => ToggleWrap(input, "**", "**"),
            FormatAction.Italic => ToggleWrap(input, "*", "*"),
            FormatAction.BoldItalic => ToggleWrap(input, "***", "***"),
            FormatAction.Underline => ToggleWrap(input, "__", "__"),
            FormatAction.Strikethrough => ToggleWrap(input, "~~", "~~"),
            FormatAction.Spoiler => ToggleWrap(input, "||", "||"),
            FormatAction.InlineCode => input.Contains('\n') ? ToggleCodeBlock(input) : ToggleWrap(input, "`", "`"),
            FormatAction.CodeBlock => ToggleCodeBlock(input),
            FormatAction.Quote => ToggleLinePrefix(input, "> "),
            FormatAction.BlockQuote => TogglePrefix(input, ">>> "),
            FormatAction.Heading1 => ToggleHeading(input, "# "),
            FormatAction.Heading2 => ToggleHeading(input, "## "),
            FormatAction.Heading3 => ToggleHeading(input, "### "),
            FormatAction.Subtext => ToggleHeading(input, "-# "),
            FormatAction.BulletList => ToggleLinePrefix(input, "- "),
            FormatAction.NumberedList => ToggleNumberedList(input),
            FormatAction.MaskedLink => $"[{input.Trim()}]({(IsHttpUrl(clipboardHint) ? clipboardHint!.Trim() : "https://")})",
            FormatAction.ClearFormatting => StripFormatting(input),
            FormatAction.DiffBlock => WrapDiff(input),
            FormatAction.FrameBox => WrapFrameBox(input),
            _ => input
        };
    }

    private static bool IsHttpUrl(string? text) =>
        !string.IsNullOrWhiteSpace(text) &&
        (text.TrimStart().StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
         text.TrimStart().StartsWith("http://", StringComparison.OrdinalIgnoreCase)) &&
        !text.Contains('\n');

    public static string WrapDiff(string input)
    {
        var lines = input.Replace("\r\n", "\n").Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i])) continue;
            var t = lines[i].TrimStart();
            if (!t.StartsWith('+') && !t.StartsWith('-') && !t.StartsWith('!') && !t.StartsWith('#'))
                lines[i] = "+ " + lines[i];
        }
        return $"```diff\n{string.Join('\n', lines)}\n```";
    }

    public static string WrapFrameBox(string input)
    {
        var clean = input.Trim();
        return $"╭────── ✦ ──────╮\n**{clean}**\n╰────── ✦ ──────╯";
    }

    public static string ApplyTemplate(string templateContent, string userText)
    {
        var nowFormatted = FormatTimestamp(DateTimeOffset.Now, "R");
        if (templateContent.Contains("{text}", StringComparison.Ordinal))
        {
            var inner = string.IsNullOrWhiteSpace(userText) ? "Твой текст здесь" : userText.Trim();
            return templateContent
                .Replace("{text}", inner, StringComparison.Ordinal)
                .Replace("{date}", nowFormatted, StringComparison.Ordinal);
        }

        var result = templateContent.Replace("{date}", nowFormatted, StringComparison.Ordinal);
        return string.IsNullOrWhiteSpace(userText) ? result : $"{result}\n\n{userText}";
    }

    public static string ApplyUnicodeStyle(string input, UnicodeTextStyle style)
    {
        var text = string.IsNullOrEmpty(input) ? "Discord Style" : input;
        return style switch
        {
            UnicodeTextStyle.WideBrackets => $"【 {text.Trim()} 】",
            UnicodeTextStyle.JapaneseBrackets => $"『 {text.Trim()} 』",
            UnicodeTextStyle.SmallCaps => MapChars(text, SmallCapsMap),
            UnicodeTextStyle.SerifBold => MapAsciiRanges(text, 0x1D400, 0x1D41A, 0x1D7CE),
            UnicodeTextStyle.SerifItalic => MapAsciiRanges(text, 0x1D434, 0x1D44E, null),
            UnicodeTextStyle.Monospace => MapAsciiRanges(text, 0x1D670, 0x1D68A, 0x1D7F6),
            UnicodeTextStyle.Circled => MapAsciiRanges(text, 0x24B6, 0x24D0, 0x2460),
            _ => text
        };
    }

    private static readonly Dictionary<char, char> SmallCapsMap = new()
    {
        ['a'] = 'ᴀ', ['b'] = 'ʙ', ['c'] = 'ᴄ', ['d'] = 'ᴅ', ['e'] = 'ᴇ', ['f'] = 'ꜰ', ['g'] = 'ɢ',
        ['h'] = 'ʜ', ['i'] = 'ɪ', ['j'] = 'ᴊ', ['k'] = 'ᴋ', ['l'] = 'ʟ', ['m'] = 'ᴍ', ['n'] = 'ɴ',
        ['o'] = 'ᴏ', ['p'] = 'ᴘ', ['q'] = 'ǫ', ['r'] = 'ʀ', ['s'] = 'ꜱ', ['t'] = 'ᴛ', ['u'] = 'ᴜ',
        ['v'] = 'ᴠ', ['w'] = 'ᴡ', ['x'] = 'x', ['y'] = 'ʏ', ['z'] = 'ᴢ',
        ['а'] = 'ᴀ', ['в'] = 'ʙ', ['е'] = 'ᴇ', ['к'] = 'ᴋ', ['м'] = 'ᴍ', ['н'] = 'ʜ', ['о'] = 'ᴏ',
        ['р'] = 'ᴘ', ['с'] = 'ᴄ', ['т'] = 'ᴛ', ['у'] = 'ʏ', ['х'] = 'х'
    };

    private static string MapChars(string input, Dictionary<char, char> map)
    {
        var sb = new StringBuilder(input.Length);
        foreach (char ch in input)
        {
            var lower = char.ToLowerInvariant(ch);
            sb.Append(map.TryGetValue(lower, out var mapped) ? mapped : ch);
        }
        return sb.ToString();
    }

    private static string MapAsciiRanges(string input, int upperBase, int lowerBase, int? digitBase)
    {
        var sb = new StringBuilder(input.Length * 2);
        foreach (char ch in input)
        {
            if (ch is >= 'A' and <= 'Z')
                sb.Append(char.ConvertFromUtf32(upperBase + (ch - 'A')));
            else if (ch is >= 'a' and <= 'z')
                sb.Append(char.ConvertFromUtf32(lowerBase + (ch - 'a')));
            else if (digitBase.HasValue && ch is >= '0' and <= '9')
            {
                if (digitBase.Value == 0x2460)
                    sb.Append(ch == '0' ? "⓪" : char.ConvertFromUtf32(0x2460 + (ch - '1')));
                else
                    sb.Append(char.ConvertFromUtf32(digitBase.Value + (ch - '0')));
            }
            else
                sb.Append(ch);
        }
        return sb.ToString();
    }

    private static string StripAnsiWrapper(string text, bool stripCodeBlock)
    {
        var cleanText = text;
        if (stripCodeBlock)
        {
            var trimmed = cleanText.Trim();
            if (trimmed.StartsWith("```ansi", StringComparison.OrdinalIgnoreCase) && trimmed.EndsWith("```", StringComparison.Ordinal))
            {
                cleanText = trimmed[7..^3].Trim('\r', '\n');
            }
        }
        return AnsiCodeRegex().Replace(cleanText, string.Empty);
    }

    public static string WrapAnsi(string text, AnsiColor fg, AnsiBgColor bg = AnsiBgColor.None, bool bold = false, bool underline = false, bool wrapInCodeBlock = true)
    {
        var cleanText = StripAnsiWrapper(text, wrapInCodeBlock);

        var codes = new List<string>();
        if (bold) codes.Add("1");
        if (underline) codes.Add("4");
        if (bg != AnsiBgColor.None) codes.Add(((int)bg).ToString());
        codes.Add(((int)fg).ToString());

        var colored = $"\u001b[{string.Join(';', codes)}m{cleanText}\u001b[0m";
        if (!wrapInCodeBlock) return colored;

        return $"```ansi\n{colored}\n```";
    }

    public static int[] GetRainbowPaletteCodes(AnsiRainbowPalette palette) => palette switch
    {
        AnsiRainbowPalette.Sunset => [31, 33, 35],
        AnsiRainbowPalette.Cyber => [36, 34, 35],
        AnsiRainbowPalette.Toxic => [32, 33, 36],
        _ => [31, 33, 32, 36, 34, 35]
    };

    public static string WrapAnsiRainbow(
        string text,
        AnsiRainbowPalette palette = AnsiRainbowPalette.Rainbow,
        bool byWord = false,
        bool bold = true,
        bool underline = false,
        bool wrapInCodeBlock = true)
    {
        var cleanText = StripAnsiWrapper(text, wrapInCodeBlock);
        if (string.IsNullOrWhiteSpace(cleanText))
            cleanText = "Радужный текст";

        var colors = GetRainbowPaletteCodes(palette);
        var stylePrefix = (bold ? "1;" : "") + (underline ? "4;" : "");
        var sb = new System.Text.StringBuilder(cleanText.Length * 12);
        int colorIdx = 0;

        if (byWord)
        {
            int i = 0;
            while (i < cleanText.Length)
            {
                if (char.IsWhiteSpace(cleanText[i]))
                {
                    sb.Append(cleanText[i]);
                    i++;
                    continue;
                }

                int start = i;
                while (i < cleanText.Length && !char.IsWhiteSpace(cleanText[i]))
                    i++;

                int code = colors[colorIdx % colors.Length];
                if (colorIdx > 0) sb.Append("\u001b[0m");
                sb.Append($"\u001b[{stylePrefix}{code}m");
                sb.Append(cleanText, start, i - start);
                colorIdx++;
            }
        }
        else
        {
            foreach (var rune in cleanText.EnumerateRunes())
            {
                if (System.Text.Rune.IsWhiteSpace(rune))
                {
                    sb.Append(rune.ToString());
                    continue;
                }

                int code = colors[colorIdx % colors.Length];
                if (colorIdx > 0) sb.Append("\u001b[0m");
                sb.Append($"\u001b[{stylePrefix}{code}m");
                sb.Append(rune.ToString());
                colorIdx++;
            }
        }

        if (colorIdx > 0) sb.Append("\u001b[0m");
        var colored = sb.ToString();
        return wrapInCodeBlock ? $"```ansi\n{colored}\n```" : colored;
    }

    public static string FormatTimestamp(DateTimeOffset dateTime, string style = "R")
    {
        var unix = dateTime.ToUnixTimeSeconds();
        return $"<t:{unix}:{style}>";
    }

    private static string GetEmptyPlaceholder(FormatAction action) => action switch
    {
        FormatAction.Bold => "**текст**",
        FormatAction.Italic => "*текст*",
        FormatAction.BoldItalic => "***текст***",
        FormatAction.Underline => "__текст__",
        FormatAction.Strikethrough => "~~текст~~",
        FormatAction.Spoiler => "||спойлер||",
        FormatAction.InlineCode => "`код`",
        FormatAction.CodeBlock => "```\nкод\n```",
        FormatAction.Quote => "> цитата",
        FormatAction.BlockQuote => ">>> цитата",
        FormatAction.Heading1 => "# Заголовок",
        FormatAction.Heading2 => "## Подзаголовок",
        FormatAction.Heading3 => "### Секция",
        FormatAction.Subtext => "-# мелкий текст",
        FormatAction.BulletList => "- пункт",
        FormatAction.NumberedList => "1. пункт",
        FormatAction.MaskedLink => "[текст](https://)",
        _ => string.Empty
    };

    private static string ToggleWrap(string input, string prefix, string suffix)
    {
        var leading = input[..(input.Length - input.TrimStart().Length)];
        var trailing = input[(input.TrimEnd().Length)..];
        var core = input.Trim();

        if (core.Length >= prefix.Length + suffix.Length &&
            core.StartsWith(prefix, StringComparison.Ordinal) &&
            core.EndsWith(suffix, StringComparison.Ordinal))
        {
            // Avoid unwrapping ** as * if it's actually **
            if (prefix == "*" && core.StartsWith("**", StringComparison.Ordinal) && !core.StartsWith("***", StringComparison.Ordinal))
            {
                return $"{leading}{prefix}{core}{suffix}{trailing}";
            }

            var unwrapped = core[prefix.Length..(core.Length - suffix.Length)];
            return $"{leading}{unwrapped}{trailing}";
        }

        return $"{leading}{prefix}{core}{suffix}{trailing}";
    }

    private static string ToggleCodeBlock(string input)
    {
        var trimmed = input.Trim();
        if (trimmed.StartsWith("```", StringComparison.Ordinal) && trimmed.EndsWith("```", StringComparison.Ordinal) && trimmed.Length >= 6)
        {
            var inner = trimmed[3..^3];
            var firstNewline = inner.IndexOf('\n');
            if (firstNewline >= 0)
            {
                var langLine = inner[..firstNewline].Trim();
                if (!langLine.Contains(' '))
                    inner = inner[(firstNewline + 1)..];
            }
            return inner.Trim('\r', '\n');
        }

        return $"```\n{trimmed}\n```";
    }

    private static string TogglePrefix(string input, string prefix)
    {
        var trimmedStart = input.TrimStart();
        if (trimmedStart.StartsWith(prefix, StringComparison.Ordinal))
        {
            var leading = input[..(input.Length - trimmedStart.Length)];
            return leading + trimmedStart[prefix.Length..];
        }
        return prefix + input;
    }

    private static string ToggleHeading(string input, string targetPrefix)
    {
        var lines = input.Replace("\r\n", "\n").Split('\n');
        string[] headingPrefixes = ["# ", "## ", "### ", "-# "];

        var allHaveTarget = lines.All(l => string.IsNullOrWhiteSpace(l) || l.StartsWith(targetPrefix, StringComparison.Ordinal));
        var sb = new StringBuilder();

        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (!string.IsNullOrWhiteSpace(line))
            {
                if (allHaveTarget)
                {
                    line = line[targetPrefix.Length..];
                }
                else
                {
                    foreach (var hp in headingPrefixes)
                    {
                        if (line.StartsWith(hp, StringComparison.Ordinal))
                        {
                            line = line[hp.Length..];
                            break;
                        }
                    }
                    line = targetPrefix + line;
                }
            }

            if (i > 0) sb.Append('\n');
            sb.Append(line);
        }

        return sb.ToString();
    }

    private static string ToggleLinePrefix(string input, string prefix)
    {
        var lines = input.Replace("\r\n", "\n").Split('\n');
        var allPrefixed = lines.All(l => string.IsNullOrWhiteSpace(l) || l.StartsWith(prefix, StringComparison.Ordinal));

        for (int i = 0; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i])) continue;
            lines[i] = allPrefixed ? lines[i][prefix.Length..] : prefix + lines[i];
        }

        return string.Join('\n', lines);
    }

    private static string ToggleNumberedList(string input)
    {
        var lines = input.Replace("\r\n", "\n").Split('\n');
        var regex = NumberedPrefixRegex();
        var allNumbered = lines.All(l => string.IsNullOrWhiteSpace(l) || regex.IsMatch(l));

        int num = 1;
        for (int i = 0; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i])) continue;
            if (allNumbered)
            {
                lines[i] = regex.Replace(lines[i], string.Empty, 1);
            }
            else
            {
                lines[i] = $"{num}. {lines[i]}";
                num++;
            }
        }
        return string.Join('\n', lines);
    }

    public static string StripFormatting(string input)
    {
        if (string.IsNullOrEmpty(input)) return input;
        var text = input.Replace("\r\n", "\n");

        // Strip ```lang ... ``` blocks
        text = CodeBlockRegex().Replace(text, m => m.Groups[1].Value.Trim('\n'));
        // Strip ANSI escape codes
        text = AnsiCodeRegex().Replace(text, string.Empty);
        // Strip inline wrappers (repeatedly in case of nesting like ***bolditalic***)
        for (int pass = 0; pass < 3; pass++)
        {
            text = text.Replace("***", string.Empty)
                       .Replace("**", string.Empty)
                       .Replace("__", string.Empty)
                       .Replace("~~", string.Empty)
                       .Replace("||", string.Empty)
                       .Replace("`", string.Empty);
        }
        // Strip line prefixes
        var lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            lines[i] = LinePrefixRegex().Replace(lines[i], string.Empty);
        }
        return string.Join('\n', lines);
    }

    [GeneratedRegex(@"^\d+\.\s+")]
    private static partial Regex NumberedPrefixRegex();

    [GeneratedRegex(@"```[a-zA-Z0-9_-]*\n?([\s\S]*?)```")]
    private static partial Regex CodeBlockRegex();

    [GeneratedRegex(@"\u001b\[[0-9;]*m")]
    private static partial Regex AnsiCodeRegex();

    [GeneratedRegex(@"^(#{1,3}|-#|>>>|>|-|\d+\.)\s+")]
    private static partial Regex LinePrefixRegex();
}
