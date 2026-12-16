package com.discordtextstudio.overlay

import android.Manifest
import android.content.ClipData
import android.content.ClipboardManager
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.graphics.BitmapShader
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.Paint
import android.graphics.Shader
import android.graphics.Typeface
import android.graphics.drawable.GradientDrawable
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.provider.Settings
import android.text.Editable
import android.text.SpannableStringBuilder
import android.text.Spanned
import android.text.TextWatcher
import android.text.style.StyleSpan
import android.util.Base64
import android.view.Gravity
import android.view.HapticFeedbackConstants
import android.view.View
import android.view.ViewGroup.LayoutParams.MATCH_PARENT
import android.view.ViewGroup.LayoutParams.WRAP_CONTENT
import android.view.animation.DecelerateInterpolator
import android.widget.Button
import android.widget.EditText
import android.widget.FrameLayout
import android.widget.HorizontalScrollView
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.Switch
import android.widget.TextView
import android.widget.Toast
import androidx.activity.result.contract.ActivityResultContracts
import androidx.appcompat.app.AlertDialog
import androidx.appcompat.app.AppCompatActivity
import androidx.core.app.ActivityCompat
import androidx.core.content.ContextCompat
import androidx.core.content.FileProvider
import org.json.JSONObject
import java.io.ByteArrayOutputStream
import java.io.File
import java.io.FileOutputStream
import java.net.HttpURLConnection
import java.net.URL
import kotlin.concurrent.thread

class MainActivity : AppCompatActivity() {

    private lateinit var headerOverlayPill: TextView
    private lateinit var headerAccessPill: TextView

    private lateinit var overlayStatus: TextView
    private lateinit var accessStatus: TextView
    private lateinit var toggleServiceBtn: Button
    private lateinit var updateBtn: Button

    private lateinit var editorInput: EditText
    private lateinit var livePreviewBody: TextView
    private lateinit var editorAvatarImg: ImageView
    private lateinit var editorAvatarInitials: TextView
    private lateinit var editorNameView: TextView
    private lateinit var editorAppBadge: TextView

    private lateinit var templatesContainer: LinearLayout

    private lateinit var profileAvatarImg: ImageView
    private lateinit var profileAvatarInitials: TextView
    private lateinit var profileNameView: TextView
    private lateinit var profileAppBadge: TextView

    private val tabContainers = mutableListOf<View>()
    private val navButtons = mutableListOf<TextView>()
    private var currentTabIndex = 0

    private val pickAvatarLauncher = registerForActivityResult(ActivityResultContracts.GetContent()) { uri: Uri? ->
        if (uri == null) return@registerForActivityResult
        try {
            val stream = contentResolver.openInputStream(uri) ?: return@registerForActivityResult
            val raw = BitmapFactory.decodeStream(stream)
            stream.close()
            if (raw != null) {
                val scaled = Bitmap.createScaledBitmap(raw, 128, 128, true)
                val out = ByteArrayOutputStream()
                scaled.compress(Bitmap.CompressFormat.JPEG, 85, out)
                val b64 = Base64.encodeToString(out.toByteArray(), Base64.NO_WRAP)
                val curr = TemplateStore.getProfile(this)
                TemplateStore.saveProfile(this, curr.copy(avatarBase64 = b64))
                refreshProfileViews()
            }
        } catch (_: Exception) {
            Toast.makeText(this, "Не удалось загрузить картинку", Toast.LENGTH_SHORT).show()
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)

        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU &&
            ContextCompat.checkSelfPermission(this, Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED
        ) {
            ActivityCompat.requestPermissions(this, arrayOf(Manifest.permission.POST_NOTIFICATIONS), 100)
        }

        val rootLayout = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setBackgroundColor(Color.parseColor("#121317"))
        }

        // Top Compact Hero Header
        val verName = runCatching { packageManager.getPackageInfo(packageName, 0).versionName }.getOrNull() ?: "1.0.3"
        val header = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
            setPadding(dp(16), dp(14), dp(16), dp(12))
            background = GradientDrawable().apply {
                setColor(Color.parseColor("#1A1C22"))
            }
        }
        val logo = TextView(this).apply {
            text = "✦"
            textSize = 18f
            setTextColor(Color.WHITE)
            gravity = Gravity.CENTER
            background = GradientDrawable(
                GradientDrawable.Orientation.TL_BR,
                intArrayOf(Color.parseColor("#5865F2"), Color.parseColor("#2AA198"))
            ).apply { cornerRadius = dp(10).toFloat() }
            layoutParams = LinearLayout.LayoutParams(dp(36), dp(36)).apply { marginEnd = dp(10) }
        }
        val titleCol = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            layoutParams = LinearLayout.LayoutParams(0, WRAP_CONTENT, 1f)
        }
        titleCol.addView(TextView(this).apply {
            text = "Discord Text Studio"
            textSize = 16.5f
            setTypeface(null, Typeface.BOLD)
            setTextColor(Color.WHITE)
        })
        titleCol.addView(TextView(this).apply {
            text = "v$verName • Android Studio & Overlay"
            textSize = 11.5f
            setTextColor(Color.parseColor("#949BA4"))
        })

        val pillsCol = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL }
        headerOverlayPill = makeStatusPill("Оверлей")
        headerAccessPill = makeStatusPill("Доступ")
        pillsCol.addView(headerOverlayPill)
        pillsCol.addView(headerAccessPill)

        header.addView(logo)
        header.addView(titleCol)
        header.addView(pillsCol)
        rootLayout.addView(header)

        // Content Frame
        val contentFrame = FrameLayout(this).apply {
            layoutParams = LinearLayout.LayoutParams(MATCH_PARENT, 0, 1f)
        }

        val tab1 = wrapScrollPage(buildOverlayTab())
        val tab2 = wrapScrollPage(buildEditorTab())
        val tab3 = wrapScrollPage(buildTemplatesTab())
        val tab4 = wrapScrollPage(buildProfileTab())

        tabContainers.addAll(listOf(tab1, tab2, tab3, tab4))
        tabContainers.forEachIndexed { idx, v ->
            v.visibility = if (idx == 0) View.VISIBLE else View.GONE
            contentFrame.addView(v, MATCH_PARENT, MATCH_PARENT)
        }
        rootLayout.addView(contentFrame)

        // Bottom Navigation Bar
        val bottomNav = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            setPadding(dp(10), dp(8), dp(10), dp(10))
            background = GradientDrawable().apply {
                setColor(Color.parseColor("#181A20"))
                setStroke(dp(1), Color.parseColor("#1AFFFFFF"))
            }
        }
        val navLabels = listOf("🚀 Оверлей", "✏ Редактор", "📑 Шаблоны", "👤 Профиль")
        navLabels.forEachIndexed { idx, label ->
            val btn = TextView(this).apply {
                text = label
                textSize = 12f
                gravity = Gravity.CENTER
                setPadding(dp(4), dp(10), dp(4), dp(10))
                layoutParams = LinearLayout.LayoutParams(0, WRAP_CONTENT, 1f).apply {
                    marginStart = dp(3)
                    marginEnd = dp(3)
                }
                setOnClickListener { v ->
                    v.performHapticFeedback(HapticFeedbackConstants.KEYBOARD_TAP)
                    switchTab(idx)
                }
            }
            navButtons.add(btn)
            bottomNav.addView(btn)
        }
        rootLayout.addView(bottomNav)

        setContentView(rootLayout)
        updateNavStyles()
        refreshProfileViews()
        refreshTemplates()
    }

    override fun onResume() {
        super.onResume()
        refreshStatus()
    }

    private fun switchTab(index: Int) {
        if (index == currentTabIndex) return
        tabContainers[currentTabIndex].visibility = View.GONE
        currentTabIndex = index
        val target = tabContainers[index]
        target.visibility = View.VISIBLE
        target.alpha = 0f
        target.translationY = dp(12).toFloat()
        target.animate()
            .alpha(1f)
            .translationY(0f)
            .setDuration(180)
            .setInterpolator(DecelerateInterpolator())
            .start()
        updateNavStyles()
    }

    private fun updateNavStyles() {
        navButtons.forEachIndexed { idx, btn ->
            val active = idx == currentTabIndex
            btn.setTextColor(Color.parseColor(if (active) "#FFFFFF" else "#949BA4"))
            btn.setTypeface(null, if (active) Typeface.BOLD else Typeface.NORMAL)
            btn.background = GradientDrawable().apply {
                setColor(Color.parseColor(if (active) "#5865F2" else "#00000000"))
                cornerRadius = dp(10).toFloat()
            }
        }
    }

    private fun buildOverlayTab(): LinearLayout {
        val col = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }

        val permCard = makeCard()
        permCard.addView(makeSectionTitle("1. Разрешения поверх Discord"))
        overlayStatus = TextView(this).apply { textSize = 13.5f; setPadding(0, dp(6), 0, dp(6)) }
        permCard.addView(overlayStatus)
        permCard.addView(makeButton("Разрешить «Поверх других окон»", "#2B2D31") {
            startActivity(Intent(Settings.ACTION_MANAGE_OVERLAY_PERMISSION, Uri.parse("package:$packageName")))
        })

        accessStatus = TextView(this).apply { textSize = 13.5f; setPadding(0, dp(12), 0, dp(6)) }
        permCard.addView(accessStatus)
        permCard.addView(makeButton("Включить «Спец. возможности»", "#2B2D31") {
            startActivity(Intent(Settings.ACTION_ACCESSIBILITY_SETTINGS))
        })

        permCard.addView(TextView(this).apply {
            text = "Android 13–15: если пишет «Доступ ограничен», нажми кнопку ниже → ⋮ в углу → «Разрешить ограниченные настройки»."
            textSize = 11.5f
            setTextColor(Color.parseColor("#949BA4"))
            setPadding(0, dp(8), 0, dp(4))
        })
        permCard.addView(makeButton("⚙ Настройки приложения (снять ограничение)", "#1A1C22") {
            startActivity(Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.parse("package:$packageName")))
        })
        col.addView(permCard)

        val ctrlCard = makeCard()
        ctrlCard.addView(makeSectionTitle("2. Плавающий пузырь ✦"))
        val everywhereSwitch = Switch(this).apply {
            text = "Показывать пузырь везде (не только в Discord)"
            setTextColor(Color.parseColor("#DBDEE1"))
            isChecked = TemplateStore.isShowEverywhere(this@MainActivity)
            setPadding(0, dp(8), 0, dp(12))
            setOnCheckedChangeListener { _, checked ->
                TemplateStore.setShowEverywhere(this@MainActivity, checked)
                if (FloatingOverlayService.isRunning) {
                    startService(Intent(this@MainActivity, FloatingOverlayService::class.java).apply {
                        action = FloatingOverlayService.ACTION_REFRESH
                    })
                }
            }
        }
        ctrlCard.addView(everywhereSwitch)

        toggleServiceBtn = makeButton("🚀 Запустить плавающий пузырь", "#5865F2") {
            if (FloatingOverlayService.isRunning) {
                stopService(Intent(this, FloatingOverlayService::class.java))
                refreshStatus()
            } else {
                if (!Settings.canDrawOverlays(this)) {
                    Toast.makeText(this, "Сначала выдай разрешение «Поверх других окон»", Toast.LENGTH_SHORT).show()
                    return@makeButton
                }
                ContextCompat.startForegroundService(this, Intent(this, FloatingOverlayService::class.java))
                refreshStatus()
            }
        }
        ctrlCard.addView(toggleServiceBtn)
        col.addView(ctrlCard)

        val updateCard = makeCard()
        updateCard.addView(makeSectionTitle("3. Обновления по воздуху (GitHub)"))
        updateBtn = makeButton("🔄 Проверить обновление (.apk)", "#2B2D31") { checkAndroidUpdates() }
        updateCard.addView(updateBtn)
        col.addView(updateCard)

        return col
    }

    private fun buildEditorTab(): LinearLayout {
        val col = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }

        val editorCard = makeCard()
        editorCard.addView(makeSectionTitle("Быстрый редактор"))

        // Scrollable Markdown chips
        val chipRow = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL; setPadding(0, dp(8), 0, dp(8)) }
        val fmts = listOf(
            "B" to FormatAction.BOLD, "I" to FormatAction.ITALIC, "BI" to FormatAction.BOLD_ITALIC,
            "U" to FormatAction.UNDERLINE, "S" to FormatAction.STRIKETHROUGH, "|| ||" to FormatAction.SPOILER,
            "</>" to FormatAction.INLINE_CODE, "```" to FormatAction.CODE_BLOCK, "± Diff" to FormatAction.DIFF_BLOCK,
            "> Цитата" to FormatAction.QUOTE, "H1" to FormatAction.HEADING_1, "H2" to FormatAction.HEADING_2,
            "-#" to FormatAction.SUBTEXT, "╔╗" to FormatAction.FRAME_BOX, "Tx" to FormatAction.CLEAR_FORMATTING
        )
        for ((lbl, act) in fmts) {
            chipRow.addView(makeEditorChip(lbl) { applyEditorTransform { DiscordMarkdown.apply(it, act) } })
        }
        chipRow.addView(makeEditorChip("🔴 ANSI") { applyEditorTransform { DiscordMarkdown.wrapAnsi(it, AnsiColor.RED, true) } })
        chipRow.addView(makeEditorChip("🟢 ANSI") { applyEditorTransform { DiscordMarkdown.wrapAnsi(it, AnsiColor.GREEN, true) } })
        chipRow.addView(makeEditorChip("🔵 ANSI") { applyEditorTransform { DiscordMarkdown.wrapAnsi(it, AnsiColor.BLUE, true) } })
        chipRow.addView(makeEditorChip("🌈 Радуга") { applyEditorTransform { DiscordMarkdown.wrapAnsiRainbow(it, DiscordMarkdown.AnsiRainbowPalette.RAINBOW, byWord = false, bold = true) } })
        chipRow.addView(makeEditorChip("🌈 По словам") { applyEditorTransform { DiscordMarkdown.wrapAnsiRainbow(it, DiscordMarkdown.AnsiRainbowPalette.RAINBOW, byWord = true, bold = true) } })
        chipRow.addView(makeEditorChip("🌅 Закат") { applyEditorTransform { DiscordMarkdown.wrapAnsiRainbow(it, DiscordMarkdown.AnsiRainbowPalette.SUNSET, byWord = false, bold = true) } })
        chipRow.addView(makeEditorChip("⚡ Кибер") { applyEditorTransform { DiscordMarkdown.wrapAnsiRainbow(it, DiscordMarkdown.AnsiRainbowPalette.CYBER, byWord = false, bold = true) } })
        chipRow.addView(makeEditorChip("☢ Токсик") { applyEditorTransform { DiscordMarkdown.wrapAnsiRainbow(it, DiscordMarkdown.AnsiRainbowPalette.TOXIC, byWord = false, bold = true) } })
        chipRow.addView(makeEditorChip("ᴀʙᴄ") { applyEditorTransform { DiscordMarkdown.applyUnicodeStyle(it, UnicodeStyle.SMALL_CAPS) } })
        chipRow.addView(makeEditorChip("🕒") {
            val ts = DiscordMarkdown.formatTimestamp(0, "R")
            val pos = editorInput.selectionStart.coerceAtLeast(0)
            editorInput.text.insert(pos, ts)
        })
        editorCard.addView(HorizontalScrollView(this).apply {
            isHorizontalScrollBarEnabled = false
            addView(chipRow)
        })

        editorInput = EditText(this).apply {
            hint = "Напиши сообщение, выдели текст и жми кнопки выше..."
            setHintTextColor(Color.parseColor("#6D727B"))
            setTextColor(Color.parseColor("#F2F3F5"))
            minLines = 5
            gravity = Gravity.TOP or Gravity.START
            setPadding(dp(12), dp(12), dp(12), dp(12))
            background = GradientDrawable().apply {
                setColor(Color.parseColor("#141519"))
                cornerRadius = dp(10).toFloat()
                setStroke(dp(1), Color.parseColor("#1FFFFFFF"))
            }
            addTextChangedListener(object : TextWatcher {
                override fun beforeTextChanged(s: CharSequence?, start: Int, count: Int, after: Int) {}
                override fun onTextChanged(s: CharSequence?, start: Int, before: Int, count: Int) {}
                override fun afterTextChanged(s: Editable?) { updateEditorPreview() }
            })
        }
        editorCard.addView(editorInput, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(10) })

        val actionRow = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL }
        actionRow.addView(makeActionHalfBtn("📋 Копировать", "#2B2D31", true) {
            val txt = editorInput.text.toString()
            if (txt.isNotEmpty()) {
                val cm = getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager
                cm.setPrimaryClip(ClipData.newPlainText("DiscordTextStudio", txt))
                Toast.makeText(this, "Скопировано!", Toast.LENGTH_SHORT).show()
            }
        })
        actionRow.addView(makeActionHalfBtn("🚀 В Discord", "#5865F2", false) {
            val txt = editorInput.text.toString()
            if (txt.isNotEmpty()) {
                val cm = getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager
                cm.setPrimaryClip(ClipData.newPlainText("DiscordTextStudio", txt))
            }
            val launch = packageManager.getLaunchIntentForPackage("com.discord")
            if (launch != null) startActivity(launch)
            else Toast.makeText(this, "Текст скопирован! Открой Discord", Toast.LENGTH_SHORT).show()
        })
        editorCard.addView(actionRow)

        editorCard.addView(Button(this).apply {
            text = "🎞 Поделиться радужным GIF в Discord"
            isAllCaps = false
            setTextColor(Color.WHITE)
            background = GradientDrawable().apply { setColor(Color.parseColor("#2AA198")); cornerRadius = dp(10).toFloat() }
            layoutParams = LinearLayout.LayoutParams(MATCH_PARENT, dp(44)).apply { topMargin = dp(8) }
            setOnClickListener {
                val txt = editorInput.text.toString()
                Thread {
                    try {
                        val gifFile = RainbowGifGenerator.generateToShareFile(this@MainActivity, txt)
                        val uri = androidx.core.content.FileProvider.getUriForFile(
                            this@MainActivity,
                            "${packageName}.fileprovider",
                            gifFile
                        )
                        val shareIntent = Intent(Intent.ACTION_SEND).apply {
                            type = "image/gif"
                            putExtra(Intent.EXTRA_STREAM, uri)
                            addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)
                            setPackage("com.discord")
                        }
                        runOnUiThread {
                            try {
                                startActivity(shareIntent)
                            } catch (_: Exception) {
                                shareIntent.setPackage(null)
                                startActivity(Intent.createChooser(shareIntent, "Отправить радужный GIF"))
                            }
                        }
                    } catch (e: Exception) {
                        runOnUiThread {
                            Toast.makeText(this@MainActivity, "Ошибка GIF: ${e.message}", Toast.LENGTH_SHORT).show()
                        }
                    }
                }.start()
            }
        })
        col.addView(editorCard)

        // Live Discord Preview Card
        val prevCard = makeCard("#313338")
        prevCard.addView(TextView(this).apply {
            text = "ПРЕДПРОСМОТР В DISCORD"
            textSize = 11f
            setTypeface(null, Typeface.BOLD)
            setTextColor(Color.parseColor("#949BA4"))
            setPadding(0, 0, 0, dp(10))
        })

        val msgRow = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL }
        val avaBox = FrameLayout(this).apply {
            layoutParams = LinearLayout.LayoutParams(dp(40), dp(40)).apply { marginEnd = dp(10) }
        }
        editorAvatarInitials = TextView(this).apply {
            text = "DS"
            setTextColor(Color.WHITE)
            gravity = Gravity.CENTER
            background = GradientDrawable().apply { shape = GradientDrawable.OVAL; setColor(Color.parseColor("#5865F2")) }
        }
        editorAvatarImg = ImageView(this).apply { scaleType = ImageView.ScaleType.CENTER_CROP; visibility = View.GONE }
        avaBox.addView(editorAvatarInitials, MATCH_PARENT, MATCH_PARENT)
        avaBox.addView(editorAvatarImg, MATCH_PARENT, MATCH_PARENT)

        val rightCol = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            layoutParams = LinearLayout.LayoutParams(0, WRAP_CONTENT, 1f)
        }
        val metaRow = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL; gravity = Gravity.CENTER_VERTICAL }
        editorNameView = TextView(this).apply { text = "Ты"; textSize = 14.5f; setTypeface(null, Typeface.BOLD); setTextColor(Color.WHITE) }
        editorAppBadge = makeAppBadge()
        metaRow.addView(editorNameView)
        metaRow.addView(editorAppBadge)
        metaRow.addView(TextView(this).apply {
            text = "  Сегодня"
            textSize = 11.5f
            setTextColor(Color.parseColor("#949BA4"))
        })
        rightCol.addView(metaRow)

        livePreviewBody = TextView(this).apply {
            textSize = 14f
            setTextColor(Color.parseColor("#DBDEE1"))
            setPadding(0, dp(4), 0, 0)
            text = "Предпросмотр появится здесь..."
        }
        rightCol.addView(livePreviewBody)

        msgRow.addView(avaBox)
        msgRow.addView(rightCol)
        prevCard.addView(msgRow)
        col.addView(prevCard)

        return col
    }

    private fun buildTemplatesTab(): LinearLayout {
        val col = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }
        val tplCard = makeCard()
        tplCard.addView(makeSectionTitle("Свои шаблоны для больших текстов"))
        tplCard.addView(TextView(this).apply {
            text = "Используй {text} для оборачивания большого текста и {date} для таймстампа."
            textSize = 12f
            setTextColor(Color.parseColor("#949BA4"))
            setPadding(0, dp(4), 0, dp(10))
        })

        val nameInput = EditText(this).apply {
            hint = "Название шаблона"
            setHintTextColor(Color.parseColor("#6D727B"))
            setTextColor(Color.WHITE)
            setPadding(dp(10), dp(10), dp(10), dp(10))
            background = GradientDrawable().apply { setColor(Color.parseColor("#141519")); cornerRadius = dp(8).toFloat() }
        }
        val bodyInput = EditText(this).apply {
            hint = "Макет шаблона, например:\n# 📢 Заголовок\n> {text}\n-# {date}"
            setHintTextColor(Color.parseColor("#6D727B"))
            setTextColor(Color.WHITE)
            minLines = 3
            gravity = Gravity.TOP or Gravity.START
            setPadding(dp(10), dp(10), dp(10), dp(10))
            background = GradientDrawable().apply { setColor(Color.parseColor("#141519")); cornerRadius = dp(8).toFloat() }
        }
        tplCard.addView(nameInput, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(8) })
        tplCard.addView(bodyInput, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(8) })
        tplCard.addView(makeButton("💾 Сохранить шаблон", "#5865F2") {
            val n = nameInput.text.toString().trim()
            val b = bodyInput.text.toString()
            if (n.isEmpty() || b.isBlank()) {
                Toast.makeText(this, "Заполни название и текст шаблона", Toast.LENGTH_SHORT).show()
                return@makeButton
            }
            TemplateStore.saveTemplate(this, n, b)
            nameInput.setText("")
            bodyInput.setText("")
            refreshTemplates()
            Toast.makeText(this, "Шаблон «$n» сохранён!", Toast.LENGTH_SHORT).show()
        })

        templatesContainer = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(0, dp(10), 0, 0)
        }
        tplCard.addView(templatesContainer)
        col.addView(tplCard)
        return col
    }

    private fun buildProfileTab(): LinearLayout {
        val col = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }
        val profileCard = makeCard()
        profileCard.addView(makeSectionTitle("Профиль в предпросмотре"))

        val previewRow = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
            setPadding(dp(12), dp(12), dp(12), dp(12))
            background = GradientDrawable().apply { setColor(Color.parseColor("#313338")); cornerRadius = dp(10).toFloat() }
            layoutParams = LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply {
                topMargin = dp(10)
                bottomMargin = dp(10)
            }
        }
        val avatarBox = FrameLayout(this).apply {
            layoutParams = LinearLayout.LayoutParams(dp(44), dp(44)).apply { marginEnd = dp(10) }
        }
        profileAvatarInitials = TextView(this).apply {
            text = "DS"
            setTextColor(Color.WHITE)
            textSize = 14f
            gravity = Gravity.CENTER
            background = GradientDrawable().apply { shape = GradientDrawable.OVAL; setColor(Color.parseColor("#5865F2")) }
        }
        profileAvatarImg = ImageView(this).apply { scaleType = ImageView.ScaleType.CENTER_CROP; visibility = View.GONE }
        avatarBox.addView(profileAvatarInitials, MATCH_PARENT, MATCH_PARENT)
        avatarBox.addView(profileAvatarImg, MATCH_PARENT, MATCH_PARENT)

        profileNameView = TextView(this).apply { text = "Ты"; textSize = 15.5f; setTypeface(null, Typeface.BOLD); setTextColor(Color.WHITE) }
        profileAppBadge = makeAppBadge()
        previewRow.addView(avatarBox)
        previewRow.addView(profileNameView)
        previewRow.addView(profileAppBadge)
        profileCard.addView(previewRow)

        val profileNameInput = EditText(this).apply {
            setText(TemplateStore.getProfile(this@MainActivity).name)
            hint = "Твой никнейм в Discord"
            setHintTextColor(Color.parseColor("#6D727B"))
            setTextColor(Color.WHITE)
            setPadding(dp(10), dp(10), dp(10), dp(10))
            background = GradientDrawable().apply { setColor(Color.parseColor("#141519")); cornerRadius = dp(8).toFloat() }
        }
        profileCard.addView(profileNameInput, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(8) })

        // Role colors
        val colorRow = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL; setPadding(0, dp(2), 0, dp(10)) }
        listOf("#FFFFFF", "#5865F2", "#57F287", "#FEE75C", "#EB459E", "#ED4245", "#00A8FC").forEach { hex ->
            colorRow.addView(View(this).apply {
                background = GradientDrawable().apply {
                    shape = GradientDrawable.OVAL
                    setColor(Color.parseColor(hex))
                    setStroke(dp(1), Color.parseColor("#88FFFFFF"))
                }
                layoutParams = LinearLayout.LayoutParams(dp(28), dp(28)).apply { marginEnd = dp(8) }
                setOnClickListener {
                    val curr = TemplateStore.getProfile(this@MainActivity)
                    TemplateStore.saveProfile(this@MainActivity, curr.copy(roleColor = hex))
                    refreshProfileViews()
                }
            })
        }
        profileCard.addView(colorRow)

        val appSwitch = Switch(this).apply {
            text = "Показывать значок APP"
            setTextColor(Color.parseColor("#DBDEE1"))
            isChecked = TemplateStore.getProfile(this@MainActivity).showBotBadge
            setPadding(0, 0, 0, dp(10))
            setOnCheckedChangeListener { _, checked ->
                val curr = TemplateStore.getProfile(this@MainActivity)
                TemplateStore.saveProfile(this@MainActivity, curr.copy(showBotBadge = checked))
                refreshProfileViews()
            }
        }
        profileCard.addView(appSwitch)

        val btnRow = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL }
        btnRow.addView(makeActionHalfBtn("🖼 Выбрать аву", "#2B2D31", true) {
            pickAvatarLauncher.launch("image/*")
        })
        btnRow.addView(makeActionHalfBtn("💾 Сохранить ник", "#5865F2", false) {
            val n = profileNameInput.text.toString().trim().ifEmpty { "Ты" }
            val curr = TemplateStore.getProfile(this@MainActivity)
            TemplateStore.saveProfile(this@MainActivity, curr.copy(name = n))
            refreshProfileViews()
            Toast.makeText(this@MainActivity, "Профиль сохранён", Toast.LENGTH_SHORT).show()
        })
        profileCard.addView(btnRow)
        col.addView(profileCard)
        return col
    }

    private fun applyEditorTransform(transform: (String) -> String) {
        val start = editorInput.selectionStart.coerceAtLeast(0)
        val end = editorInput.selectionEnd.coerceAtLeast(0)
        val text = editorInput.text.toString()
        val s = minOf(start, end)
        val e = maxOf(start, end)
        val selected = text.substring(s, e)
        val replaced = transform(selected)
        editorInput.text.replace(s, e, replaced)
        editorInput.setSelection(s, s + replaced.length)
    }

    private fun updateEditorPreview() {
        val raw = editorInput.text.toString()
        if (raw.isEmpty()) {
            livePreviewBody.text = "Предпросмотр появится здесь..."
            return
        }
        val sb = SpannableStringBuilder(raw)
        Regex("\\*\\*(.+?)\\*\\*(?!\\*)").findAll(raw).forEach { m ->
            sb.setSpan(StyleSpan(Typeface.BOLD), m.range.first, m.range.last + 1, Spanned.SPAN_EXCLUSIVE_EXCLUSIVE)
        }
        Regex("\\*(.+?)\\*(?!\\*)").findAll(raw).forEach { m ->
            sb.setSpan(StyleSpan(Typeface.ITALIC), m.range.first, m.range.last + 1, Spanned.SPAN_EXCLUSIVE_EXCLUSIVE)
        }
        livePreviewBody.text = sb
    }

    private fun refreshProfileViews() {
        val profile = TemplateStore.getProfile(this)
        val roleColor = runCatching { Color.parseColor(profile.roleColor) }.getOrDefault(Color.WHITE)
        val initials = profile.name.take(2).uppercase()

        listOf(profileNameView, editorNameView).forEach {
            it.text = profile.name
            it.setTextColor(roleColor)
        }
        listOf(profileAppBadge, editorAppBadge).forEach {
            it.visibility = if (profile.showBotBadge) View.VISIBLE else View.GONE
        }
        listOf(profileAvatarInitials, editorAvatarInitials).forEach {
            it.text = initials
        }

        var circleBmp: Bitmap? = null
        if (profile.avatarBase64.isNotBlank()) {
            try {
                val bytes = Base64.decode(profile.avatarBase64, Base64.DEFAULT)
                val bmp = BitmapFactory.decodeByteArray(bytes, 0, bytes.size)
                if (bmp != null) circleBmp = toCircleBitmap(bmp)
            } catch (_: Exception) {}
        }

        val pairs = listOf(profileAvatarImg to profileAvatarInitials, editorAvatarImg to editorAvatarInitials)
        for ((img, ini) in pairs) {
            if (circleBmp != null) {
                img.setImageBitmap(circleBmp)
                img.visibility = View.VISIBLE
                ini.visibility = View.GONE
            } else {
                img.visibility = View.GONE
                ini.visibility = View.VISIBLE
            }
        }
    }

    private fun toCircleBitmap(src: Bitmap): Bitmap {
        val size = minOf(src.width, src.height)
        val out = Bitmap.createBitmap(size, size, Bitmap.Config.ARGB_8888)
        val canvas = Canvas(out)
        val paint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
            shader = BitmapShader(src, Shader.TileMode.CLAMP, Shader.TileMode.CLAMP)
        }
        val r = size / 2f
        canvas.drawCircle(r, r, r, paint)
        return out
    }

    private fun checkAndroidUpdates() {
        updateBtn.isEnabled = false
        updateBtn.text = "⏳ Проверка GitHub..."
        val current = runCatching { packageManager.getPackageInfo(packageName, 0).versionName }.getOrNull() ?: "1.0.3"

        thread {
            try {
                val conn = (URL("https://api.github.com/repos/vampire485373-boop/Discord-Text-Studio-/releases/latest").openConnection() as HttpURLConnection).apply {
                    connectTimeout = 8000
                    readTimeout = 8000
                    setRequestProperty("User-Agent", "DiscordTextStudio-Android")
                }
                if (conn.responseCode == 404) {
                    runOnUiThread {
                        updateBtn.isEnabled = true
                        updateBtn.text = "✅ Установлена v$current"
                    }
                    return@thread
                }
                val json = JSONObject(conn.inputStream.bufferedReader().readText())
                val latest = json.optString("tag_name", current).trimStart('v', 'V')
                var apkUrl: String? = null
                val assets = json.optJSONArray("assets")
                if (assets != null) {
                    for (i in 0 until assets.length()) {
                        val a = assets.getJSONObject(i)
                        if (a.optString("name").endsWith(".apk", ignoreCase = true)) {
                            apkUrl = a.optString("browser_download_url")
                            break
                        }
                    }
                }
                val htmlUrl = json.optString("html_url", "https://github.com/vampire485373-boop/Discord-Text-Studio-/releases")

                runOnUiThread {
                    updateBtn.isEnabled = true
                    if (isNewerVersion(latest, current)) {
                        updateBtn.text = "⬆ Доступна v$latest"
                        AlertDialog.Builder(this)
                            .setTitle("Доступно обновление v$latest")
                            .setMessage("Скачать и установить обновление прямо в приложении?")
                            .setPositiveButton("Обновить") { _, _ ->
                                if (!apkUrl.isNullOrEmpty()) {
                                    downloadAndInstallApk(apkUrl)
                                } else {
                                    startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(htmlUrl)))
                                }
                            }
                            .setNegativeButton("Позже", null)
                            .show()
                    } else {
                        updateBtn.text = "✅ Актуально (v$current)"
                    }
                }
            } catch (ex: Exception) {
                runOnUiThread {
                    updateBtn.isEnabled = true
                    updateBtn.text = "🔄 Проверить обновление (.apk)"
                    Toast.makeText(this, "Ошибка проверки: ${ex.message}", Toast.LENGTH_SHORT).show()
                }
            }
        }
    }

    private fun downloadAndInstallApk(apkUrl: String) {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O && !packageManager.canRequestPackageInstalls()) {
            Toast.makeText(this, "Разреши установку неизвестных приложений и повтори", Toast.LENGTH_LONG).show()
            startActivity(Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES, Uri.parse("package:$packageName")))
            return
        }

        updateBtn.isEnabled = false
        updateBtn.text = "⬇ Загрузка 0%"

        thread {
            try {
                val updatesDir = File(cacheDir, "updates").apply { mkdirs() }
                val apkFile = File(updatesDir, "update.apk")

                var conn = URL(apkUrl).openConnection() as HttpURLConnection
                conn.instanceFollowRedirects = true
                conn.connectTimeout = 15000
                conn.readTimeout = 20000
                conn.connect()

                // Handle manual cross-protocol/host redirects from GitHub Releases CDN
                var redirects = 0
                while (conn.responseCode in 300..399 && redirects < 5) {
                    val loc = conn.getHeaderField("Location") ?: break
                    conn.disconnect()
                    conn = URL(loc).openConnection() as HttpURLConnection
                    conn.connectTimeout = 15000
                    conn.readTimeout = 20000
                    conn.connect()
                    redirects++
                }

                val total = conn.contentLengthLong
                conn.inputStream.use { input ->
                    FileOutputStream(apkFile).use { output ->
                        val buf = ByteArray(16384)
                        var downloaded = 0L
                        var lastPct = -1
                        while (true) {
                            val r = input.read(buf)
                            if (r <= 0) break
                            output.write(buf, 0, r)
                            downloaded += r
                            if (total > 0) {
                                val pct = ((downloaded * 100) / total).toInt().coerceIn(0, 100)
                                if (pct != lastPct) {
                                    lastPct = pct
                                    runOnUiThread { updateBtn.text = "⬇ Загрузка $pct%" }
                                }
                            }
                        }
                    }
                }

                val contentUri = FileProvider.getUriForFile(this, "$packageName.fileprovider", apkFile)
                val installIntent = Intent(Intent.ACTION_VIEW).apply {
                    setDataAndType(contentUri, "application/vnd.android.package-archive")
                    addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION or Intent.FLAG_ACTIVITY_NEW_TASK)
                }

                runOnUiThread {
                    updateBtn.isEnabled = true
                    updateBtn.text = "🔄 Проверить обновление (.apk)"
                    startActivity(installIntent)
                }
            } catch (ex: Exception) {
                runOnUiThread {
                    updateBtn.isEnabled = true
                    updateBtn.text = "🔄 Проверить обновление (.apk)"
                    Toast.makeText(this, "Ошибка загрузки: ${ex.message}", Toast.LENGTH_LONG).show()
                }
            }
        }
    }

    private fun isNewerVersion(latest: String, current: String): Boolean {
        val a = latest.split('.').mapNotNull { it.toIntOrNull() }
        val b = current.split('.').mapNotNull { it.toIntOrNull() }
        val max = maxOf(a.size, b.size)
        for (i in 0 until max) {
            val av = a.getOrElse(i) { 0 }
            val bv = b.getOrElse(i) { 0 }
            if (av != bv) return av > bv
        }
        return false
    }

    private fun refreshStatus() {
        val canOverlay = Settings.canDrawOverlays(this)
        overlayStatus.text = if (canOverlay) "✅ Поверх других окон: Разрешено" else "❌ Поверх других окон: Не разрешено"
        overlayStatus.setTextColor(Color.parseColor(if (canOverlay) "#57F287" else "#F23F43"))

        val accessOn = DiscordAccessibilityService.instance != null
        accessStatus.text = if (accessOn) "✅ Спец. возможности: Включены" else "⚠ Спец. возможности: Выключены"
        accessStatus.setTextColor(Color.parseColor(if (accessOn) "#57F287" else "#F0B232"))

        val running = FloatingOverlayService.isRunning
        toggleServiceBtn.text = if (running) "⏹ Остановить плавающий пузырь" else "🚀 Запустить плавающий пузырь"

        updatePill(headerOverlayPill, running, "#57F287", "#949BA4")
        updatePill(headerAccessPill, accessOn, "#57F287", "#F0B232")
    }

    private fun updatePill(pill: TextView, active: Boolean, activeHex: String, inactiveHex: String) {
        val col = Color.parseColor(if (active) activeHex else inactiveHex)
        pill.setTextColor(col)
        pill.background = GradientDrawable().apply {
            setColor(Color.parseColor("#121317"))
            cornerRadius = dp(12).toFloat()
            setStroke(dp(1), col)
        }
    }

    private fun refreshTemplates() {
        templatesContainer.removeAllViews()
        for (tpl in TemplateStore.getTemplates(this)) {
            val row = LinearLayout(this).apply {
                orientation = LinearLayout.HORIZONTAL
                gravity = Gravity.CENTER_VERTICAL
                setPadding(0, dp(4), 0, dp(4))
            }
            val applyBtn = TextView(this).apply {
                text = "⭐ ${tpl.name}"
                setTextColor(Color.parseColor("#DBDEE1"))
                textSize = 13.5f
                setPadding(dp(10), dp(10), dp(10), dp(10))
                background = GradientDrawable().apply { setColor(Color.parseColor("#2B2D31")); cornerRadius = dp(8).toFloat() }
                layoutParams = LinearLayout.LayoutParams(0, WRAP_CONTENT, 1f).apply { marginEnd = dp(6) }
                setOnClickListener {
                    val curr = editorInput.text.toString()
                    editorInput.setText(DiscordMarkdown.applyTemplate(tpl.content, curr))
                    switchTab(1)
                }
            }
            val delBtn = Button(this).apply {
                text = "✕"
                textSize = 13f
                setTextColor(Color.parseColor("#F23F43"))
                background = GradientDrawable().apply { setColor(Color.parseColor("#2B2D31")); cornerRadius = dp(8).toFloat() }
                layoutParams = LinearLayout.LayoutParams(dp(44), WRAP_CONTENT)
                setOnClickListener {
                    TemplateStore.deleteTemplate(this@MainActivity, tpl.name)
                    refreshTemplates()
                }
            }
            row.addView(applyBtn)
            row.addView(delBtn)
            templatesContainer.addView(row)
        }
    }

    private fun wrapScrollPage(child: View): ScrollView = ScrollView(this).apply {
        isFillViewport = true
        setPadding(dp(14), dp(12), dp(14), dp(16))
        clipToPadding = false
        addView(child)
    }

    private fun makeStatusPill(label: String): TextView = TextView(this).apply {
        text = "● $label"
        textSize = 10.5f
        setPadding(dp(8), dp(4), dp(8), dp(4))
        layoutParams = LinearLayout.LayoutParams(WRAP_CONTENT, WRAP_CONTENT).apply { marginStart = dp(5) }
    }

    private fun makeAppBadge(): TextView = TextView(this).apply {
        text = "APP"
        textSize = 9.5f
        setTypeface(null, Typeface.BOLD)
        setTextColor(Color.WHITE)
        setPadding(dp(5), dp(1), dp(5), dp(1))
        background = GradientDrawable().apply { setColor(Color.parseColor("#5865F2")); cornerRadius = dp(4).toFloat() }
        layoutParams = LinearLayout.LayoutParams(WRAP_CONTENT, WRAP_CONTENT).apply { marginStart = dp(6) }
        visibility = View.GONE
    }

    private fun makeEditorChip(label: String, onClick: () -> Unit): TextView = TextView(this).apply {
        text = label
        textSize = 12.5f
        setTextColor(Color.parseColor("#DBDEE1"))
        setPadding(dp(11), dp(8), dp(11), dp(8))
        background = GradientDrawable().apply {
            setColor(Color.parseColor("#2B2D31"))
            cornerRadius = dp(8).toFloat()
            setStroke(dp(1), Color.parseColor("#22FFFFFF"))
        }
        layoutParams = LinearLayout.LayoutParams(WRAP_CONTENT, WRAP_CONTENT).apply { marginEnd = dp(6) }
        setOnClickListener { v ->
            v.performHapticFeedback(HapticFeedbackConstants.KEYBOARD_TAP)
            onClick()
        }
    }

    private fun makeActionHalfBtn(label: String, hexBg: String, marginRight: Boolean, onClick: () -> Unit): Button = Button(this).apply {
        text = label
        isAllCaps = false
        setTextColor(Color.WHITE)
        background = GradientDrawable().apply { setColor(Color.parseColor(hexBg)); cornerRadius = dp(10).toFloat() }
        layoutParams = LinearLayout.LayoutParams(0, dp(46), 1f).apply {
            if (marginRight) marginEnd = dp(8)
        }
        setOnClickListener { onClick() }
    }

    private fun dp(v: Int): Int = (v * resources.displayMetrics.density).toInt()

    private fun makeCard(bgHex: String = "#1D1F26"): LinearLayout = LinearLayout(this).apply {
        orientation = LinearLayout.VERTICAL
        setPadding(dp(14), dp(14), dp(14), dp(14))
        background = GradientDrawable().apply {
            setColor(Color.parseColor(bgHex))
            cornerRadius = dp(14).toFloat()
            setStroke(dp(1), Color.parseColor("#22FFFFFF"))
        }
        layoutParams = LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply {
            bottomMargin = dp(12)
        }
    }

    private fun makeSectionTitle(text: String): TextView = TextView(this).apply {
        this.text = text
        textSize = 15f
        setTypeface(null, Typeface.BOLD)
        setTextColor(Color.WHITE)
    }

    private fun makeButton(label: String, hexBg: String, onClick: () -> Unit): Button = Button(this).apply {
        text = label
        isAllCaps = false
        setTextColor(Color.WHITE)
        background = GradientDrawable().apply {
            setColor(Color.parseColor(hexBg))
            cornerRadius = dp(10).toFloat()
        }
        layoutParams = LinearLayout.LayoutParams(MATCH_PARENT, dp(48)).apply {
            topMargin = dp(5)
        }
        setOnClickListener { v ->
            v.performHapticFeedback(HapticFeedbackConstants.KEYBOARD_TAP)
            onClick()
        }
    }
}
