package io.github.eushullyhub

import android.app.Activity
import android.content.Context
import android.content.SharedPreferences
import android.content.res.Configuration
import android.os.Environment
import java.io.File
import java.util.Locale

object AppSettings {
    private const val PREFS = "eushullyhub_prefs"
    private const val KEY_LANG = "app_language"         // "", "zh", "en", "ja"
    private const val KEY_PALETTE = "color_palette"     // "indigo", "rose", "emerald", "amber", "slate"
    private const val KEY_DEFAULT_CP = "default_cp"     // 0=auto, 932, 936
    private const val KEY_USE_SHARED = "use_shared_dir"
    private const val KEY_GAMEPAD = "virtual_gamepad_default"
    private const val KEY_GAME_CP_PREFIX = "game_cp_"

    private fun prefs(context: Context): SharedPreferences =
        context.applicationContext.getSharedPreferences(PREFS, Context.MODE_PRIVATE)

    fun getLanguage(context: Context): String = prefs(context).getString(KEY_LANG, "") ?: ""
    fun setLanguage(context: Context, lang: String) = prefs(context).edit().putString(KEY_LANG, lang).apply()

    fun getPalette(context: Context): String = prefs(context).getString(KEY_PALETTE, "indigo") ?: "indigo"
    fun setPalette(context: Context, palette: String) = prefs(context).edit().putString(KEY_PALETTE, palette).apply()

    fun getDefaultCodePage(context: Context): Int = prefs(context).getInt(KEY_DEFAULT_CP, 0)
    fun setDefaultCodePage(context: Context, cp: Int) = prefs(context).edit().putInt(KEY_DEFAULT_CP, cp).apply()

    fun getGameCodePage(context: Context, gameId: String): Int =
        prefs(context).getInt(KEY_GAME_CP_PREFIX + gameId, getDefaultCodePage(context))

    fun setGameCodePage(context: Context, gameId: String, cp: Int) =
        prefs(context).edit().putInt(KEY_GAME_CP_PREFIX + gameId, cp).apply()

    fun useSharedStorage(context: Context): Boolean = prefs(context).getBoolean(KEY_USE_SHARED, false)
    fun setUseSharedStorage(context: Context, shared: Boolean) = prefs(context).edit().putBoolean(KEY_USE_SHARED, shared).apply()

    fun virtualGamepadDefault(context: Context): Boolean = prefs(context).getBoolean(KEY_GAMEPAD, false)
    fun setVirtualGamepadDefault(context: Context, enabled: Boolean) = prefs(context).edit().putBoolean(KEY_GAMEPAD, enabled).apply()

    fun effectiveLocale(context: Context): Locale {
        val code = getLanguage(context)
        if (code.isBlank()) return Locale.getDefault()
        return when (code) {
            "zh" -> Locale.SIMPLIFIED_CHINESE
            "ja" -> Locale.JAPANESE
            else -> Locale.ENGLISH
        }
    }

    fun wrapContext(base: Context): Context {
        val code = getLanguage(base)
        if (code.isBlank()) return base
        val locale = effectiveLocale(base)
        Locale.setDefault(locale)
        val cfg = Configuration(base.resources.configuration)
        cfg.setLocale(locale)
        return base.createConfigurationContext(cfg)
    }

    fun applyTheme(activity: Activity) {
        val styleRes = when (getPalette(activity)) {
            "monet" -> R.style.Theme_Launcher_Palette_Monet
            "sakura" -> R.style.Theme_Launcher_Palette_Sakura
            "ocean" -> R.style.Theme_Launcher_Palette_Ocean
            "forest" -> R.style.Theme_Launcher_Palette_Forest
            "amber" -> R.style.Theme_Launcher_Palette_Amber
            "violet" -> R.style.Theme_Launcher_Palette_Violet
            else -> R.style.Theme_Launcher
        }
        activity.setTheme(styleRes)
    }
}

object AppStorage {
    fun rootDir(context: Context): File {
        if (AppSettings.useSharedStorage(context)) {
            val ext = Environment.getExternalStorageDirectory()
            if (ext != null && ext.canWrite()) {
                val dir = File(ext, "EushullyHub")
                dir.mkdirs()
                return dir
            }
        }
        val base = context.getExternalFilesDir(null) ?: context.filesDir
        base.mkdirs()
        return base
    }

    fun gamesDir(context: Context): File = File(rootDir(context), "games").apply { mkdirs() }
    fun savesRootDir(context: Context): File = File(rootDir(context), "saves").apply { mkdirs() }
    fun gameSaveDir(context: Context, gameId: String): File = File(savesRootDir(context), gameId).apply { mkdirs() }
    fun cacheDir(context: Context): File = File(context.cacheDir, "eushully_tmp").apply { mkdirs() }
    fun fontsDir(context: Context): File = File(rootDir(context), "fonts").apply { mkdirs() }
}
