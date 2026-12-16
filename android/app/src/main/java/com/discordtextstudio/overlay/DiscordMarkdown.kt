package com.discordtextstudio.overlay

enum class FormatAction {
    BOLD, ITALIC, BOLD_ITALIC, UNDERLINE, STRIKETHROUGH,
    SPOILER, INLINE_CODE, CODE_BLOCK, DIFF_BLOCK,
    QUOTE, BLOCK_QUOTE, HEADING_1, HEADING_2, SUBTEXT,
    BULLET_LIST, NUMBERED_LIST, FRAME_BOX, CLEAR_FORMATTING
}

enum class AnsiColor(val code: Int) {
    GRAY(30), RED(31), GREEN(32), YELLOW(33),
    BLUE(34), PINK(35), CYAN(36), WHITE(37)
}

enum class UnicodeStyle {
    SMALL_CAPS, SERIF_BOLD, SERIF_ITALIC, MONOSPACE, CIRCLED, WIDE_BRACKETS, JAPANESE_BRACKETS
}

object DiscordMarkdown {
    fun apply(input: String, action: FormatAction): String {
        if (input.isEmpty()) return placeholder(action)
        return when (action) {
            FormatAction.BOLD -> toggleWrap(input, "**", "**")
            FormatAction.ITALIC -> toggleWrap(input, "*", "*")
            FormatAction.BOLD_ITALIC -> toggleWrap(input, "***", "***")
            FormatAction.UNDERLINE -> toggleWrap(input, "__", "__")
            FormatAction.STRIKETHROUGH -> toggleWrap(input, "~~", "~~")
            FormatAction.SPOILER -> toggleWrap(input, "||", "||")
            FormatAction.INLINE_CODE -> if (input.contains('\n')) toggleCodeBlock(input) else toggleWrap(input, "`", "`")
            FormatAction.CODE_BLOCK -> toggleCodeBlock(input)
            FormatAction.DIFF_BLOCK -> wrapDiff(input)
            FormatAction.QUOTE -> toggleLinePrefix(input, "> ")
            FormatAction.BLOCK_QUOTE -> if (input.startsWith(">>> ")) input.removePrefix(">>> ") else ">>> $input"
            FormatAction.HEADING_1 -> toggleHeading(input, "# ")
            FormatAction.HEADING_2 -> toggleHeading(input, "## ")
            FormatAction.SUBTEXT -> toggleHeading(input, "-# ")
            FormatAction.BULLET_LIST -> toggleLinePrefix(input, "- ")
            FormatAction.NUMBERED_LIST -> toggleNumbered(input)
            FormatAction.FRAME_BOX -> "╭────── ✦ ──────╮\n**${input.trim()}**\n╰────── ✦ ──────╯"
            FormatAction.CLEAR_FORMATTING -> stripFormatting(input)
        }
    }

    fun wrapAnsi(text: String, color: AnsiColor, bold: Boolean = true): String {
        var clean = text.trim()
        if (clean.startsWith("```ansi", ignoreCase = true) && clean.endsWith("```")) {
            clean = clean.substring(7, clean.length - 3).trim('\r', '\n')
        }
        clean = Regex("\u001B\\[[0-9;]*m").replace(clean, "")
        val core = clean.ifEmpty { "цветной текст" }
        val codeStr = if (bold) "1;${color.code}" else "${color.code}"
        return "```ansi\n\u001B[${codeStr}m$core\u001B[0m\n```"
    }

    enum class AnsiRainbowPalette(val codes: IntArray) {
        RAINBOW(intArrayOf(31, 33, 32, 36, 34, 35)),
        SUNSET(intArrayOf(31, 33, 35)),
        CYBER(intArrayOf(36, 34, 35)),
        TOXIC(intArrayOf(32, 33, 36))
    }

    fun wrapAnsiRainbow(
        text: String,
        palette: AnsiRainbowPalette = AnsiRainbowPalette.RAINBOW,
        byWord: Boolean = false,
        bold: Boolean = true
    ): String {
        var clean = text
        val trimmed = clean.trim()
        if (trimmed.startsWith("```ansi", ignoreCase = true) && trimmed.endsWith("```")) {
            clean = trimmed.substring(7, trimmed.length - 3).trim('\r', '\n')
        }
        clean = Regex("\u001B\\[[0-9;]*m").replace(clean, "")
        val core = clean.ifBlank { "радужный текст" }
        val colors = palette.codes
        val prefix = if (bold) "1;" else ""
        val sb = StringBuilder(core.length * 8)
        var colorIdx = 0

        if (byWord) {
            var i = 0
            while (i < core.length) {
                if (core[i].isWhitespace()) {
                    sb.append(core[i])
                    i++
                    continue
                }
                val start = i
                while (i < core.length && !core[i].isWhitespace()) i++
                val code = colors[colorIdx % colors.size]
                if (colorIdx > 0) sb.append("\u001B[0m")
                sb.append("\u001B[").append(prefix).append(code).append('m')
                sb.append(core, start, i)
                colorIdx++
            }
        } else {
            var i = 0
            while (i < core.length) {
                val cp = core.codePointAt(i)
                val chLen = Character.charCount(cp)
                if (Character.isWhitespace(cp)) {
                    sb.append(core, i, i + chLen)
                } else {
                    val code = colors[colorIdx % colors.size]
                    if (colorIdx > 0) sb.append("\u001B[0m")
                    sb.append("\u001B[").append(prefix).append(code).append('m')
                    sb.append(core, i, i + chLen)
                    colorIdx++
                }
                i += chLen
            }
        }

        if (colorIdx > 0) sb.append("\u001B[0m")
        return "```ansi\n$sb\n```"
    }

    fun formatTimestamp(offsetMinutes: Long = 0, style: String = "R"): String {
        val unix = System.currentTimeMillis() / 1000L + offsetMinutes * 60L
        return "<t:$unix:$style>"
    }

    fun applyTemplate(templateContent: String, userText: String): String {
        val ts = formatTimestamp(0, "R")
        return if (templateContent.contains("{text}")) {
            val inner = userText.trim().ifEmpty { "Твой текст" }
            templateContent.replace("{text}", inner).replace("{date}", ts)
        } else {
            val rendered = templateContent.replace("{date}", ts)
            if (userText.isBlank()) rendered else "$rendered\n\n$userText"
        }
    }

    fun applyUnicodeStyle(input: String, style: UnicodeStyle): String {
        val text = input.ifEmpty { "Discord Style" }
        return when (style) {
            UnicodeStyle.WIDE_BRACKETS -> "【 ${text.trim()} 】"
            UnicodeStyle.JAPANESE_BRACKETS -> "『 ${text.trim()} 』"
            UnicodeStyle.SMALL_CAPS -> text.map { SMALL_CAPS_MAP[it.lowercaseChar()] ?: it }.joinToString("")
            UnicodeStyle.SERIF_BOLD -> mapAscii(text, 0x1D400, 0x1D41A, 0x1D7CE)
            UnicodeStyle.SERIF_ITALIC -> mapAscii(text, 0x1D434, 0x1D44E, null)
            UnicodeStyle.MONOSPACE -> mapAscii(text, 0x1D670, 0x1D68A, 0x1D7F6)
            UnicodeStyle.CIRCLED -> mapAscii(text, 0x24B6, 0x24D0, 0x2460)
        }
    }

    private fun placeholder(action: FormatAction): String = when (action) {
        FormatAction.BOLD -> "**текст**"
        FormatAction.ITALIC -> "*текст*"
        FormatAction.BOLD_ITALIC -> "***текст***"
        FormatAction.UNDERLINE -> "__текст__"
        FormatAction.STRIKETHROUGH -> "~~текст~~"
        FormatAction.SPOILER -> "||спойлер||"
        FormatAction.INLINE_CODE -> "`код`"
        FormatAction.CODE_BLOCK -> "```\nкод\n```"
        FormatAction.DIFF_BLOCK -> "```diff\n+ добавлено\n- удалено\n```"
        FormatAction.QUOTE -> "> цитата"
        FormatAction.BLOCK_QUOTE -> ">>> цитата"
        FormatAction.HEADING_1 -> "# Заголовок"
        FormatAction.HEADING_2 -> "## Подзаголовок"
        FormatAction.SUBTEXT -> "-# мелкий текст"
        FormatAction.BULLET_LIST -> "- пункт"
        FormatAction.NUMBERED_LIST -> "1. пункт"
        FormatAction.FRAME_BOX -> "╭────── ✦ ──────╮\n**Заголовок**\n╰────── ✦ ──────╯"
        FormatAction.CLEAR_FORMATTING -> ""
    }

    private fun toggleWrap(input: String, prefix: String, suffix: String): String {
        val core = input.trim()
        val lead = input.substring(0, input.length - input.trimStart().length)
        val trail = input.substring(input.trimEnd().length)
        if (core.length >= prefix.length + suffix.length && core.startsWith(prefix) && core.endsWith(suffix)) {
            if (prefix == "*" && core.startsWith("**") && !core.startsWith("***")) {
                return "$lead$prefix$core$suffix$trail"
            }
            return lead + core.substring(prefix.length, core.length - suffix.length) + trail
        }
        return "$lead$prefix$core$suffix$trail"
    }

    private fun toggleCodeBlock(input: String): String {
        val trimmed = input.trim()
        if (trimmed.startsWith("```") && trimmed.endsWith("```") && trimmed.length >= 6) {
            var inner = trimmed.substring(3, trimmed.length - 3)
            val nl = inner.indexOf('\n')
            if (nl >= 0 && !inner.substring(0, nl).trim().contains(' ')) {
                inner = inner.substring(nl + 1)
            }
            return inner.trim('\r', '\n')
        }
        return "```\n$trimmed\n```"
    }

    private fun wrapDiff(input: String): String {
        val lines = input.replace("\r\n", "\n").split('\n').map { line ->
            if (line.isBlank()) line
            else {
                val t = line.trimStart()
                if (t.startsWith('+') || t.startsWith('-') || t.startsWith('!') || t.startsWith('#')) line
                else "+ $line"
            }
        }
        return "```diff\n${lines.joinToString("\n")}\n```"
    }

    private fun toggleLinePrefix(input: String, prefix: String): String {
        val lines = input.replace("\r\n", "\n").split('\n')
        val all = lines.all { it.isBlank() || it.startsWith(prefix) }
        return lines.joinToString("\n") { line ->
            if (line.isBlank()) line
            else if (all) line.removePrefix(prefix) else "$prefix$line"
        }
    }

    private fun toggleHeading(input: String, target: String): String {
        val prefixes = listOf("# ", "## ", "### ", "-# ")
        val lines = input.replace("\r\n", "\n").split('\n')
        val all = lines.all { it.isBlank() || it.startsWith(target) }
        return lines.joinToString("\n") { line ->
            if (line.isBlank()) line
            else if (all) line.removePrefix(target)
            else {
                var stripped = line
                for (p in prefixes) {
                    if (stripped.startsWith(p)) {
                        stripped = stripped.removePrefix(p)
                        break
                    }
                }
                "$target$stripped"
            }
        }
    }

    private fun toggleNumbered(input: String): String {
        val regex = Regex("^\\d+\\.\\s+")
        val lines = input.replace("\r\n", "\n").split('\n')
        val all = lines.all { it.isBlank() || regex.containsMatchIn(it) }
        var n = 1
        return lines.joinToString("\n") { line ->
            if (line.isBlank()) line
            else if (all) regex.replaceFirst(line, "")
            else "${n++}. $line"
        }
    }

    private fun stripFormatting(input: String): String {
        var text = input.replace("\r\n", "\n")
        text = Regex("```[a-zA-Z0-9_-]*\\n?([\\s\\S]*?)```").replace(text) { it.groupValues[1].trim('\n') }
        text = Regex("\u001B\\[[0-9;]*m").replace(text, "")
        repeat(3) {
            text = text.replace("***", "")
                .replace("**", "")
                .replace("__", "")
                .replace("~~", "")
                .replace("||", "")
                .replace("`", "")
        }
        return text.split('\n').joinToString("\n") { line ->
            Regex("^(#{1,3}|-#|>>>|>|-|\\d+\\.)\\s+").replaceFirst(line, "")
        }
    }

    private val SMALL_CAPS_MAP = mapOf(
        'a' to 'ᴀ', 'b' to 'ʙ', 'c' to 'ᴄ', 'd' to 'ᴅ', 'e' to 'ᴇ', 'f' to 'ꜰ', 'g' to 'ɢ',
        'h' to 'ʜ', 'i' to 'ɪ', 'j' to 'ᴊ', 'k' to 'ᴋ', 'l' to 'ʟ', 'm' to 'ᴍ', 'n' to 'ɴ',
        'o' to 'ᴏ', 'p' to 'ᴘ', 'q' to 'ǫ', 'r' to 'ʀ', 's' to 'ꜱ', 't' to 'ᴛ', 'u' to 'ᴜ',
        'v' to 'ᴠ', 'w' to 'ᴡ', 'x' to 'x', 'y' to 'ʏ', 'z' to 'ᴢ',
        'а' to 'ᴀ', 'в' to 'ʙ', 'е' to 'ᴇ', 'к' to 'ᴋ', 'м' to 'ᴍ', 'н' to 'ʜ', 'о' to 'ᴏ',
        'р' to 'ᴘ', 'с' to 'ᴄ', 'т' to 'ᴛ', 'у' to 'ʏ', 'х' to 'х'
    )

    private fun mapAscii(input: String, upperBase: Int, lowerBase: Int, digitBase: Int?): String {
        val sb = StringBuilder()
        for (ch in input) {
            when {
                ch in 'A'..'Z' -> sb.appendCodePoint(upperBase + (ch - 'A'))
                ch in 'a'..'z' -> sb.appendCodePoint(lowerBase + (ch - 'a'))
                digitBase != null && ch in '0'..'9' -> {
                    if (digitBase == 0x2460) {
                        if (ch == '0') sb.append('⓪') else sb.appendCodePoint(0x2460 + (ch - '1'))
                    } else {
                        sb.appendCodePoint(digitBase + (ch - '0'))
                    }
                }
                else -> sb.append(ch)
            }
        }
        return sb.toString()
    }
}
