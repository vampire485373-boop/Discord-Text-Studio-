package com.discordtextstudio.overlay

import android.Manifest
import android.content.Intent
import android.content.pm.PackageManager
import android.graphics.Color
import android.graphics.drawable.GradientDrawable
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.provider.Settings
import android.view.Gravity
import android.view.ViewGroup.LayoutParams.MATCH_PARENT
import android.view.ViewGroup.LayoutParams.WRAP_CONTENT
import android.widget.Button
import android.widget.EditText
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.Switch
import android.widget.TextView
import android.widget.Toast
import androidx.appcompat.app.AppCompatActivity
import androidx.core.app.ActivityCompat
import androidx.core.content.ContextCompat

class MainActivity : AppCompatActivity() {

    private lateinit var overlayStatus: TextView
    private lateinit var accessStatus: TextView
    private lateinit var toggleServiceBtn: Button
    private lateinit var templatesContainer: LinearLayout

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)

        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU &&
            ContextCompat.checkSelfPermission(this, Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED
        ) {
            ActivityCompat.requestPermissions(this, arrayOf(Manifest.permission.POST_NOTIFICATIONS), 100)
        }

        val root = ScrollView(this).apply {
            setBackgroundColor(Color.parseColor("#18191D"))
            isFillViewport = true
        }

        val col = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(16), dp(20), dp(16), dp(24))
        }

        // Header
        col.addView(TextView(this).apply {
            text = "✦ Discord Text Studio"
            textSize = 22f
            setTextColor(Color.WHITE)
            setPadding(0, 0, 0, dp(4))
        })
        col.addView(TextView(this).apply {
            text = "Плавающая панель оформления текста поверх приложения Discord на Android"
            textSize = 13f
            setTextColor(Color.parseColor("#949BA4"))
            setPadding(0, 0, 0, dp(16))
        })

        // Card 1: Permissions
        val permCard = makeCard()
        permCard.addView(makeSectionTitle("1. Разрешения для работы поверх Discord"))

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
        col.addView(permCard)

        // Card 2: Service Control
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

        // Card 3: Custom Templates
        val tplCard = makeCard()
        tplCard.addView(makeSectionTitle("3. Свои шаблоны для больших текстов"))
        tplCard.addView(TextView(this).apply {
            text = "Используй {text} для вставки выделенного/написанного текста и {date} для таймстампа."
            textSize = 12f
            setTextColor(Color.parseColor("#949BA4"))
            setPadding(0, dp(4), 0, dp(10))
        })

        val nameInput = EditText(this).apply {
            hint = "Название шаблона (например: Пост)"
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

        root.addView(col)
        setContentView(root)
        refreshTemplates()
    }

    override fun onResume() {
        super.onResume()
        refreshStatus()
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
            setColor(Color.parseColor("#232428"))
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
