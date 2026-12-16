using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DiscordTextStudio.Services;

public enum EventStylePreset
{
    Dispatch,   // Оперативная сводка / Новости (***Заголовок***, -# Мета, *Лид*, >>> Пункты)
    Briefing,   // Брифинг / Приказ / Правила ивента
    Lore,       // Сюжет / Лор / Атмосферный пост
    CustomAi    // По своим правилам / примеру пользователя
}

public sealed record AiFormatResult(bool Success, string Output, string ErrorMessage);

public static partial class EventMasterService
{
    private static readonly HttpClient AiHttp = new() { Timeout = TimeSpan.FromSeconds(45) };

    public static string GetDefaultModel(string provider) => provider switch
    {
        "OpenAI" => "gpt-4o-mini",
        "OpenRouter" => "google/gemini-2.5-flash",
        "DeepSeek" => "deepseek-chat",
        "Groq" => "llama-3.3-70b-versatile",
        "Custom" => "gpt-4o-mini",
        _ => "gemini-2.5-flash"
    };

    public static string GetDefaultEndpoint(string provider, string customEndpoint) => provider switch
    {
        "OpenAI" => "https://api.openai.com/v1/chat/completions",
        "OpenRouter" => "https://openrouter.ai/api/v1/chat/completions",
        "DeepSeek" => "https://api.deepseek.com/v1/chat/completions",
        "Groq" => "https://api.groq.com/openai/v1/chat/completions",
        "Custom" => string.IsNullOrWhiteSpace(customEndpoint)
            ? "http://localhost:11434/v1/chat/completions"
            : customEndpoint.Trim(),
        _ => string.Empty
    };

    public static string AutoFormatEvent(string raw, EventStylePreset preset, bool boldTheses = true)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        var lines = raw.Replace("\r\n", "\n").Split('\n')
            .Select(l => l.TrimEnd())
            .ToList();

        // Find first non-empty line as headline
        int idx = 0;
        while (idx < lines.Count && string.IsNullOrWhiteSpace(lines[idx])) idx++;
        if (idx >= lines.Count) return raw;

        string headline = StripOuterEmphasis(lines[idx].Trim());
        idx++;

        // Collect optional metadata lines (Key: Value) right under headline
        var metaLines = new List<string>();
        while (idx < lines.Count)
        {
            var cur = lines[idx].Trim();
            if (string.IsNullOrWhiteSpace(cur))
            {
                idx++;
                if (metaLines.Count > 0) break;
                continue;
            }
            if (IsMetadataLine(cur))
            {
                metaLines.Add(cur.StartsWith("-#", StringComparison.Ordinal) ? cur[2..].Trim() : cur);
                idx++;
            }
            else
            {
                break;
            }
        }

        // Remaining lines: split into intro lead paragraph (optional) + body items
        while (idx < lines.Count && string.IsNullOrWhiteSpace(lines[idx])) idx++;

        var restLines = lines.Skip(idx).ToList();
        string lead = string.Empty;
        var bodyLines = new List<string>();

        if (restLines.Count > 0)
        {
            // Take first contiguous non-bullet paragraph as lead if there is more text after it
            var firstPara = new List<string>();
            int p = 0;
            bool firstIsBullet = IsBulletLine(restLines[0].TrimStart());
            if (!firstIsBullet)
            {
                while (p < restLines.Count && !string.IsNullOrWhiteSpace(restLines[p]))
                {
                    if (IsBulletLine(restLines[p].TrimStart()) && firstPara.Count > 0) break;
                    firstPara.Add(restLines[p].Trim());
                    p++;
                }
                while (p < restLines.Count && string.IsNullOrWhiteSpace(restLines[p])) p++;

                if (p < restLines.Count)
                {
                    lead = StripOuterEmphasis(string.Join(" ", firstPara));
                    bodyLines.AddRange(restLines.Skip(p));
                }
                else
                {
                    bodyLines.AddRange(restLines);
                }
            }
            else
            {
                bodyLines.AddRange(restLines);
            }
        }

        return BuildFromFields(
            headline,
            string.Join('\n', metaLines),
            lead,
            string.Join('\n', bodyLines),
            preset,
            boldTheses);
    }

    public static string BuildFromFields(
        string headline,
        string metadata,
        string lead,
        string body,
        EventStylePreset preset,
        bool boldTheses = true)
    {
        var sb = new StringBuilder();

        var cleanHead = StripOuterEmphasis((headline ?? string.Empty).Trim());
        if (!string.IsNullOrEmpty(cleanHead))
        {
            switch (preset)
            {
                case EventStylePreset.Briefing:
                    sb.AppendLine($"# {cleanHead}");
                    break;
                case EventStylePreset.Lore:
                    sb.AppendLine($"## *{cleanHead}*");
                    break;
                default:
                    sb.AppendLine($"***{cleanHead}***");
                    break;
            }
        }

        var metaItems = (metadata ?? string.Empty)
            .Replace("\r\n", "\n")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (metaItems.Length > 0)
        {
            sb.AppendLine();
            foreach (var m in metaItems)
            {
                var cleanMeta = m.StartsWith("-#", StringComparison.Ordinal) ? m[2..].Trim() : m;
                if (!string.IsNullOrEmpty(cleanMeta))
                    sb.AppendLine($"-# {cleanMeta}");
            }
        }

        var cleanLead = StripOuterEmphasis((lead ?? string.Empty).Trim());
        if (!string.IsNullOrEmpty(cleanLead))
        {
            sb.AppendLine();
            if (preset == EventStylePreset.Briefing)
                sb.AppendLine($"> {cleanLead}");
            else
                sb.AppendLine($"*{cleanLead}*");
        }

        var rawBody = (body ?? string.Empty).Replace("\r\n", "\n").Trim();
        if (!string.IsNullOrEmpty(rawBody))
        {
            var bodyLines = rawBody.Split('\n');
            var formattedLines = new List<string>(bodyLines.Length);
            foreach (var rawLine in bodyLines)
            {
                var line = rawLine.TrimEnd();
                if (line.StartsWith(">>> ", StringComparison.Ordinal))
                    line = line[4..];
                else if (line.StartsWith("> ", StringComparison.Ordinal))
                    line = line[2..];

                if (boldTheses && !string.IsNullOrWhiteSpace(line))
                    line = BoldThesisPrefix(line);

                formattedLines.Add(line);
            }

            if (preset == EventStylePreset.Briefing)
            {
                sb.AppendLine();
                sb.AppendLine("✦ ────── • ────── ✦");
                foreach (var fl in formattedLines)
                    sb.AppendLine(fl);
            }
            else
            {
                if (formattedLines.Count > 0)
                {
                    if (string.IsNullOrEmpty(cleanLead)) sb.AppendLine();
                    sb.AppendLine($">>> {formattedLines[0]}");
                    for (int i = 1; i < formattedLines.Count; i++)
                        sb.AppendLine(formattedLines[i]);
                }
            }
        }

        return sb.ToString().TrimEnd();
    }

    public static List<string> SplitForDiscord(string text, int maxLen = 1950)
    {
        var result = new List<string>();
        if (string.IsNullOrEmpty(text)) return result;

        var normalized = text.Replace("\r\n", "\n");
        if (normalized.Length <= maxLen)
        {
            result.Add(normalized);
            return result;
        }

        var lines = normalized.Split('\n');
        var current = new StringBuilder();
        bool inMultilineQuote = false;
        bool inCodeFence = false;

        foreach (var rawLine in lines)
        {
            var line = rawLine;

            // If a single line is itself longer than maxLen, split by words
            if (line.Length + 10 > maxLen)
            {
                if (current.Length > 0)
                {
                    if (inCodeFence) current.Append("\n```");
                    result.Add(current.ToString().TrimEnd());
                    current.Clear();
                    if (inCodeFence) current.AppendLine("```");
                    else if (inMultilineQuote) current.Append(">>> ");
                }

                int pos = 0;
                while (pos < line.Length)
                {
                    int take = Math.Min(maxLen - 20, line.Length - pos);
                    if (pos + take < line.Length)
                    {
                        int lastSpace = line.LastIndexOf(' ', pos + take, Math.Min(take, 120));
                        if (lastSpace > pos) take = lastSpace - pos;
                    }
                    var slice = line.Substring(pos, take).TrimStart();
                    if (inMultilineQuote && pos > 0 && !slice.StartsWith(">>> ", StringComparison.Ordinal))
                        slice = ">>> " + slice;
                    result.Add(slice);
                    pos += take;
                    while (pos < line.Length && line[pos] == ' ') pos++;
                }
                continue;
            }

            int projected = current.Length + (current.Length > 0 ? 1 : 0) + line.Length + (inCodeFence ? 4 : 0);
            if (projected > maxLen && current.Length > 0)
            {
                if (inCodeFence) current.Append("\n```");
                result.Add(current.ToString().TrimEnd());
                current.Clear();
                if (inCodeFence) current.AppendLine("```");
                else if (inMultilineQuote && !line.StartsWith(">>> ", StringComparison.Ordinal))
                    current.Append(">>> ");
            }

            if (current.Length > 0 && current[^1] != '\n' && !(inMultilineQuote && current.ToString().EndsWith(">>> ", StringComparison.Ordinal)))
                current.Append('\n');
            current.Append(line);

            var trimmed = line.TrimStart();
            if (trimmed.StartsWith("```", StringComparison.Ordinal))
                inCodeFence = !inCodeFence;
            if (!inCodeFence && trimmed.StartsWith(">>> ", StringComparison.Ordinal))
                inMultilineQuote = true;
        }

        if (current.Length > 0)
            result.Add(current.ToString().TrimEnd());

        return result;
    }

    public static async Task<AiFormatResult> FormatWithAiAsync(
        string rawText,
        EventStylePreset preset,
        bool preserveWords,
        string? customTrainingPrompt,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(rawText))
            return new AiFormatResult(false, string.Empty, "Вставь текст для оформления в редактор.");

        var apiKey = SettingsService.GetAiApiKey();
        var provider = SettingsService.Current.AiProvider;
        var model = string.IsNullOrWhiteSpace(SettingsService.Current.AiModel)
            ? GetDefaultModel(provider)
            : SettingsService.Current.AiModel.Trim();

        if (string.IsNullOrWhiteSpace(apiKey) && !string.Equals(provider, "Custom", StringComparison.OrdinalIgnoreCase))
            return new AiFormatResult(false, string.Empty, "Вставь API-ключ в настройках ИИ-мастера.");

        var systemPrompt = BuildTrainedSystemPrompt(preset, preserveWords, customTrainingPrompt);
        var userPrompt = $"Исходный текст события/ивента:\n\n{rawText.Trim()}";

        try
        {
            if (string.Equals(provider, "Gemini", StringComparison.OrdinalIgnoreCase))
            {
                return await CallGeminiAsync(apiKey, model, systemPrompt, userPrompt, ct);
            }

            var endpoint = GetDefaultEndpoint(provider, SettingsService.Current.AiCustomEndpoint);
            return await CallOpenAiCompatibleAsync(endpoint, apiKey, model, systemPrompt, userPrompt, ct);
        }
        catch (OperationCanceledException)
        {
            return new AiFormatResult(false, string.Empty, "Запрос отменён.");
        }
        catch (Exception ex)
        {
            return new AiFormatResult(false, string.Empty, $"Ошибка запроса ИИ: {ex.Message}");
        }
    }

    private static string BuildTrainedSystemPrompt(EventStylePreset preset, bool preserveWords, string? customTraining)
    {
        var styleDesc = preset switch
        {
            EventStylePreset.Dispatch =>
                "СТИЛЬ: «Оперативная сводка / RP-новости».\n" +
                "- Заголовок в 1–2 строки оформи как `***ЗАГОЛОВОК: краткая суть***`.\n" +
                "- Строки метаданных (Хронометраж/Дата/Сектор/Локация/Источники/Этап/Статус) оформи мелким шрифтом `-# Ключ: значение`.\n" +
                "- Вводный абзац-подводку сделай `*курсивом*`.\n" +
                "- Основную сводку/список деталей оберни в многострочную цитату `>>> ` (начав первый пункт с `>>> — **Тезис:** подробности`, следующие пункты просто `— **Тезис:** подробности`).",
            EventStylePreset.Briefing =>
                "СТИЛЬ: «Брифинг / Приказ / Правила ивента».\n" +
                "- Главный заголовок через `# ...`, подзаголовки через `## ...` или `### ...`.\n" +
                "- Метаданные этапа/времени в `-# ...`.\n" +
                "- Ключевую задачу выдели цитатой `> ...`.\n" +
                "- Пункты целей/условий списком `- **Пункт:** описание`, между секциями разделитель `✦ ────── • ────── ✦`.",
            EventStylePreset.Lore =>
                "СТИЛЬ: «Сюжетный пост / Лор / Атмосфера».\n" +
                "- Заголовок `## *Название*`, подпись сцены `-# Локация • Время`.\n" +
                "- Атмосферное вступление `*курсивом*`, ключевой монолог/архив в `>>> ` цитате, секретные детали (если уместно) в `||спойлере||`.",
            _ =>
                "СТИЛЬ: «Пользовательский / Свободный формат».\n" +
                "- Строго следуй пользовательскому примеру/инструкции ниже, используя чистый и выразительный Discord Markdown."
        };

        var wordRule = preserveWords
            ? "КРИТИЧНО: НЕ переписывай и НЕ сокращай слова автора — сохраняй оригинальный текст максимально дословно, добавляя только Discord-разметку, переносы строк и структуру."
            : "Сохраняй все факты, цифры, имена, даты и смысл без выдумывания, но можешь аккуратно структурировать сырые заметки, заголовки, списки и абзацы.";

        var customBlock = string.IsNullOrWhiteSpace(customTraining)
            ? string.Empty
            : $"\n\nДОПОЛНИТЕЛЬНОЕ ОБУЧЕНИЕ И ПРИМЕР ОТ ПОЛЬЗОВАТЕЛЯ (приоритетно):\n{customTraining.Trim()}";

        return
            "Ты — эксперт-верстальщик ивент-постов, RP-сводок и объявлений для Discord.\n" +
            "Твоя задача — превратить исходный текст пользователя в идеально оформленное сообщение для Discord.\n\n" +
            "ДОПУСТИМЫЙ СИНТАКСИС DISCORD MARKDOWN:\n" +
            "- Заголовки: `# H1`, `## H2`, `### H3`, мелкий приглушённый текст: `-# текст`\n" +
            "- Начертания: `**жирный**`, `*курсив*`, `***жирный курсив***`, `__подчёркнутый__`, `~~зачёркнутый~~`, `||спойлер||`\n" +
            "- Цитаты: `> одна строка`, `>>> многострочная цитата до конца блока`\n" +
            "- Код/блоки: `` `код` ``, ```` ```diff\n+ плюс\n- минус\n``` ```` (не используй HTML-теги вроде <b>, <i>, <br>, BBCode [b] или markdown-разделители `---` — в Discord они не работают!)\n" +
            "- Для красивых разделителей используй `✦ ────── • ────── ✦`.\n\n" +
            "ПРАВИЛА:\n" +
            $"1. {wordRule}\n" +
            "2. Отвечай ТОЛЬКО готовым текстом для вставки в Discord — БЕЗ пояснений, БЕЗ вводных фраз и БЕЗ оборачивания всего ответа в ```markdown.\n" +
            "3. По возможности укладывайся в ~1850 символов (если текст изначально огромный, сохрани всё аккуратно по абзацам, чтобы программа могла разрезать на части).\n\n" +
            styleDesc +
            "\n\nПРИМЕР ИДЕАЛЬНОЙ СВОДКИ:\n" +
            "***ОПЕРАЦИЯ ЗАВЕРШЕНА: Объект взят под контроль***\n\n" +
            "-# Хронометраж: Этап 3 (Итоги)\n" +
            "-# Сектор: Северный периметр\n" +
            "-# Источники: Оперативный штаб\n\n" +
            "*К рассвету активная фаза столкновений завершилась — основные силы перешли к зачистке сектора:*\n" +
            ">>> — **Ключевой итог:** все точки удержания переведены под контроль гарнизона.\n" +
            "— **Состояние отрядов:** основные потери приходятся на первую волну штурма; раненые эвакуированы." +
            customBlock;
    }

    private static async Task<AiFormatResult> CallGeminiAsync(
        string apiKey,
        string model,
        string systemPrompt,
        string userPrompt,
        CancellationToken ct)
    {
        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:generateContent";
        var payload = new
        {
            systemInstruction = new { parts = new[] { new { text = systemPrompt } } },
            contents = new[] { new { role = "user", parts = new[] { new { text = userPrompt } } } },
            generationConfig = new { temperature = 0.35 }
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };
        req.Headers.Add("x-goog-api-key", apiKey);

        using var resp = await AiHttp.SendAsync(req, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            return new AiFormatResult(false, string.Empty, MapHttpError(resp.StatusCode, body));

        using var doc = JsonDocument.Parse(body);
        if (doc.RootElement.TryGetProperty("candidates", out var cands) && cands.GetArrayLength() > 0)
        {
            var cand = cands[0];
            if (cand.TryGetProperty("content", out var content) &&
                content.TryGetProperty("parts", out var parts) &&
                parts.GetArrayLength() > 0 &&
                parts[0].TryGetProperty("text", out var textProp))
            {
                return new AiFormatResult(true, CleanModelOutput(textProp.GetString()), string.Empty);
            }
        }
        return new AiFormatResult(false, string.Empty, "ИИ вернул пустой ответ.");
    }

    private static async Task<AiFormatResult> CallOpenAiCompatibleAsync(
        string endpoint,
        string apiKey,
        string model,
        string systemPrompt,
        string userPrompt,
        CancellationToken ct)
    {
        var payload = new
        {
            model,
            temperature = 0.35,
            messages = new[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userPrompt }
            }
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };
        if (!string.IsNullOrWhiteSpace(apiKey))
            req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);

        using var resp = await AiHttp.SendAsync(req, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            return new AiFormatResult(false, string.Empty, MapHttpError(resp.StatusCode, body));

        using var doc = JsonDocument.Parse(body);
        if (doc.RootElement.TryGetProperty("choices", out var choices) && choices.GetArrayLength() > 0)
        {
            var msg = choices[0].GetProperty("message").GetProperty("content").GetString();
            if (!string.IsNullOrWhiteSpace(msg))
                return new AiFormatResult(true, CleanModelOutput(msg), string.Empty);
        }
        return new AiFormatResult(false, string.Empty, "ИИ вернул пустой ответ.");
    }

    private static string CleanModelOutput(string? raw)
    {
        var s = (raw ?? string.Empty).Trim();
        if (s.StartsWith("```markdown", StringComparison.OrdinalIgnoreCase) && s.EndsWith("```", StringComparison.Ordinal))
            s = s[11..^3].Trim();
        else if (s.StartsWith("```md", StringComparison.OrdinalIgnoreCase) && s.EndsWith("```", StringComparison.Ordinal))
            s = s[5..^3].Trim();
        return s;
    }

    private static string MapHttpError(HttpStatusCode code, string body) => code switch
    {
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "Неверный или заблокированный API-ключ (401/403).",
        HttpStatusCode.TooManyRequests => "Превышен лимит запросов API (429). Подожди немного.",
        HttpStatusCode.NotFound => "Модель или URL API не найден (404). Проверь название модели.",
        _ => $"Ошибка API HTTP {(int)code}: {(body.Length > 140 ? body[..140] + "…" : body)}"
    };

    private static bool IsMetadataLine(string line)
    {
        if (line.StartsWith("-#", StringComparison.Ordinal)) return true;
        if (line.Length > 120 || IsBulletLine(line)) return false;
        int colon = line.IndexOf(':');
        return colon is >= 2 and <= 28 && !line[..colon].Contains('.');
    }

    private static bool IsBulletLine(string line) =>
        line.StartsWith("— ", StringComparison.Ordinal) ||
        line.StartsWith("- ", StringComparison.Ordinal) ||
        line.StartsWith("• ", StringComparison.Ordinal) ||
        line.StartsWith("* ", StringComparison.Ordinal);

    private static string StripOuterEmphasis(string text)
    {
        var t = text.Trim();
        if (t.StartsWith("### ", StringComparison.Ordinal)) t = t[4..].Trim();
        else if (t.StartsWith("## ", StringComparison.Ordinal)) t = t[3..].Trim();
        else if (t.StartsWith("# ", StringComparison.Ordinal)) t = t[2..].Trim();
        if (t.StartsWith("***", StringComparison.Ordinal) && t.EndsWith("***", StringComparison.Ordinal) && t.Length > 6)
            return t[3..^3].Trim();
        if (t.StartsWith("**", StringComparison.Ordinal) && t.EndsWith("**", StringComparison.Ordinal) && t.Length > 4)
            return t[2..^2].Trim();
        if (t.StartsWith("*", StringComparison.Ordinal) && t.EndsWith("*", StringComparison.Ordinal) && t.Length > 2)
            return t[1..^1].Trim();
        return t;
    }

    private static string BoldThesisPrefix(string line)
    {
        var m = ThesisLineRegex().Match(line);
        if (!m.Success) return line;
        var bullet = m.Groups[1].Value;
        var thesis = m.Groups[2].Value.Trim();
        if (thesis.StartsWith("**", StringComparison.Ordinal) || thesis.Length > 65)
            return line;
        var rest = m.Groups[3].Value;
        return $"{bullet}**{thesis}:**{rest}";
    }

    [GeneratedRegex(@"^(\s*(?:—|-|•)\s+)([^:\n]{2,65}):(.*)$")]
    private static partial Regex ThesisLineRegex();
}
