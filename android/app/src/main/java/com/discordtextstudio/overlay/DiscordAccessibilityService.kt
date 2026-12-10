package com.discordtextstudio.overlay

import android.accessibilityservice.AccessibilityService
import android.content.ClipData
import android.content.ClipboardManager
import android.content.Context
import android.os.Bundle
import android.view.accessibility.AccessibilityEvent
import android.view.accessibility.AccessibilityNodeInfo

class DiscordAccessibilityService : AccessibilityService() {

    companion object {
        @Volatile
        var instance: DiscordAccessibilityService? = null
            private set

        @Volatile
        var isInDiscord: Boolean = false
            private set

        private val DISCORD_PACKAGES = setOf(
            "com.discord",
            "com.discord.canary",
            "com.discord.ptb"
        )
    }

    override fun onServiceConnected() {
        super.onServiceConnected()
        instance = this
    }

    override fun onAccessibilityEvent(event: AccessibilityEvent?) {
        if (event == null) return
        val pkg = event.packageName?.toString() ?: return
        if (pkg == packageName) return

        val nowDiscord = pkg in DISCORD_PACKAGES
        if (nowDiscord != isInDiscord) {
            isInDiscord = nowDiscord
            FloatingOverlayService.notifyAppChanged(this, nowDiscord)
        }
    }

    override fun onInterrupt() {}

    override fun onDestroy() {
        instance = null
        isInDiscord = false
        super.onDestroy()
    }

    fun formatActiveInput(insertAtCaretOnly: Boolean = false, transform: (String) -> String): Boolean {
        val root = rootInActiveWindow ?: return false
        val target = findEditableNode(root) ?: return false

        val currentText = if (target.isShowingHintText) "" else (target.text?.toString() ?: "")
        val selStart = target.textSelectionStart
        val selEnd = target.textSelectionEnd

        val hasSelection = selStart >= 0 && selEnd > selStart && selEnd <= currentText.length
        val hasCaret = selStart >= 0 && selStart <= currentText.length

        val newFullText: String
        val newSelStart: Int
        val newSelEnd: Int

        if (hasSelection) {
            val selected = currentText.substring(selStart, selEnd)
            val replaced = transform(selected)
            newFullText = currentText.substring(0, selStart) + replaced + currentText.substring(selEnd)
            newSelStart = selStart
            newSelEnd = selStart + replaced.length
        } else if (insertAtCaretOnly && hasCaret) {
            val inserted = transform("")
            newFullText = currentText.substring(0, selStart) + inserted + currentText.substring(selStart)
            newSelStart = selStart + inserted.length
            newSelEnd = newSelStart
        } else {
            val replaced = transform(currentText)
            newFullText = replaced
            newSelStart = replaced.length
            newSelEnd = replaced.length
        }

        val setTextArgs = Bundle().apply {
            putCharSequence(AccessibilityNodeInfo.ACTION_ARGUMENT_SET_TEXT_CHARSEQUENCE, newFullText)
        }
        val ok = target.performAction(AccessibilityNodeInfo.ACTION_SET_TEXT, setTextArgs)
        if (ok) {
            val selArgs = Bundle().apply {
                putInt(AccessibilityNodeInfo.ACTION_ARGUMENT_SELECTION_START_INT, newSelStart)
                putInt(AccessibilityNodeInfo.ACTION_ARGUMENT_SELECTION_END_INT, newSelEnd)
            }
            target.performAction(AccessibilityNodeInfo.ACTION_SET_SELECTION, selArgs)
            return true
        }

        val cm = getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager
        cm.setPrimaryClip(ClipData.newPlainText("DiscordTextStudio", newFullText))
        return target.performAction(AccessibilityNodeInfo.ACTION_PASTE)
    }

    private fun findEditableNode(root: AccessibilityNodeInfo): AccessibilityNodeInfo? {
        val focused = root.findFocus(AccessibilityNodeInfo.FOCUS_INPUT)
        if (focused != null && focused.isEditable && focused.isVisibleToUser) return focused
        return findFirstEditable(root)
    }

    private fun findFirstEditable(node: AccessibilityNodeInfo): AccessibilityNodeInfo? {
        if (node.isEditable && node.isFocused && node.isVisibleToUser) return node
        for (i in 0 until node.childCount) {
            val child = node.getChild(i) ?: continue
            val found = findFirstEditable(child)
            if (found != null) return found
        }
        if (node.isEditable && node.isVisibleToUser) return node
        return null
    }
}
