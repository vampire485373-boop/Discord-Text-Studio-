package com.discordtextstudio.overlay

import android.content.Context
import org.json.JSONArray
import org.json.JSONObject

data class UserTemplate(val name: String, val content: String)

object TemplateStore {
    private const val PREFS = "ds_studio_prefs"
    private const val KEY_TEMPLATES = "custom_templates"
    private const val KEY_SHOW_EVERYWHERE = "show_everywhere"

    fun isShowEverywhere(context: Context): Boolean =
        context.getSharedPreferences(PREFS, Context.MODE_PRIVATE)
            .getBoolean(KEY_SHOW_EVERYWHERE, false)

    fun setShowEverywhere(context: Context, value: Boolean) {
        context.getSharedPreferences(PREFS, Context.MODE_PRIVATE)
            .edit().putBoolean(KEY_SHOW_EVERYWHERE, value).apply()
    }

    fun getTemplates(context: Context): List<UserTemplate> {
        val raw = context.getSharedPreferences(PREFS, Context.MODE_PRIVATE)
            .getString(KEY_TEMPLATES, null) ?: return defaultTemplates()
        return try {
            val arr = JSONArray(raw)
            (0 until arr.length()).map { i ->
                val obj = arr.getJSONObject(i)
                UserTemplate(obj.getString("name"), obj.getString("content"))
            }
        } catch (_: Exception) {
            defaultTemplates()
        }
    }

    fun saveTemplate(context: Context, name: String, content: String) {
        val list = getTemplates(context).filterNot { it.name.equals(name, ignoreCase = true) }.toMutableList()
        list.add(UserTemplate(name, content))
        persist(context, list)
    }

    fun deleteTemplate(context: Context, name: String) {
        val list = getTemplates(context).filterNot { it.name.equals(name, ignoreCase = true) }
        persist(context, list)
    }

    private fun persist(context: Context, list: List<UserTemplate>) {
        val arr = JSONArray()
        for (t in list) {
            arr.put(JSONObject().apply {
                put("name", t.name)
                put("content", t.content)
            })
        }
        context.getSharedPreferences(PREFS, Context.MODE_PRIVATE)
            .edit().putString(KEY_TEMPLATES, arr.toString()).apply()
    }

    private fun defaultTemplates(): List<UserTemplate> = listOf(
        UserTemplate(
            "Объявление",
            "# 📢 Объявление\n> {text}\n\n✦ ────── • ────── ✦\n-# Опубликовано {date}"
        ),
        UserTemplate(
            "Рамка поста",
            "╭────── ✦ ──────╮\n**{text}**\n╰────── ✦ ──────╯"
        )
    )
}
