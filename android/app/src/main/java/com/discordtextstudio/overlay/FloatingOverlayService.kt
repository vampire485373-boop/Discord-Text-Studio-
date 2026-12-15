package com.discordtextstudio.overlay

import android.animation.ValueAnimator
import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Context
import android.content.Intent
import android.content.res.Configuration
import android.graphics.Color
import android.graphics.PixelFormat
import android.graphics.drawable.GradientDrawable
import android.os.Build
import android.os.IBinder
import android.view.Gravity
import android.view.HapticFeedbackConstants
import android.view.MotionEvent
import android.view.View
import android.view.WindowManager
import android.view.animation.DecelerateInterpolator
import android.view.animation.OvershootInterpolator
import android.widget.HorizontalScrollView
import android.widget.LinearLayout
import android.widget.TextView
import android.widget.Toast
import androidx.core.app.NotificationCompat
import kotlin.math.abs

class FloatingOverlayService : Service() {

    companion object {
        private const val CHANNEL_ID = "ds_overlay_channel"
        private const val NOTIF_ID = 1001
        const val ACTION_STOP = "com.discordtextstudio.overlay.STOP"
        const val ACTION_REFRESH = "com.discordtextstudio.overlay.REFRESH"

        @Volatile
        var isRunning: Boolean = false
            private set

        @Volatile
        private var activeInstance: FloatingOverlayService? = null

        fun notifyAppChanged(context: Context, isInDiscord: Boolean) {
            activeInstance?.let { svc ->
                svc.bubbleView?.post {
                    val showAlways = TemplateStore.isShowEverywhere(context)
                    val shouldShow = isInDiscord || showAlways
                    val bubble = svc.bubbleView ?: return@post
                    if (shouldShow && bubble.visibility != View.VISIBLE) {
                        bubble.visibility = View.VISIBLE
                        bubble.scaleX = 0.4f
                        bubble.scaleY = 0.4f
                        bubble.alpha = 0f
                        bubble.animate().scaleX(1f).scaleY(1f).alpha(0.75f)
                            .setDuration(200)
                            .setInterpolator(OvershootInterpolator(1.3f))
                            .start()
                    } else if (!shouldShow) {
                        bubble.visibility = View.GONE
                        svc.collapsePanel()
                    }
                }
            }
        }
    }

    private lateinit var windowManager: WindowManager
    private var bubbleView: TextView? = null
    private var panelView: LinearLayout? = null
    private var bubbleParams: WindowManager.LayoutParams? = null
    private var isPanelOpen = false
    private var snapAnimator: ValueAnimator? = null

    override fun onCreate() {
        super.onCreate()
        isRunning = true
        activeInstance = this
        windowManager = getSystemService(WINDOW_SERVICE) as WindowManager
        startForeground(NOTIF_ID, createNotification())
        createBubble()
    }

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        if (intent?.action == ACTION_STOP) {
            stopSelf()
            return START_NOT_STICKY
        }
        if (intent?.action == ACTION_REFRESH) {
            val show = DiscordAccessibilityService.isInDiscord || TemplateStore.isShowEverywhere(this)
            bubbleView?.visibility = if (show) View.VISIBLE else View.GONE
        }
        return START_STICKY
    }

    override fun onConfigurationChanged(newConfig: Configuration) {
        super.onConfigurationChanged(newConfig)
        collapsePanel()
        clampBubbleToScreen()
    }

    override fun onDestroy() {
        isRunning = false
        activeInstance = null
        snapAnimator?.cancel()
        bubbleView?.let { runCatching { windowManager.removeView(it) } }
        panelView?.let { runCatching { windowManager.removeView(it) } }
        super.onDestroy()
    }

    override fun onBind(intent: Intent?): IBinder? = null

    private fun dp(v: Int): Int = (v * resources.displayMetrics.density).toInt()
    private fun screenWidth(): Int = resources.displayMetrics.widthPixels
    private fun screenHeight(): Int = resources.displayMetrics.heightPixels

    private fun createNotification(): Notification {
        val mgr = getSystemService(NotificationManager::class.java)
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            val ch = NotificationChannel(CHANNEL_ID, "Плавающая панель Discord", NotificationManager.IMPORTANCE_LOW)
            mgr.createNotificationChannel(ch)
        }

        val openIntent = PendingIntent.getActivity(
            this, 0,
            Intent(this, MainActivity::class.java),
            PendingIntent.FLAG_IMMUTABLE
        )
        val stopIntent = PendingIntent.getService(
            this, 1,
            Intent(this, FloatingOverlayService::class.java).apply { action = ACTION_STOP },
            PendingIntent.FLAG_IMMUTABLE
        )

        return NotificationCompat.Builder(this, CHANNEL_ID)
            .setSmallIcon(R.drawable.ic_sparkle)
            .setContentTitle("Discord Text Studio активен")
            .setContentText("Нажми ✦ поверх Discord для оформления текста")
            .setContentIntent(openIntent)
            .addAction(0, "Остановить", stopIntent)
            .setOngoing(true)
            .build()
    }

    private fun createBubble() {
        val size = dp(50)
        val bg = GradientDrawable(
            GradientDrawable.Orientation.TL_BR,
            intArrayOf(Color.parseColor("#5865F2"), Color.parseColor("#2AA198"))
        ).apply {
            shape = GradientDrawable.OVAL
            setStroke(dp(1), Color.parseColor("#99FFFFFF"))
        }

        val bubble = TextView(this).apply {
            text = "✦"
            textSize = 22f
            setTextColor(Color.WHITE)
            gravity = Gravity.CENTER
            background = bg
            alpha = 0.75f
            elevation = dp(10).toFloat()
            val show = DiscordAccessibilityService.isInDiscord || TemplateStore.isShowEverywhere(this@FloatingOverlayService)
            visibility = if (show) View.VISIBLE else View.GONE
        }

        val params = WindowManager.LayoutParams(
            size, size,
            WindowManager.LayoutParams.TYPE_APPLICATION_OVERLAY,
            WindowManager.LayoutParams.FLAG_NOT_FOCUSABLE,
            PixelFormat.TRANSLUCENT
        ).apply {
            gravity = Gravity.TOP or Gravity.START
            x = dp(10)
            y = dp(240)
        }

        var startX = 0
        var startY = 0
        var touchX = 0f
        var touchY = 0f
        var moved = false

        bubble.setOnTouchListener { v, ev ->
            when (ev.action) {
                MotionEvent.ACTION_DOWN -> {
                    snapAnimator?.cancel()
                    bubble.animate().scaleX(1.1f).scaleY(1.1f).alpha(1.0f).setDuration(90).start()
                    startX = params.x
                    startY = params.y
                    touchX = ev.rawX
                    touchY = ev.rawY
                    moved = false
                    true
                }
                MotionEvent.ACTION_MOVE -> {
                    val dx = (ev.rawX - touchX).toInt()
                    val dy = (ev.rawY - touchY).toInt()
                    if (abs(dx) > dp(5) || abs(dy) > dp(5)) moved = true
                    params.x = (startX + dx).coerceIn(0, (screenWidth() - size).coerceAtLeast(0))
                    params.y = (startY + dy).coerceIn(dp(36), (screenHeight() - size - dp(48)).coerceAtLeast(dp(36)))
                    windowManager.updateViewLayout(bubble, params)
                    true
                }
                MotionEvent.ACTION_UP -> {
                    bubble.animate().scaleX(1.0f).scaleY(1.0f).setDuration(120).start()
                    if (!moved) {
                        v.performHapticFeedback(HapticFeedbackConstants.KEYBOARD_TAP)
                        togglePanel()
                    } else {
                        snapBubbleToEdgeSmooth()
                    }
                    if (!isPanelOpen) bubble.animate().alpha(0.75f).setDuration(180).start()
                    true
                }
                else -> false
            }
        }

        bubbleView = bubble
        bubbleParams = params
        windowManager.addView(bubble, params)
    }

    private fun snapBubbleToEdgeSmooth() {
        val bubble = bubbleView ?: return
        val params = bubbleParams ?: return
        val size = dp(50)
        val margin = dp(10)
        val startX = params.x
        val targetX = if (startX + size / 2 < screenWidth() / 2) margin else (screenWidth() - size - margin).coerceAtLeast(margin)

        snapAnimator?.cancel()
        snapAnimator = ValueAnimator.ofInt(startX, targetX).apply {
            duration = 220
            interpolator = OvershootInterpolator(0.9f)
            addUpdateListener { anim ->
                params.x = anim.animatedValue as Int
                runCatching { windowManager.updateViewLayout(bubble, params) }
            }
            start()
        }
    }

    private fun clampBubbleToScreen() {
        val bubble = bubbleView ?: return
        val params = bubbleParams ?: return
        val size = dp(50)
        val margin = dp(10)
        params.x = if (params.x < screenWidth() / 2) margin else (screenWidth() - size - margin).coerceAtLeast(margin)
        params.y = params.y.coerceIn(dp(36), (screenHeight() - size - dp(48)).coerceAtLeast(dp(36)))
        runCatching { windowManager.updateViewLayout(bubble, params) }
    }

    private fun togglePanel() {
        if (isPanelOpen) collapsePanel() else expandPanel()
    }

    private fun collapsePanel() {
        isPanelOpen = false
        bubbleView?.animate()?.alpha(0.75f)?.setDuration(150)?.start()
        val existing = panelView ?: return
        panelView = null
        existing.animate()
            .alpha(0f)
            .scaleX(0.92f)
            .scaleY(0.92f)
            .setDuration(120)
            .setInterpolator(DecelerateInterpolator())
            .withEndAction {
                runCatching { windowManager.removeView(existing) }
            }
            .start()
    }

    private fun expandPanel() {
        collapsePanel()
        isPanelOpen = true
        bubbleView?.animate()?.alpha(1.0f)?.setDuration(120)?.start()

        val container = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(11), dp(11), dp(11), dp(11))
            background = GradientDrawable().apply {
                setColor(Color.parseColor("#F514151A"))
                cornerRadius = dp(18).toFloat()
                setStroke(dp(1), Color.parseColor("#885865F2"))
            }
            elevation = dp(16).toFloat()
        }

        // Row 1: Markdown tools
        val row1 = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL }
        val fmtButtons = listOf(
            "B" to FormatAction.BOLD,
            "I" to FormatAction.ITALIC,
            "BI" to FormatAction.BOLD_ITALIC,
            "U" to FormatAction.UNDERLINE,
            "S" to FormatAction.STRIKETHROUGH,
            "|| ||" to FormatAction.SPOILER,
            "</>" to FormatAction.INLINE_CODE,
            "```" to FormatAction.CODE_BLOCK,
            "± Diff" to FormatAction.DIFF_BLOCK,
            "> Цитата" to FormatAction.QUOTE,
            "H1" to FormatAction.HEADING_1,
            "H2" to FormatAction.HEADING_2,
            "-#" to FormatAction.SUBTEXT,
            "•≡" to FormatAction.BULLET_LIST,
            "╔╗" to FormatAction.FRAME_BOX,
            "Tx" to FormatAction.CLEAR_FORMATTING
        )
        for ((label, action) in fmtButtons) {
            row1.addView(makeChip(label) {
                applyToDiscord { DiscordMarkdown.apply(it, action) }
            })
        }
        container.addView(wrapScroll(row1))

        // Row 2: ANSI Colors + Unicode + Timestamp
        val row2 = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            setPadding(0, dp(7), 0, 0)
        }
        val ansiColors = listOf(
            "#DC322F" to AnsiColor.RED,
            "#859900" to AnsiColor.GREEN,
            "#B58900" to AnsiColor.YELLOW,
            "#268BD2" to AnsiColor.BLUE,
            "#D33682" to AnsiColor.PINK,
            "#2AA198" to AnsiColor.CYAN,
            "#FFFFFF" to AnsiColor.WHITE
        )
        for ((hex, color) in ansiColors) {
            row2.addView(makeColorDot(hex) {
                applyToDiscord { DiscordMarkdown.wrapAnsi(it, color, bold = true) }
            })
        }
        row2.addView(makeChip("🌈", "ANSI Радуга") {
            applyToDiscord { DiscordMarkdown.wrapAnsiRainbow(it, DiscordMarkdown.AnsiRainbowPalette.RAINBOW, byWord = false, bold = true) }
        })
        val unicodeBtns = listOf(
            "ᴀʙᴄ" to UnicodeStyle.SMALL_CAPS,
            "𝐀𝐛𝐜" to UnicodeStyle.SERIF_BOLD,
            "【 】" to UnicodeStyle.WIDE_BRACKETS,
            "『 』" to UnicodeStyle.JAPANESE_BRACKETS
        )
        for ((label, style) in unicodeBtns) {
            row2.addView(makeChip(label, "#00A8FC") {
                applyToDiscord { DiscordMarkdown.applyUnicodeStyle(it, style) }
            })
        }
        row2.addView(makeChip("🕒 Время") {
            applyToDiscord(insertAtCaretOnly = true) {
                DiscordMarkdown.formatTimestamp(0, "R")
            }
        })
        container.addView(wrapScroll(row2))

        // Row 3: Custom User Templates + Studio + Close
        val row3 = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            setPadding(0, dp(7), 0, 0)
        }
        for (tpl in TemplateStore.getTemplates(this)) {
            row3.addView(makeChip("⭐ ${tpl.name}", "#C9CDFB") {
                applyToDiscord { DiscordMarkdown.applyTemplate(tpl.content, it) }
            })
        }
        row3.addView(makeChip("✦ Студия", "#57F287") {
            collapsePanel()
            startActivity(Intent(this, MainActivity::class.java).apply {
                flags = Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_SINGLE_TOP
            })
        })
        row3.addView(makeChip("✕", "#F23F43") { collapsePanel() })
        container.addView(wrapScroll(row3))

        val maxW = (screenWidth() * 0.94).toInt()
        container.measure(
            View.MeasureSpec.makeMeasureSpec(maxW, View.MeasureSpec.AT_MOST),
            View.MeasureSpec.makeMeasureSpec(0, View.MeasureSpec.UNSPECIFIED)
        )
        val panelH = container.measuredHeight
        val bubbleY = bubbleParams?.y ?: dp(200)
        val bubbleH = dp(50)

        val placeAbove = bubbleY + bubbleH + dp(14) + panelH > screenHeight() - dp(36)
        val targetY = if (placeAbove) {
            (bubbleY - panelH - dp(8)).coerceAtLeast(dp(36))
        } else {
            (bubbleY + bubbleH + dp(8)).coerceAtMost((screenHeight() - panelH - dp(36)).coerceAtLeast(dp(36)))
        }

        val params = WindowManager.LayoutParams(
            maxW,
            WindowManager.LayoutParams.WRAP_CONTENT,
            WindowManager.LayoutParams.TYPE_APPLICATION_OVERLAY,
            WindowManager.LayoutParams.FLAG_NOT_FOCUSABLE or WindowManager.LayoutParams.FLAG_WATCH_OUTSIDE_TOUCH,
            PixelFormat.TRANSLUCENT
        ).apply {
            gravity = Gravity.TOP or Gravity.CENTER_HORIZONTAL
            y = targetY
        }

        container.setOnTouchListener { _, ev ->
            if (ev.action == MotionEvent.ACTION_OUTSIDE) {
                collapsePanel()
                true
            } else {
                false
            }
        }

        container.alpha = 0f
        container.scaleX = 0.88f
        container.scaleY = 0.88f
        container.translationY = if (placeAbove) dp(10).toFloat() else -dp(10).toFloat()

        panelView = container
        windowManager.addView(container, params)

        container.animate()
            .alpha(1f)
            .scaleX(1f)
            .scaleY(1f)
            .translationY(0f)
            .setDuration(180)
            .setInterpolator(OvershootInterpolator(1.05f))
            .start()
    }

    private fun wrapScroll(child: View): HorizontalScrollView =
        HorizontalScrollView(this).apply {
            isHorizontalScrollBarEnabled = false
            addView(child)
        }

    private fun makeChip(label: String, textHex: String = "#DBDEE1", onClick: () -> Unit): TextView {
        return TextView(this).apply {
            text = label
            textSize = 13f
            setTextColor(Color.parseColor(textHex))
            setPadding(dp(12), dp(8), dp(12), dp(8))
            background = GradientDrawable().apply {
                setColor(Color.parseColor("#24262C"))
                cornerRadius = dp(9).toFloat()
                setStroke(dp(1), Color.parseColor("#2AFFFFFF"))
            }
            val lp = LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.WRAP_CONTENT,
                LinearLayout.LayoutParams.WRAP_CONTENT
            ).apply { marginEnd = dp(6) }
            layoutParams = lp
            setOnClickListener { v ->
                v.performHapticFeedback(HapticFeedbackConstants.KEYBOARD_TAP)
                v.animate().scaleX(0.92f).scaleY(0.92f).setDuration(60).withEndAction {
                    v.animate().scaleX(1f).scaleY(1f).setDuration(90).start()
                    onClick()
                }.start()
            }
        }
    }

    private fun makeColorDot(hex: String, onClick: () -> Unit): View {
        val size = dp(28)
        return View(this).apply {
            background = GradientDrawable().apply {
                shape = GradientDrawable.OVAL
                setColor(Color.parseColor(hex))
                setStroke(dp(1), Color.parseColor("#88FFFFFF"))
            }
            val lp = LinearLayout.LayoutParams(size, size).apply {
                gravity = Gravity.CENTER_VERTICAL
                marginEnd = dp(7)
            }
            layoutParams = lp
            setOnClickListener { v ->
                v.performHapticFeedback(HapticFeedbackConstants.KEYBOARD_TAP)
                onClick()
            }
        }
    }

    private fun applyToDiscord(insertAtCaretOnly: Boolean = false, transform: (String) -> String) {
        val svc = DiscordAccessibilityService.instance
        if (svc == null) {
            Toast.makeText(this, "Включи «Спец. возможности» для Discord Text Studio", Toast.LENGTH_SHORT).show()
            return
        }
        val ok = svc.formatActiveInput(insertAtCaretOnly, transform)
        if (!ok) {
            Toast.makeText(this, "Поставь курсор в поле ввода сообщения Discord", Toast.LENGTH_SHORT).show()
        } else {
            collapsePanel()
        }
    }
}
