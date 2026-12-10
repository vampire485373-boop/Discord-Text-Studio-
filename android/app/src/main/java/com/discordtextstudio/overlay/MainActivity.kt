package com.discordtextstudio.overlay

import android.Manifest
import android.content.Intent
import android.content.pm.PackageManager
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.graphics.BitmapShader
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.Paint
import android.graphics.Shader
import android.graphics.drawable.GradientDrawable
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.provider.Settings
import android.util.Base64
import android.view.Gravity
import android.view.View
import android.view.ViewGroup.LayoutParams.MATCH_PARENT
import android.view.ViewGroup.LayoutParams.WRAP_CONTENT
import android.widget.Button
import android.widget.EditText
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
import org.json.JSONObject
import java.io.ByteArrayOutputStream
import java.net.HttpURLConnection
import java.net.URL
import kotlin.concurrent.thread

class MainActivity : AppCompatActivity() {

    private lateinit var overlayStatus: TextView
    private lateinit var accessStatus: TextView
    private lateinit var toggleServiceBtn: Button
    private lateinit var templatesContainer: LinearLayout
    private lateinit var previewAvatarImg: ImageView
    private lateinit var previewAvatarInitials: TextView
    private lateinit var previewNameView: TextView
    private lateinit var updateBtn: Button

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
                refreshProfilePreview()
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

        val root = ScrollView(this).apply {
            setBackgroundColor(Color.parseColor("#141519"))
            isFillViewport = true
        }

        val col = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(16), dp(20), dp(16), dp(28))
        }

        // Header
        val verName = runCatching { packageManager.getPackageInfo(packageName, 0).versionName }.getOrNull() ?: "1.0.2"
        col.addView(TextView(this).apply {
            text = "✦ Discord Text Studio  v$verName"
            textSize = 21f
            setTextColor(Color.WHITE)
            setPadding(0, 0, 0, dp(4))
        })
        col.addView(TextView(this).apply {
            text = "Плавающий пузырь и оформление текста поверх Discord на Android"
            textSize = 13f
            setTextColor(Color.parseColor("#949BA4"))
            setPadding(0, 0, 0, dp(14))
        })

        // Card 1: Permissions + Android 13-15 Restricted Settings helper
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
            text = "Если пишет «Доступ ограничен» (Android 13–15): открой настройки приложения ниже → ⋮ в углу → «Разрешить ограниченные настройки»."
            textSize = 11.5f
            setTextColor(Color.parseColor("#949BA4"))
            setPadding(0, dp(8), 0, dp(4))
        })
        permCard.addView(makeButton("⚙ Настройки приложения (снять ограничение)", "#1B1D22") {
            startActivity(Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.parse("package:$packageName")))
        })
        col.addView(permCard)

        // Card 2: Overlay Control
        val ctrlCard = makeCard()
        ctrlCard.addView(makeSectionTitle("2. Плавающая панель"))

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

        toggleServiceBtn = makeButton("🚀 Запустить плавающую панель", "#5865F2") {
            if (FloatingOverlayService.isRunning) {
                stopService(Intent(this, FloatingOverlayService::class.java))
                refreshStatus()
            } else {
                if (!Settings.canDrawOverlays(this)) {
                    Toast.makeText(this, "Сначала выдай разрешение «Поверх других окон»", Toast.LENGTH_SHORT).show()
                    return@makeButton
                }
                val intent = Intent(this, FloatingOverlayService::class.java)
                ContextCompat.startForegroundService(this, intent)
                refreshStatus()
            }
        }
        ctrlCard.addView(toggleServiceBtn)
        col.addView(ctrlCard)

        // Card 3: Profile Avatar & Preview
        val profileCard = makeCard()
        profileCard.addView(makeSectionTitle("3. Профиль (аватарка и ник)"))

        val previewRow = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
            setPadding(dp(10), dp(10), dp(10), dp(10))
            background = GradientDrawable().apply {
                setColor(Color.parseColor("#313338"))
                cornerRadius = dp(10).toFloat()
            }
            layoutParams = LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply {
                topMargin = dp(8)
                bottomMargin = dp(8)
            }
        }

        val avatarBox = android.widget.FrameLayout(this).apply {
            layoutParams = LinearLayout.LayoutParams(dp(42), dp(42)).apply { marginEnd = dp(10) }
        }
        previewAvatarInitials = TextView(this).apply {
            text = "DS"
            setTextColor(Color.WHITE)
            textSize = 14f
            gravity = Gravity.CENTER
            background = GradientDrawable().apply {
                shape = GradientDrawable.OVAL
                setColor(Color.parseColor("#5865F2"))
            }
        }
        previewAvatarImg = ImageView(this).apply {
            scaleType = ImageView.ScaleType.CENTER_CROP
            visibility = View.GONE
        }
        avatarBox.addView(previewAvatarInitials, MATCH_PARENT, MATCH_PARENT)
        avatarBox.addView(previewAvatarImg, MATCH_PARENT, MATCH_PARENT)

        previewNameView = TextView(this).apply {
            text = "Ты"
            textSize = 15f
            setTextColor(Color.WHITE)
        }
        previewRow.addView(avatarBox)
        previewRow.addView(previewNameView)
        profileCard.addView(previewRow)

        val profileNameInput = EditText(this).apply {
            setText(TemplateStore.getProfile(this@MainActivity).name)
            hint = "Твой никнейм в Discord"
            setHintTextColor(Color.parseColor("#6D727B"))
            setTextColor(Color.WHITE)
            setBackgroundColor(Color.parseColor("#18191D"))
            setPadding(dp(10), dp(10), dp(10), dp(10))
        }
        profileCard.addView(profileNameInput, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(8) })

        val btnRow = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL }
        btnRow.addView(Button(this).apply {
            text = "🖼 Выбрать аву"
            isAllCaps = false
            setTextColor(Color.WHITE)
            setBackgroundColor(Color.parseColor("#2B2D31"))
            layoutParams = LinearLayout.LayoutParams(0, WRAP_CONTENT, 1f).apply { marginEnd = dp(6) }
            setOnClickListener { pickAvatarLauncher.launch("image/*") }
        })
        btnRow.addView(Button(this).apply {
            text = "💾 Сохранить ник"
            isAllCaps = false
            setTextColor(Color.WHITE)
            setBackgroundColor(Color.parseColor("#5865F2"))
            layoutParams = LinearLayout.LayoutParams(0, WRAP_CONTENT, 1f)
            setOnClickListener {
                val n = profileNameInput.text.toString().trim().ifEmpty { "Ты" }
                val curr = TemplateStore.getProfile(this@MainActivity)
                TemplateStore.saveProfile(this@MainActivity, curr.copy(name = n))
                refreshProfilePreview()
                Toast.makeText(this@MainActivity, "Профиль сохранён", Toast.LENGTH_SHORT).show()
            }
        })
        profileCard.addView(btnRow)
        col.addView(profileCard)

        // Card 4: Custom Templates
        val tplCard = makeCard()
        tplCard.addView(makeSectionTitle("4. Свои шаблоны для больших текстов"))
        tplCard.addView(TextView(this).apply {
            text = "Используй {text} для вставки выделенного/набранного текста и {date} для таймстампа."
            textSize = 12f
            setTextColor(Color.parseColor("#949BA4"))
            setPadding(0, dp(4), 0, dp(10))
        })

        val nameInput = EditText(this).apply {
            hint = "Название шаблона"
            setHintTextColor(Color.parseColor("#6D727B"))
            setTextColor(Color.WHITE)
            setBackgroundColor(Color.parseColor("#18191D"))
            setPadding(dp(10), dp(10), dp(10), dp(10))
        }
        val bodyInput = EditText(this).apply {
            hint = "Макет шаблона, например:\n# 📢 Заголовок\n> {text}\n-# {date}"
            setHintTextColor(Color.parseColor("#6D727B"))
            setTextColor(Color.WHITE)
            setBackgroundColor(Color.parseColor("#18191D"))
            minLines = 3
            gravity = Gravity.TOP or Gravity.START
            setPadding(dp(10), dp(10), dp(10), dp(10))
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

        // Card 5: OTA Update Check
        val updateCard = makeCard()
        updateCard.addView(makeSectionTitle("5. Обновления по воздуху (GitHub)"))
        updateBtn = makeButton("🔄 Проверить обновление (.apk)", "#2B2D31") {
            checkAndroidUpdates()
        }
        updateCard.addView(updateBtn)
        col.addView(updateCard)

        root.addView(col)
        setContentView(root)
        refreshProfilePreview()
        refreshTemplates()
    }

    override fun onResume() {
        super.onResume()
        refreshStatus()
    }

    private fun refreshProfilePreview() {
        val profile = TemplateStore.getProfile(this)
        previewNameView.text = profile.name
        previewNameView.setTextColor(runCatching { Color.parseColor(profile.roleColor) }.getOrDefault(Color.WHITE))
        previewAvatarInitials.text = profile.name.take(2).uppercase()

        if (profile.avatarBase64.isNotBlank()) {
            try {
                val bytes = Base64.decode(profile.avatarBase64, Base64.DEFAULT)
                val bmp = BitmapFactory.decodeByteArray(bytes, 0, bytes.size)
                if (bmp != null) {
                    previewAvatarImg.setImageBitmap(toCircleBitmap(bmp))
                    previewAvatarImg.visibility = View.VISIBLE
                    previewAvatarInitials.visibility = View.GONE
                    return
                }
            } catch (_: Exception) {}
        }
        previewAvatarImg.visibility = View.GONE
        previewAvatarInitials.visibility = View.VISIBLE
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
        val current = runCatching { packageManager.getPackageInfo(packageName, 0).versionName }.getOrNull() ?: "1.0.2"

        thread {
            try {
                val conn = (URL("https://api.github.com/repos/vampire485373-boop/Discord-Text-Studio-/releases/latest").openConnection() as HttpURLConnection).apply {
                    connectTimeout = 8000
                    readTimeout = 8000
                    setRequestProperty("User-Agent", "DiscordTextStudio-Android")
                }
                val code = conn.responseCode
                if (code == 404) {
                    runOnUiThread {
                        updateBtn.isEnabled = true
                        updateBtn.text = "✅ Установлена v$current"
                    }
                    return@thread
                }
                val body = conn.inputStream.bufferedReader().readText()
                val json = JSONObject(body)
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
                            .setMessage("Скачать свежий DiscordTextStudio-Android.apk?")
                            .setPositiveButton("Скачать") { _, _ ->
                                startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(apkUrl ?: htmlUrl)))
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

        toggleServiceBtn.text = if (FloatingOverlayService.isRunning) "⏹ Остановить плавающую панель" else "🚀 Запустить плавающую панель"
    }

    private fun refreshTemplates() {
        templatesContainer.removeAllViews()
        for (tpl in TemplateStore.getTemplates(this)) {
            val row = LinearLayout(this).apply {
                orientation = LinearLayout.HORIZONTAL
                gravity = Gravity.CENTER_VERTICAL
                setPadding(0, dp(4), 0, dp(4))
            }
            val label = TextView(this).apply {
                text = "⭐ ${tpl.name}"
                setTextColor(Color.parseColor("#DBDEE1"))
                textSize = 13.5f
                layoutParams = LinearLayout.LayoutParams(0, WRAP_CONTENT, 1f)
            }
            val delBtn = Button(this).apply {
                text = "Удалить"
                textSize = 12f
                setTextColor(Color.parseColor("#F23F43"))
                setBackgroundColor(Color.parseColor("#2B2D31"))
                setOnClickListener {
                    TemplateStore.deleteTemplate(this@MainActivity, tpl.name)
                    refreshTemplates()
                }
            }
            row.addView(label)
            row.addView(delBtn)
            templatesContainer.addView(row)
        }
    }

    private fun dp(v: Int): Int = (v * resources.displayMetrics.density).toInt()

    private fun makeCard(): LinearLayout = LinearLayout(this).apply {
        orientation = LinearLayout.VERTICAL
        setPadding(dp(14), dp(14), dp(14), dp(14))
        background = GradientDrawable().apply {
            setColor(Color.parseColor("#202227"))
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
        layoutParams = LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply {
            topMargin = dp(4)
        }
        setOnClickListener { onClick() }
    }
}
