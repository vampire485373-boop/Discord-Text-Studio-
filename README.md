<div align="center">
  <img src="assets/banner.svg" alt="Discord Text Studio Banner" width="100%" />

  <br /><br />

  [![Download Android APK](https://img.shields.io/badge/📥_Скачать_Android_APK-3DDC84?style=for-the-badge&logo=android&logoColor=white)](https://github.com/vampire485373-boop/Discord-Text-Studio-/releases/latest/download/DiscordTextStudio-Android.apk)
  [![Download Windows](https://img.shields.io/badge/📥_Скачать_Windows_EXE-5865F2?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/vampire485373-boop/Discord-Text-Studio-/releases/latest/download/DiscordTextStudio-win-x64.zip)
  [![Web PWA](https://img.shields.io/badge/🌐_Веб_версия_(PWA)-2AA198?style=for-the-badge)](https://vampire485373-boop.github.io/Discord-Text-Studio-/)
  [![Releases](https://img.shields.io/badge/Все_релизы-GitHub-232428?style=for-the-badge&logo=github)](https://github.com/vampire485373-boop/Discord-Text-Studio-/releases)
  [![License](https://img.shields.io/badge/License-Non--Commercial-F2994A?style=for-the-badge)](LICENSE)

  <h3>Быстрое, красивое и умное оформление текста прямо в приложении Discord Desktop + мобильная PWA-версия</h3>
</div>

---

## ✨ Возможности

### 🖥 Windows Desktop (специально для приложения Discord)
- **Авто-панель при выделении текста:** просто выдели любой текст мышкой, двойным кликом или `Ctrl + A` внутри `Discord.exe` / `DiscordPTB` / `DiscordCanary` / `Vesktop` — над курсором сразу появится стеклянная панель оформления (`WS_EX_NOACTIVATE`, без перехвата фокуса).
- **Умное скрытие:** панель мгновенно исчезает, если ты начинаешь печатать, нажимаешь `Enter`, `Backspace`, `Delete`, `Esc`, кликаешь мимо, уходишь из Discord или просто не трогаешь её 5.5 секунд.
- **Прямая замена на месте:** нажми кнопку на панели — программа сама скопирует выделенное, оформит и вставит обратно в Discord (с сохранением твоего буфера обмена).
- **Полноценная Студия с живым предпросмотром:**
  - Точный рендер сообщения в стиле Discord Dark (заголовки, спойлеры, цитаты, ANSI-блоки, Diff-блоки, таймстампы).
  - **Свои пользовательские шаблоны:** создавай собственные макеты с плейсхолдерами `{text}` и `{date}`, чтобы в один клик оборачивать большие тексты и посты!
  - **1-клик «Вставить в Discord»** и **«Взять из ДС»**.

### 📱 Android-приложение (`.apk` с плавающей панелью поверх Discord)
- Нативное Kotlin-приложение в папке [`android/`](android/) — работает в фоне поверх мобильного приложения Discord (`com.discord`).
- Показывает перетаскиваемый плавающий пузырь **`✦`** поверх Discord: по тапу раскрывается панель оформления (Markdown, ANSI-цвета, Diff, Unicode-шрифты, таймстампы и свои шаблоны с `{text}`), которая форматирует выделенный или набранный текст **прямо внутри поля ввода Discord**.
- **Автообновление прямо из приложения (OTA):** начиная с `v1.0.7` APK подписывается постоянным ключом и скачивает/устанавливает обновления прямо внутри приложения без «Конфликта пакетов». *(Если стояла версия `v1.0.6` или ниже — удали её один раз перед установкой `v1.0.7`, дальше всё обновляется поверх.)*
- Скачать готовый **`DiscordTextStudio-Android.apk`** можно на странице [Releases](https://github.com/vampire485373-boop/Discord-Text-Studio-/releases/latest).

### 🌐 Веб / PWA-версия (`docs/`)
- 🔗 **[Открыть веб-версию (GitHub Pages)](https://vampire485373-boop.github.io/Discord-Text-Studio-/)** *(для работы ссылки один раз включи в репозитории: `Settings → Pages → Branch: main → /docs`)*.
- Устанавливается на Android/iOS как приложение («Добавить на экран Домой» / «Установить приложение»).
- Все те же инструменты: Markdown, ANSI-цвета и плашки фона, Diff, таймстампы, Unicode-шрифты, свои шаблоны в `localStorage`, кнопка **«Копировать и открыть Discord»** и **«Поделиться»**.
- *Примечание:* браузерное PWA-приложение не может рисовать системный оверлей поверх других приложений Android (это ограничение ОС для веб-приложений), но в один тап копирует текст и открывает мобильный Discord.

---

## 🎨 Поддерживаемое оформление

| Категория | Что умеет |
|---|---|
| **Базовый Markdown** | **Жирный** `**`, *Курсив* `*`, ***Жирный курсив*** `***`, __Подчёркнутый__ `__`, ~~Зачёркнутый~~ `~~`, \|\|Спойлер\|\| |
| **Заголовки и структура** | `# H1`, `## H2`, `### H3`, `-# мелкий текст`, `> цитата`, `>>> многострочная цитата`, списки (`-`, `1.`), ссылки `[текст](url)` |
| **Код и цветные блоки** | `` `код` ``, ```` ```блок``` ````, **ANSI 8 цветов текста + 5 фонов**, **Diff-блоки** (`+ зелёный`, `- красный`, `! жёлтый`) |
| **Декор и шрифты** | `ᴀʙᴄ SmallCaps`, `𝐀𝐛𝐜 Serif`, `𝐴𝑏𝑐 Italic`, `𝙰𝚋𝚌 Mono`, `Ⓐⓑⓒ Кружки`, `【 Скобки 】`, `『 Уголки 』`, рамки `╔╗`, разделители |
| **Таймстампы** | Динамическое время `<t:unix:R>` («через 2 часа», дата, время) |
| **Сброс формата** | Кнопка `Tx` снимает Markdown, заголовки, списки и ANSI-теги |

---

## ⌨️ Горячие клавиши (по желанию)

Работают **только** когда открыто и активно окно приложения Discord (не мешают другим программам):

| Сочетание | Действие |
|---|---|
| `Alt + D` | Вызвать плавающую панель у курсора вручную |
| `Ctrl + Shift + B` | **Жирный** (`**`) |
| `Ctrl + Shift + I` | *Курсив* (`*`) |
| `Ctrl + Shift + U` | __Подчёркнутый__ (`__`) |
| `Ctrl + Shift + S` | ~~Зачёркнутый~~ (`~~`) |
| `Ctrl + Shift + H` | \|\|Спойлер\|\| (`||`) |
| `Ctrl + Shift + C` | `` `Код` `` |
| `Ctrl + Shift + Q` | `> Цитата` |
| `Ctrl + Shift + 1 / 2 / 3` | `# H1` / `## H2` / `-# мелкий текст` |

---

## 🚀 Сборка и запуск из исходников

Требуется [.NET 9.0 SDK](https://dotnet.microsoft.com/download/dotnet/9.0) (Windows 10/11):

```powershell
git clone https://github.com/vampire485373-boop/Discord-Text-Studio-.git
cd Discord-Text-Studio-
dotnet build -c Release
.\bin\Release\net9.0-windows\DiscordTextStudio.exe
```

После запуска иконка появится в системном трее (правый нижний угол панели задач).

---

## 📄 Лицензия

Код распространяется по лицензии **Source-Available Non-Commercial** ([LICENSE](LICENSE)):
- ✅ Разрешено просматривать, скачивать, собирать и использовать для личных и некоммерческих целей.
- ❌ Запрещена продажа, коммерческое распространение и использование в платных продуктах без письменного согласия автора.

---

## 📁 Структура проекта

```text
DiscordTextStudio/
├── assets/banner.svg               # Баннер репозитория
├── docs/                           # Мобильная PWA-версия (для GitHub Pages)
│   ├── index.html
│   ├── manifest.json
│   ├── sw.js
│   └── icon.svg
├── Native/Win32.cs                 # Win32 хуки, SendInput, буфер обмена
├── Services/
│   ├── DiscordDetector.cs          # Детектор окон Discord Desktop
│   ├── DiscordMarkdown.cs          # Движок разметки, ANSI, Diff, Unicode, шаблонов
│   ├── DiscordPreviewRenderer.cs   # Рендерер предпросмотра для WPF
│   ├── ClipboardFormatter.cs       # Безопасный захват/вставка выделения
│   └── SettingsService.cs          # Сохранение настроек и своих шаблонов
├── UI/
│   ├── FloatingToolbarWindow.xaml  # Плавающая панель у курсора
│   └── StudioWindow.xaml           # Окно Студии и конструктора шаблонов
└── App.xaml.cs                     # Трей, хуки мыши/клавиатуры, одиночный запуск
```
