package io.github.eushullyhub

import android.Manifest
import android.app.Activity
import android.app.Dialog
import android.app.UiModeManager
import android.content.Context
import android.content.Intent
import android.content.SharedPreferences
import android.content.pm.PackageManager
import android.content.res.Configuration
import android.content.res.Resources
import android.os.Build
import android.os.Bundle
import android.os.Environment
import android.os.StatFs
import android.util.Log
import android.view.ContextThemeWrapper
import java.io.DataInputStream
import java.io.File
import java.io.IOException
import java.nio.file.Files
import java.nio.file.LinkOption
import java.nio.file.Path
import java.nio.file.StandardOpenOption
import java.util.Locale
import java.util.concurrent.ConcurrentHashMap
import java.util.concurrent.atomic.AtomicBoolean

enum class GameSortMode(val key: String) {
    CATALOG("catalog"),
    NAME("name"),
    RELEASE_DATE("release_date");

    companion object {
        fun fromKey(raw: String?): GameSortMode =
            values().firstOrNull { it.key == raw } ?: CATALOG
    }
}

object AppSettings {
    private const val PREFS_NAME = "eushullyhub_settings"
    private const val KEY_THEME_MODE = "theme_mode"
    private const val KEY_COLOR_PALETTE = "color_palette"
    private const val KEY_CUSTOM_PALETTE_COLOR = "custom_palette_color"
    private const val KEY_LANGUAGE = "app_language"
    private const val KEY_GAME_SORT = "game_sort"
    private const val KEY_FAVORITE_GAME_IDS = "favorite_game_ids"
    private const val KEY_ONLINE_INSTALL = "online_install_enabled"
    private const val KEY_CHECK_FOR_UPDATES = "check_for_updates"
    private const val KEY_ONBOARDING_COMPLETE = "onboarding_complete"
    private const val KEY_PUBLIC_STORAGE = "public_storage"
    private const val KEY_PUBLIC_STORAGE_DIRECTORY = "public_storage_directory"
    private const val KEY_AUTO_DETECT_ENCODING = "auto_detect_encoding"
    private const val KEY_DOWNLOAD_CONCURRENCY = "download_concurrency"
    private const val KEY_BASE_SIZE_PREFIX = "base_size_"
    private const val KEY_DEFAULT_CP = "default_cp"
    private const val KEY_GAME_CP_PREFIX = "game_cp_"
    private const val KEY_FLOATING_MODIFIER = "floating_modifier_enabled"
    private const val KEY_FLOATING_MENU_ORDER = "floating_menu_order"
    private const val KEY_CTRL_OVERLAY = "ctrl_overlay_enabled"
    private const val KEY_SCREENSHOT_OVERLAY = "screenshot_overlay_enabled"
    private const val KEY_SPEED_PREFIX = "game_speed_pct_"
    private const val KEY_RUNNING_GAME_ID = "running_game_id"
    private const val LANG_FILE_NAME = ".app_lang"
    private const val THEME_FILE_NAME = ".app_theme"
    private const val PALETTE_FILE_NAME = ".app_palette"
    private const val CUSTOM_PALETTE_COLOR_FILE_NAME = ".app_palette_color"
    private const val RUNNING_GAME_FILE_NAME = ".running_game_id"
    private const val GAME_PREFS_DIR_NAME = ".game_prefs"

    const val THEME_AUTO = 0
    const val THEME_LIGHT = 1
    const val THEME_DARK = 2

    const val PALETTE_MONET = "monet"
    const val PALETTE_INDIGO = "indigo"
    const val PALETTE_SAKURA = "sakura"
    const val PALETTE_OCEAN = "ocean"
    const val PALETTE_FOREST = "forest"
    const val PALETTE_AMBER = "amber"
    const val PALETTE_VIOLET = "violet"
    const val PALETTE_CUSTOM = "custom"
    const val DEFAULT_CUSTOM_PALETTE_COLOR = 0xFFD84374.toInt()

    const val LANG_AUTO = ""
    const val LANG_ZH = "zh"
    const val LANG_JA = "ja"
    const val LANG_EN = "en"

    const val MIN_DOWNLOAD_CONCURRENCY = 1
    const val MAX_DOWNLOAD_CONCURRENCY = 16
    const val DEFAULT_DOWNLOAD_CONCURRENCY = 8

    const val DEFAULT_GAME_SPEED_PCT = 100
    const val MIN_GAME_SPEED_PCT = 50
    const val MAX_GAME_SPEED_PCT = 800

    const val DEFAULT_BG0_BYTES = 4_247_135_795L

    private val initialSystemLocale: Locale = try {
        Resources.getSystem()?.configuration?.locales?.takeIf { !it.isEmpty }?.get(0)
            ?: Locale.getDefault()
    } catch (_: Throwable) {
        Locale.getDefault()
    }

    private fun prefs(context: Context): SharedPreferences =
        context.applicationContext.getSharedPreferences(PREFS_NAME, Context.MODE_PRIVATE)

    @Volatile private var cachedThemeMode: Int? = null
    @Volatile private var cachedColorPalette: String? = null
    @Volatile private var cachedCustomPaletteColor: Int? = null
    @Volatile private var cachedLanguageMode: String? = null

    // --- Theme (Day / Night / Auto) ---

    fun getThemeMode(context: Context): Int {
        cachedThemeMode?.let { return it }
        val resolved = try {
            val f = File(context.filesDir, THEME_FILE_NAME)
            if (f.isFile) {
                f.readText(Charsets.UTF_8).trim().toIntOrNull()?.coerceIn(THEME_AUTO, THEME_DARK)
            } else null
        } catch (_: Throwable) {
            null
        } ?: prefs(context).getInt(KEY_THEME_MODE, THEME_AUTO).coerceIn(THEME_AUTO, THEME_DARK)
        cachedThemeMode = resolved
        return resolved
    }

    fun setThemeMode(context: Context, mode: Int) {
        val valid = mode.coerceIn(THEME_AUTO, THEME_DARK)
        cachedThemeMode = valid
        prefs(context).edit().putInt(KEY_THEME_MODE, valid).apply()
        try {
            File(context.filesDir, THEME_FILE_NAME).writeText(valid.toString(), Charsets.UTF_8)
        } catch (_: Throwable) {
        }
        applyPlatformNightMode(context, valid)
    }

    fun applyPlatformNightMode(context: Context, mode: Int = getThemeMode(context)) {
        if (Build.VERSION.SDK_INT >= 31) {
            try {
                val mgr = context.getSystemService(Context.UI_MODE_SERVICE) as? UiModeManager
                val nightMode = when (mode) {
                    THEME_LIGHT -> UiModeManager.MODE_NIGHT_NO
                    THEME_DARK -> UiModeManager.MODE_NIGHT_YES
                    else -> UiModeManager.MODE_NIGHT_AUTO
                }
                mgr?.setApplicationNightMode(nightMode)
            } catch (_: Throwable) {
            }
        }
    }

    fun systemNightBits(): Int =
        Resources.getSystem().configuration.uiMode and Configuration.UI_MODE_NIGHT_MASK

    fun effectiveNightBits(mode: Int): Int = when (mode) {
        THEME_LIGHT -> Configuration.UI_MODE_NIGHT_NO
        THEME_DARK -> Configuration.UI_MODE_NIGHT_YES
        else -> systemNightBits()
    }

    fun effectiveNightBits(context: Context): Int = effectiveNightBits(getThemeMode(context))

    // --- Color Palette (Material You Monet + 6 curated palettes + custom) ---

    fun isMonetSupported(): Boolean = Build.VERSION.SDK_INT >= 31

    fun defaultColorPalette(): String = if (isMonetSupported()) PALETTE_MONET else PALETTE_INDIGO

    fun availableColorPalettes(): List<String> = buildList {
        if (isMonetSupported()) add(PALETTE_MONET)
        add(PALETTE_INDIGO)
        add(PALETTE_SAKURA)
        add(PALETTE_OCEAN)
        add(PALETTE_FOREST)
        add(PALETTE_AMBER)
        add(PALETTE_VIOLET)
        add(PALETTE_CUSTOM)
    }

    private fun normalizeColorPalette(raw: String?): String = when (raw?.trim()?.lowercase(Locale.ROOT)) {
        PALETTE_MONET -> if (isMonetSupported()) PALETTE_MONET else PALETTE_INDIGO
        PALETTE_INDIGO -> PALETTE_INDIGO
        PALETTE_SAKURA -> PALETTE_SAKURA
        PALETTE_OCEAN -> PALETTE_OCEAN
        PALETTE_FOREST -> PALETTE_FOREST
        PALETTE_AMBER -> PALETTE_AMBER
        PALETTE_VIOLET -> PALETTE_VIOLET
        PALETTE_CUSTOM -> PALETTE_CUSTOM
        else -> defaultColorPalette()
    }

    fun getCustomPaletteColor(context: Context): Int {
        cachedCustomPaletteColor?.let { return it }
        val resolved = try {
            val f = File(context.filesDir, CUSTOM_PALETTE_COLOR_FILE_NAME)
            val fromFile = if (f.isFile) CustomPalette.parseHex(f.readText(Charsets.UTF_8)) else null
            fromFile ?: CustomPalette.sanitizeSeed(
                prefs(context).getInt(KEY_CUSTOM_PALETTE_COLOR, DEFAULT_CUSTOM_PALETTE_COLOR)
            )
        } catch (_: Throwable) {
            CustomPalette.sanitizeSeed(
                prefs(context).getInt(KEY_CUSTOM_PALETTE_COLOR, DEFAULT_CUSTOM_PALETTE_COLOR)
            )
        }
        cachedCustomPaletteColor = resolved
        return resolved
    }

    fun setCustomPaletteColor(context: Context, color: Int) {
        val valid = CustomPalette.sanitizeSeed(color)
        cachedCustomPaletteColor = valid
        prefs(context).edit().putInt(KEY_CUSTOM_PALETTE_COLOR, valid).apply()
        try {
            File(context.filesDir, CUSTOM_PALETTE_COLOR_FILE_NAME)
                .writeText(CustomPalette.formatHex(valid), Charsets.UTF_8)
        } catch (_: Throwable) {
        }
    }

    fun getColorPalette(context: Context): String {
        cachedColorPalette?.let { return it }
        val resolved = try {
            val f = File(context.filesDir, PALETTE_FILE_NAME)
            if (f.isFile) {
                normalizeColorPalette(f.readText(Charsets.UTF_8))
            } else null
        } catch (_: Throwable) {
            null
        } ?: normalizeColorPalette(prefs(context).getString(KEY_COLOR_PALETTE, null))
        cachedColorPalette = resolved
        return resolved
    }

    fun setColorPalette(context: Context, palette: String) {
        val valid = normalizeColorPalette(palette)
        cachedColorPalette = valid
        prefs(context).edit().putString(KEY_COLOR_PALETTE, valid).apply()
        try {
            File(context.filesDir, PALETTE_FILE_NAME).writeText(valid, Charsets.UTF_8)
        } catch (_: Throwable) {
        }
    }

    fun resolveThemeRes(context: Context, palette: String = getColorPalette(context)): Int =
        when (normalizeColorPalette(palette)) {
            PALETTE_MONET -> R.style.Theme_Launcher_Palette_Monet
            PALETTE_SAKURA -> R.style.Theme_Launcher_Palette_Sakura
            PALETTE_OCEAN -> R.style.Theme_Launcher_Palette_Ocean
            PALETTE_FOREST -> R.style.Theme_Launcher_Palette_Forest
            PALETTE_AMBER -> R.style.Theme_Launcher_Palette_Amber
            PALETTE_VIOLET -> R.style.Theme_Launcher_Palette_Violet
            else -> R.style.Theme_Launcher
        }

    // --- Language ---

    private fun normalizeLang(raw: String?): String = when (raw?.trim()?.lowercase(Locale.ROOT)) {
        LANG_ZH -> LANG_ZH
        LANG_JA -> LANG_JA
        LANG_EN -> LANG_EN
        else -> LANG_AUTO
    }

    fun getLanguageMode(context: Context): String {
        cachedLanguageMode?.let { return it }
        val resolved = try {
            val f = File(context.filesDir, LANG_FILE_NAME)
            if (f.isFile) normalizeLang(f.readText(Charsets.UTF_8)) else null
        } catch (_: Throwable) {
            null
        } ?: normalizeLang(prefs(context).getString(KEY_LANGUAGE, LANG_AUTO))
        cachedLanguageMode = resolved
        return resolved
    }

    fun setLanguageMode(context: Context, lang: String) {
        val valid = normalizeLang(lang)
        cachedLanguageMode = valid
        prefs(context).edit().putString(KEY_LANGUAGE, valid).apply()
        try {
            File(context.filesDir, LANG_FILE_NAME).writeText(valid, Charsets.UTF_8)
        } catch (_: Throwable) {
        }
        Locale.setDefault(resolveLocaleForMode(valid))
    }

    fun systemLocale(): Locale =
        Resources.getSystem().configuration.locales.takeIf { !it.isEmpty }?.get(0)
            ?: initialSystemLocale

    private fun resolveLocaleForMode(mode: String): Locale = when (mode) {
        LANG_ZH -> Locale.SIMPLIFIED_CHINESE
        LANG_JA -> Locale.JAPANESE
        LANG_EN -> Locale.ENGLISH
        else -> systemLocale()
    }

    fun resolveLocale(context: Context): Locale =
        resolveLocaleForMode(getLanguageMode(context))

    fun effectiveLocale(context: Context): Locale = resolveLocale(context)

    private fun buildThemeOverrideConfiguration(base: Context): Configuration? {
        val mode = getThemeMode(base)
        val desiredNightBits = when (mode) {
            THEME_LIGHT -> Configuration.UI_MODE_NIGHT_NO
            THEME_DARK -> Configuration.UI_MODE_NIGHT_YES
            else -> systemNightBits()
        }
        val desiredLocale = resolveLocale(base)
        Locale.setDefault(desiredLocale)

        val currentCfg = base.resources.configuration
        val currentBits = currentCfg.uiMode and Configuration.UI_MODE_NIGHT_MASK
        val currentLocale = currentCfg.locales.takeIf { !it.isEmpty }?.get(0) ?: Locale.getDefault()

        val nightMatches = desiredNightBits == Configuration.UI_MODE_NIGHT_UNDEFINED || currentBits == desiredNightBits
        val localeMatches = currentLocale.language == desiredLocale.language &&
            (desiredLocale.country.isEmpty() || currentLocale.country == desiredLocale.country)
        val forceExplicitNightContext = mode != THEME_AUTO && desiredNightBits != Configuration.UI_MODE_NIGHT_UNDEFINED

        if (nightMatches && localeMatches && !forceExplicitNightContext) return null

        val overrideCfg = Configuration(currentCfg)
        if (!nightMatches || forceExplicitNightContext) {
            overrideCfg.uiMode = (overrideCfg.uiMode and Configuration.UI_MODE_NIGHT_MASK.inv()) or desiredNightBits
        }
        if (!localeMatches) {
            overrideCfg.setLocale(desiredLocale)
            overrideCfg.setLayoutDirection(desiredLocale)
        }
        return overrideCfg
    }

    fun wrapThemeContext(base: Context): Context {
        val overrideCfg = buildThemeOverrideConfiguration(base) ?: return base
        return base.createConfigurationContext(overrideCfg)
    }

    @JvmOverloads
    fun wrapDialogContext(base: Context, themeRes: Int = resolveThemeRes(base)): Context {
        val overrideCfg = buildThemeOverrideConfiguration(base)
        return ContextThemeWrapper(base, themeRes).apply {
            if (overrideCfg != null) {
                applyOverrideConfiguration(overrideCfg)
            }
        }
    }

    // --- Sorting, Onboarding, Storage, Online Install ---

    fun getGameSortMode(context: Context): GameSortMode =
        GameSortMode.fromKey(prefs(context).getString(KEY_GAME_SORT, null))

    fun setGameSortMode(context: Context, mode: GameSortMode) {
        prefs(context).edit().putString(KEY_GAME_SORT, mode.key).apply()
    }

    fun getFavoriteGameIds(context: Context): Set<String> {
        val raw = try {
            prefs(context).getStringSet(KEY_FAVORITE_GAME_IDS, null)
        } catch (_: ClassCastException) {
            null
        } ?: return emptySet()
        return raw.asSequence()
            .filter { it.isNotBlank() }
            .toSet()
    }

    fun isGameFavorite(context: Context, gameId: String): Boolean {
        if (gameId.isBlank()) return false
        return gameId in getFavoriteGameIds(context)
    }

    fun setGameFavorite(context: Context, gameId: String, favorite: Boolean) {
        if (gameId.isBlank()) return
        val next = HashSet(getFavoriteGameIds(context))
        val changed = if (favorite) next.add(gameId) else next.remove(gameId)
        if (!changed) return
        prefs(context).edit().putStringSet(KEY_FAVORITE_GAME_IDS, next).apply()
    }

    fun toggleFavoriteGame(context: Context, gameId: String): Boolean {
        if (gameId.isBlank()) return false
        val next = HashSet(getFavoriteGameIds(context))
        val nowFavorite = if (next.contains(gameId)) {
            next.remove(gameId)
            false
        } else {
            next.add(gameId)
            true
        }
        prefs(context).edit().putStringSet(KEY_FAVORITE_GAME_IDS, next).apply()
        return nowFavorite
    }

    fun isOnboardingComplete(context: Context): Boolean =
        prefs(context).getBoolean(KEY_ONBOARDING_COMPLETE, false)

    fun completeOnboarding(context: Context, onlineInstallEnabled: Boolean) {
        prefs(context).edit()
            .putBoolean(KEY_ONLINE_INSTALL, onlineInstallEnabled)
            .putBoolean(KEY_ONBOARDING_COMPLETE, true)
            .apply()
    }

    fun prefersPublicStorage(context: Context): Boolean =
        prefs(context).getBoolean(KEY_PUBLIC_STORAGE, true)

    // Manual migration must be able to observe a failed write before retiring any files.
    @Throws(IOException::class)
    internal fun commitMigratedStorage(context: Context, enabled: Boolean) {
        if (!prefs(context).edit().putBoolean(KEY_PUBLIC_STORAGE, enabled).commit()) {
            throw IOException("Cannot persist storage location")
        }
    }

    fun setPublicStorage(context: Context, enabled: Boolean) {
        prefs(context).edit().putBoolean(KEY_PUBLIC_STORAGE, enabled).apply()
    }

    /** An optional absolute path overriding the default shared-storage directory. */
    fun getPublicStorageDirectory(context: Context): String? =
        prefs(context).getString(KEY_PUBLIC_STORAGE_DIRECTORY, null)
            ?.trim()
            ?.takeIf { it.isNotEmpty() && File(it).isAbsolute }

    /** Pass null (or the default path) to return to the default shared-storage directory. */
    fun setPublicStorageDirectory(context: Context, path: String?) {
        val clean = path?.trim()?.takeIf { it.isNotEmpty() && File(it).isAbsolute }
        val normalized = clean?.let { File(it).toPath().normalize() }
        val isDefault = normalized == AppStorage.defaultSharedStorageDirectory().toPath().normalize()
        val editor = prefs(context).edit()
        if (clean == null || isDefault) editor.remove(KEY_PUBLIC_STORAGE_DIRECTORY)
        else editor.putString(KEY_PUBLIC_STORAGE_DIRECTORY, normalized.toString())
        editor.apply()
    }

    fun isOnlineInstallEnabled(context: Context): Boolean =
        prefs(context).getBoolean(KEY_ONLINE_INSTALL, false)

    fun setOnlineInstallEnabled(context: Context, enabled: Boolean) {
        prefs(context).edit().putBoolean(KEY_ONLINE_INSTALL, enabled).apply()
    }

    fun isUpdateCheckEnabled(context: Context): Boolean =
        prefs(context).getBoolean(KEY_CHECK_FOR_UPDATES, true)

    fun setUpdateCheckEnabled(context: Context, enabled: Boolean) {
        prefs(context).edit().putBoolean(KEY_CHECK_FOR_UPDATES, enabled).apply()
    }

    fun isAutoDetectEncodingEnabled(context: Context): Boolean =
        prefs(context).getBoolean(KEY_AUTO_DETECT_ENCODING, true)

    fun setAutoDetectEncodingEnabled(context: Context, enabled: Boolean) {
        prefs(context).edit().putBoolean(KEY_AUTO_DETECT_ENCODING, enabled).apply()
    }

    fun normalizeDownloadConcurrency(raw: Int): Int =
        raw.coerceIn(MIN_DOWNLOAD_CONCURRENCY, MAX_DOWNLOAD_CONCURRENCY)

    fun getDownloadConcurrency(context: Context): Int =
        normalizeDownloadConcurrency(prefs(context).getInt(KEY_DOWNLOAD_CONCURRENCY, DEFAULT_DOWNLOAD_CONCURRENCY))

    fun setDownloadConcurrency(context: Context, concurrency: Int) {
        prefs(context).edit().putInt(KEY_DOWNLOAD_CONCURRENCY, normalizeDownloadConcurrency(concurrency)).apply()
    }

    fun defaultBaseGameSizeForUrl(cdnBaseUrl: String): Long {
        val clean = cdnBaseUrl.trimEnd('/')
        return when (clean) {
            "${OnlineInstaller.CDN_ROOT}/bg0" -> DEFAULT_BG0_BYTES
            "${OnlineInstaller.CDN_ROOT}/verita" -> 6_054_503_099L
            "${OnlineInstaller.CDN_ROOT}/himegari" -> 2_402_388_124L
            "${OnlineInstaller.CDN_ROOT}/kamidori" -> 4_781_253_789L
            "${OnlineInstaller.CDN_ROOT}/arterial" -> 5_238_792_232L
            "${OnlineInstaller.CDN_ROOT}/koukaku" -> 6_899_369_907L
            "${OnlineInstaller.CDN_ROOT}/ladea" -> 7_178_486_740L
            "${OnlineInstaller.CDN_ROOT}/rhapsody" -> 7_698_624_880L
            "${OnlineInstaller.CDN_ROOT}/sankai" -> 5_575_378_866L
            "${OnlineInstaller.CDN_ROOT}/amayui" -> 7_931_477_287L
            "${OnlineInstaller.CDN_ROOT}/verita-gaiden" -> 163_638_681L
            "${OnlineInstaller.CDN_ROOT}/fukan" -> 7_925_787_317L
            "${OnlineInstaller.CDN_ROOT}/tenmei" -> 8_767_973_626L
            "${OnlineInstaller.CDN_ROOT}/labyrinth" -> 6_967_799_133L
            "${OnlineInstaller.CDN_ROOT}/eien" -> 589_227_839L
            "${OnlineInstaller.CDN_ROOT}/soukai2" -> 1_905_582_533L
            "${OnlineInstaller.CDN_ROOT}/soukai1" -> 1_799_038_931L
            "${OnlineInstaller.CDN_ROOT}/tayuuta" -> 2_805_048_200L
            "${OnlineInstaller.CDN_ROOT}/mahou" -> 1_222_935_554L
            "${OnlineInstaller.CDN_ROOT}/meishoku" -> 2_644_840_935L
            "${OnlineInstaller.CDN_ROOT}/kuutei" -> 1_677_340_909L
            "${OnlineInstaller.CDN_ROOT}/genrin2" -> 2_243_692_956L
            "${OnlineInstaller.CDN_ROOT}/bg2" -> 1_455_690_281L
            else -> -1L
        }
    }

    fun getCachedBaseGameSize(context: Context, cdnBaseUrl: String): Long {
        val clean = cdnBaseUrl.trimEnd('/')
        val saved = prefs(context).getLong(KEY_BASE_SIZE_PREFIX + clean, -1L)
        return if (saved > 0L) saved else defaultBaseGameSizeForUrl(clean)
    }

    fun setCachedBaseGameSize(context: Context, cdnBaseUrl: String, totalBytes: Long) {
        if (totalBytes <= 0L) return
        val clean = cdnBaseUrl.trimEnd('/')
        prefs(context).edit().putLong(KEY_BASE_SIZE_PREFIX + clean, totalBytes).apply()
    }

    // --- Cross-process atomic file-backed settings ---

    private val SAFE_PREF_REGEX = Regex("[^A-Za-z0-9._-]")
    private const val GAME_PREF_MISSING = "\u0000__MISSING__"
    private val gamePrefCache = ConcurrentHashMap<String, String>()

    fun invalidateGamePrefCache() {
        gamePrefCache.clear()
    }

    private fun safePrefFileName(key: String): String {
        val safe = key.replace(SAFE_PREF_REGEX, "_")
        if (safe == key && safe.isNotEmpty() && safe != "." && safe != "..") return safe
        val crc = java.util.zip.CRC32()
        crc.update(key.toByteArray(Charsets.UTF_8))
        val suffix = String.format(Locale.ROOT, "%08x", crc.value)
        return "${safe.take(64)}_u$suffix"
    }

    private fun writeFileAtomically(target: File, value: String) {
        val dir = target.parentFile ?: return
        dir.mkdirs()
        val tmp = File(dir, ".${target.name}.${android.os.Process.myPid()}.${System.nanoTime()}.tmp")
        try {
            tmp.writeText(value, Charsets.UTF_8)
            if (!tmp.renameTo(target)) {
                target.writeText(value, Charsets.UTF_8)
            }
        } finally {
            if (tmp.exists()) tmp.delete()
        }
    }

    private fun writeGamePrefFile(context: Context, key: String, value: String) {
        val trimmed = value.trim()
        gamePrefCache[key] = trimmed
        try {
            val dir = File(context.applicationContext.filesDir, GAME_PREFS_DIR_NAME)
            writeFileAtomically(File(dir, safePrefFileName(key)), trimmed)
        } catch (_: Throwable) {
        }
    }

    @Suppress("unused")
    private fun deleteGamePrefFile(context: Context, key: String) {
        gamePrefCache[key] = GAME_PREF_MISSING
        try {
            val dir = File(context.applicationContext.filesDir, GAME_PREFS_DIR_NAME)
            val f = File(dir, safePrefFileName(key))
            if (f.exists()) f.delete()
        } catch (_: Throwable) {
        }
    }

    private fun readGamePrefFile(context: Context, key: String): String? {
        gamePrefCache[key]?.let { cached ->
            return if (cached == GAME_PREF_MISSING) null else cached
        }
        val resolved = try {
            val dir = File(context.applicationContext.filesDir, GAME_PREFS_DIR_NAME)
            val f = File(dir, safePrefFileName(key))
            if (f.isFile) f.readText(Charsets.UTF_8).trim() else null
        } catch (_: Throwable) {
            null
        }
        gamePrefCache[key] = resolved ?: GAME_PREF_MISSING
        return resolved
    }

    // --- Script Encoding ---

    fun getDefaultCodePage(context: Context): Int =
        if (isAutoDetectEncodingEnabled(context)) 0 else prefs(context).getInt(KEY_DEFAULT_CP, 932)

    fun getGameCodePage(context: Context, gameId: String): Int {
        val key = KEY_GAME_CP_PREFIX + gameId
        val fromFile = readGamePrefFile(context, key)?.toIntOrNull()
        if (fromFile != null) return fromFile
        return prefs(context).getInt(key, getDefaultCodePage(context))
    }

    fun setGameCodePage(context: Context, gameId: String, cp: Int) {
        val key = KEY_GAME_CP_PREFIX + gameId
        writeGamePrefFile(context, key, cp.toString())
        prefs(context).edit().putInt(key, cp).apply()
    }

    // --- In-Game Modifier / Speed / Overlay ---

    fun isFloatingModifierEnabled(context: Context): Boolean {
        val raw = readGamePrefFile(context, KEY_FLOATING_MODIFIER)
        if (raw == "true") return true
        if (raw == "false") return false
        return prefs(context).getBoolean(KEY_FLOATING_MODIFIER, true)
    }

    fun setFloatingModifierEnabled(context: Context, enabled: Boolean) {
        writeGamePrefFile(context, KEY_FLOATING_MODIFIER, enabled.toString())
        prefs(context).edit().putBoolean(KEY_FLOATING_MODIFIER, enabled).apply()
    }

    fun getFloatingMenuOrder(context: Context): List<String> {
        val raw = readGamePrefFile(context, KEY_FLOATING_MENU_ORDER)
            ?: prefs(context).getString(KEY_FLOATING_MENU_ORDER, null)
            ?: return emptyList()
        if (raw.isBlank()) return emptyList()
        val seen = LinkedHashSet<String>()
        for (part in raw.split(',')) {
            val id = part.trim()
            if (id.isNotEmpty() && seen.size < 64) {
                seen.add(id)
            }
        }
        return seen.toList()
    }

    fun setFloatingMenuOrder(context: Context, order: List<String>) {
        val clean = LinkedHashSet<String>()
        for (raw in order) {
            val id = raw.trim()
            if (id.isNotEmpty() && clean.size < 64) {
                clean.add(id)
            }
        }
        if (clean.isEmpty()) {
            clearFloatingMenuOrder(context)
        } else {
            val serialized = clean.joinToString(",")
            writeGamePrefFile(context, KEY_FLOATING_MENU_ORDER, serialized)
            prefs(context).edit().putString(KEY_FLOATING_MENU_ORDER, serialized).apply()
        }
    }

    fun clearFloatingMenuOrder(context: Context) {
        deleteGamePrefFile(context, KEY_FLOATING_MENU_ORDER)
        prefs(context).edit().remove(KEY_FLOATING_MENU_ORDER).apply()
    }

    fun <T> applyFloatingMenuOrder(
        entries: List<T>,
        savedOrder: List<String>,
        idOf: (T) -> String
    ): List<T> {
        if (savedOrder.isEmpty() || entries.size <= 1) return entries
        val byId = LinkedHashMap<String, T>(entries.size)
        for (entry in entries) {
            byId.putIfAbsent(idOf(entry), entry)
        }
        val out = ArrayList<T>(entries.size)
        val emitted = HashSet<String>(entries.size)
        for (id in savedOrder) {
            val entry = byId[id]
            if (entry != null && emitted.add(id)) {
                out.add(entry)
            }
        }
        for (entry in entries) {
            val id = idOf(entry)
            if (emitted.add(id)) {
                out.add(entry)
            }
        }
        return out
    }

    fun mergeFloatingMenuOrder(
        previousSaved: List<String>,
        visibleNewOrder: List<String>
    ): List<String> {
        val visibleSet = visibleNewOrder.toHashSet()
        val out = ArrayList<String>(maxOf(previousSaved.size, visibleNewOrder.size))
        val emitted = HashSet<String>()
        var cursor = 0
        for (id in previousSaved) {
            if (visibleSet.contains(id)) {
                while (cursor < visibleNewOrder.size && emitted.contains(visibleNewOrder[cursor])) {
                    cursor++
                }
                if (cursor < visibleNewOrder.size) {
                    val nextId = visibleNewOrder[cursor++]
                    out.add(nextId)
                    emitted.add(nextId)
                }
            } else if (id.isNotBlank() && emitted.add(id)) {
                out.add(id)
            }
        }
        while (cursor < visibleNewOrder.size) {
            val nextId = visibleNewOrder[cursor++]
            if (nextId.isNotBlank() && emitted.add(nextId)) {
                out.add(nextId)
            }
        }
        return out
    }

    fun isCtrlOverlayEnabled(context: Context): Boolean {
        val raw = readGamePrefFile(context, KEY_CTRL_OVERLAY)
        if (raw == "true") return true
        if (raw == "false") return false
        return prefs(context).getBoolean(KEY_CTRL_OVERLAY, true)
    }

    fun setCtrlOverlayEnabled(context: Context, enabled: Boolean) {
        writeGamePrefFile(context, KEY_CTRL_OVERLAY, enabled.toString())
        prefs(context).edit().putBoolean(KEY_CTRL_OVERLAY, enabled).apply()
    }

    fun isScreenshotOverlayEnabled(context: Context): Boolean {
        val raw = readGamePrefFile(context, KEY_SCREENSHOT_OVERLAY)
        if (raw == "true") return true
        if (raw == "false") return false
        return prefs(context).getBoolean(KEY_SCREENSHOT_OVERLAY, false)
    }

    fun setScreenshotOverlayEnabled(context: Context, enabled: Boolean) {
        writeGamePrefFile(context, KEY_SCREENSHOT_OVERLAY, enabled.toString())
        prefs(context).edit().putBoolean(KEY_SCREENSHOT_OVERLAY, enabled).apply()
    }

    fun clampGameSpeedPercent(pct: Int): Int =
        pct.coerceIn(MIN_GAME_SPEED_PCT, MAX_GAME_SPEED_PCT)

    fun getGameSpeedPercent(context: Context, gameId: String?): Int {
        val key = KEY_SPEED_PREFIX + (gameId?.ifBlank { "default" } ?: "default")
        val raw = readGamePrefFile(context, key)?.toIntOrNull()
            ?: prefs(context).getInt(key, DEFAULT_GAME_SPEED_PCT)
        return clampGameSpeedPercent(raw)
    }

    fun setGameSpeedPercent(context: Context, gameId: String?, pct: Int) {
        val key = KEY_SPEED_PREFIX + (gameId?.ifBlank { "default" } ?: "default")
        val clamped = clampGameSpeedPercent(pct)
        writeGamePrefFile(context, key, clamped.toString())
        prefs(context).edit().putInt(key, clamped).apply()
    }

    fun formatGameSpeed(pct: Int, compact: Boolean = false): String {
        val clamped = clampGameSpeedPercent(pct)
        return if (clamped % 100 == 0) {
            if (compact) "${clamped / 100}x" else "${clamped / 100}.0x"
        } else {
            val v = clamped / 100.0
            String.format(Locale.US, "%.1fx", v)
        }
    }

    fun setRunningGameId(context: Context, gameId: String?) {
        val clean = gameId?.trim().orEmpty()
        val ed = prefs(context).edit()
        if (clean.isEmpty()) ed.remove(KEY_RUNNING_GAME_ID) else ed.putString(KEY_RUNNING_GAME_ID, clean)
        ed.apply()
        writeRunningGameFile(context, clean)
    }

    fun setRunningGameIdSync(context: Context, gameId: String?) {
        val clean = gameId?.trim().orEmpty()
        // Write atomic cross-process marker file synchronously (fast, no full SharedPreferences XML fsync),
        // and persist SharedPreferences asynchronously so the UI thread never blocks on commit().
        writeRunningGameFile(context, clean)
        val ed = prefs(context).edit()
        if (clean.isEmpty()) ed.remove(KEY_RUNNING_GAME_ID) else ed.putString(KEY_RUNNING_GAME_ID, clean)
        ed.apply()
    }

    fun clearRunningGameIdSync(context: Context) {
        setRunningGameIdSync(context, null)
    }

    private fun writeRunningGameFile(context: Context, value: String) {
        try {
            val f = File(context.applicationContext.filesDir, RUNNING_GAME_FILE_NAME)
            writeFileAtomically(f, value)
        } catch (_: Throwable) {
        }
    }

    fun getRunningGameId(context: Context): String? {
        if (!GameCatalog.isGameProcessRunning(context)) return null
        try {
            val f = File(context.applicationContext.filesDir, RUNNING_GAME_FILE_NAME)
            if (f.isFile) {
                return f.readText(Charsets.UTF_8).trim().takeIf { it.isNotBlank() }
            }
        } catch (_: Throwable) {
        }
        return prefs(context).getString(KEY_RUNNING_GAME_ID, null)?.takeIf { it.isNotBlank() }
    }
}

open class ThemedActivity : Activity() {
    private val highRefreshRate by lazy { HighRefreshRate.WindowController(this) }
    private val hostedDialogs = mutableListOf<Dialog>()
    private var appliedThemeMode: Int = AppSettings.THEME_AUTO
    private var appliedNightBits: Int = Configuration.UI_MODE_NIGHT_UNDEFINED
    private var appliedColorPalette: String = AppSettings.PALETTE_INDIGO
    private var appliedCustomPaletteColor: Int = AppSettings.DEFAULT_CUSTOM_PALETTE_COLOR
    private var appliedLanguageMode: String = AppSettings.LANG_AUTO
    private var appliedEffectiveLang: String = ""

    override fun attachBaseContext(newBase: Context) {
        super.attachBaseContext(AppSettings.wrapThemeContext(newBase))
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        ErrorReportKit.installUncaughtExceptionHandler(this)
        appliedThemeMode = AppSettings.getThemeMode(this)
        appliedNightBits = resources.configuration.uiMode and Configuration.UI_MODE_NIGHT_MASK
        appliedColorPalette = AppSettings.getColorPalette(this)
        appliedCustomPaletteColor = AppSettings.getCustomPaletteColor(this)
        appliedLanguageMode = AppSettings.getLanguageMode(this)
        appliedEffectiveLang = AppSettings.resolveLocale(this).toLanguageTag()
        setTheme(AppSettings.resolveThemeRes(this, appliedColorPalette))
        super.onCreate(savedInstanceState)
        highRefreshRate.apply()
        try {
            val info = packageManager.getActivityInfo(componentName, 0)
            if (info.labelRes != 0) {
                title = getString(info.labelRes)
            }
        } catch (_: Throwable) {
        }
    }

    override fun onPostCreate(savedInstanceState: Bundle?) {
        super.onPostCreate(savedInstanceState)
        CustomPalette.applyToActivity(this)
        ThemeTransition.attachIfPending(this)
    }

    override fun onStart() {
        super.onStart()
        highRefreshRate.startListening()
    }

    override fun onAttachedToWindow() {
        super.onAttachedToWindow()
        highRefreshRate.apply()
    }

    override fun onWindowFocusChanged(hasFocus: Boolean) {
        super.onWindowFocusChanged(hasFocus)
        if (hasFocus) {
            highRefreshRate.apply()
        }
    }

    override fun onStop() {
        highRefreshRate.stopListening()
        super.onStop()
    }

    override fun onConfigurationChanged(newConfig: Configuration) {
        super.onConfigurationChanged(newConfig)
        highRefreshRate.apply()
        if (isFinishing || isDestroyed || ThemeTransition.hasPendingFor(this)) return
        val currentMode = AppSettings.getThemeMode(this)
        val expectedBits = AppSettings.effectiveNightBits(currentMode)
        val actualBits = resources.configuration.uiMode and Configuration.UI_MODE_NIGHT_MASK
        val newNightBits = newConfig.uiMode and Configuration.UI_MODE_NIGHT_MASK
        val needsRecreate = if (currentMode == AppSettings.THEME_AUTO) {
            newNightBits != Configuration.UI_MODE_NIGHT_UNDEFINED &&
                (newNightBits != appliedNightBits || actualBits != newNightBits)
        } else {
            expectedBits != Configuration.UI_MODE_NIGHT_UNDEFINED && actualBits != expectedBits
        }
        if (needsRecreate) {
            ThemeTransition.recreateAnimated(this, anchorView = null, circularReveal = false)
        }
    }

    protected fun syncAppliedThemeMode(mode: Int) {
        appliedThemeMode = mode
    }

    @Deprecated("Deprecated in Java")
    override fun onActivityResult(requestCode: Int, resultCode: Int, data: Intent?) {
        @Suppress("DEPRECATION")
        super.onActivityResult(requestCode, resultCode, data)
        ErrorReportKit.handleActivityResult(this, requestCode, resultCode, data)
    }

    override fun onResume() {
        super.onResume()
        highRefreshRate.apply()
        val currentMode = AppSettings.getThemeMode(this)
        val expectedBits = AppSettings.effectiveNightBits(currentMode)
        val actualBits = resources.configuration.uiMode and Configuration.UI_MODE_NIGHT_MASK
        val currentPalette = AppSettings.getColorPalette(this)
        val currentCustomColor = AppSettings.getCustomPaletteColor(this)
        val currentLangMode = AppSettings.getLanguageMode(this)
        val currentEffectiveLang = AppSettings.resolveLocale(this).toLanguageTag()

        if (currentMode != appliedThemeMode ||
            (expectedBits != Configuration.UI_MODE_NIGHT_UNDEFINED &&
                (expectedBits != appliedNightBits || actualBits != expectedBits)) ||
            currentPalette != appliedColorPalette ||
            (currentPalette == AppSettings.PALETTE_CUSTOM && currentCustomColor != appliedCustomPaletteColor) ||
            currentLangMode != appliedLanguageMode ||
            currentEffectiveLang != appliedEffectiveLang
        ) {
            ThemeTransition.recreateAnimated(this, anchorView = null, circularReveal = false)
        }
    }

    override fun onPause() {
        ErrorReportKit.cancelPendingCrashCheck()
        super.onPause()
    }

    internal fun trackHostedDialog(dialog: Dialog) {
        hostedDialogs.removeAll { !it.isShowing }
        hostedDialogs.add(dialog)
    }

    override fun onDestroy() {
        for (dlg in hostedDialogs.toList()) {
            if (dlg.isShowing) {
                try {
                    dlg.dismiss()
                } catch (_: Throwable) {
                }
            }
        }
        hostedDialogs.clear()
        ThemeTransition.cleanup(this)
        ErrorReportKit.cancelPendingCrashCheck()
        ErrorReportKit.dismissActiveDialogIfOwnedBy(this)
        super.onDestroy()
    }
}

object AppStorage {
    private const val GAMES = "games"
    private const val SAVES = "saves"
    private const val SAVE_BACKUPS = "save_backups"
    private const val FONTS = "fonts"
    private const val NOMEDIA = ".nomedia"
    private const val PATH_PREFS = "public_storage_paths"
    private const val MIGRATION_STAGING_PREFIX = ".eushullyhub-migration-"
    private val MIGRATE_SUBDIRS = listOf(GAMES, SAVES, SAVE_BACKUPS, FONTS)
    private const val MIGRATE_SPACE_MARGIN_BYTES = 32L * 1024L * 1024L
    private val migrationInProgress = AtomicBoolean(false)

    data class MigrationProgress(val itemName: String, val percent: Int)

    /** Explicit moves include installed games, saves, save backups and fonts in either direction. */
    data class ManualResult(val message: Int, val detail: String = "")

    private class Transfer(val from: File, val to: File, val game: Boolean) {
        var staging: File? = null
    }

    fun isMigrationInProgress(): Boolean = migrationInProgress.get()

    fun tryBeginMigration(): Boolean = migrationInProgress.compareAndSet(false, true)

    fun endMigration() {
        migrationInProgress.set(false)
    }

    fun hasPermission(context: Context): Boolean {
        return runCatching {
            if (Build.VERSION.SDK_INT >= 30) {
                Environment.isExternalStorageManager()
            } else {
                context.checkSelfPermission(Manifest.permission.WRITE_EXTERNAL_STORAGE) ==
                    PackageManager.PERMISSION_GRANTED
            }
        }.getOrDefault(false)
    }

    internal fun resolveCanonicalOrNormalizedPath(file: File): Path {
        val normalized = file.toPath().toAbsolutePath().normalize()
        val suffix = ArrayList<String>()
        var cursor: Path? = normalized
        while (cursor != null && !Files.exists(cursor)) {
            val name = cursor.fileName?.toString() ?: break
            suffix.add(name)
            cursor = cursor.parent
        }
        var base = if (cursor != null) {
            runCatching { cursor.toRealPath() }.getOrElse { cursor }
        } else {
            normalized
        }
        for (i in suffix.indices.reversed()) {
            base = base.resolve(suffix[i])
        }
        return base.normalize()
    }

    internal fun isSharedStorageMounted(root: File): Boolean {
        val state = runCatching { Environment.getExternalStorageState(root) }.getOrNull()
        if (state == Environment.MEDIA_MOUNTED) return true
        if (state != null && state != Environment.MEDIA_UNKNOWN) return false
        // Some providers/older test harnesses cannot resolve the state of a subdirectory under
        // primary storage. Only fall back to primary volume state when root is under primary
        // external storage, never for an ejected removable SD card / USB volume.
        val rootPath = resolveCanonicalOrNormalizedPath(root)
        val primaryPath = resolveCanonicalOrNormalizedPath(Environment.getExternalStorageDirectory())
        val underPrimary = rootPath == primaryPath || rootPath.startsWith(primaryPath)
        return underPrimary && Environment.getExternalStorageState() == Environment.MEDIA_MOUNTED
    }

    fun defaultSharedStorageDirectory(): File = File(Environment.getExternalStorageDirectory(), "EushullyHub")

    /** The configured public root, or the default EushullyHub directory when no override is set. */
    fun sharedStorageDirectory(context: Context): File =
        AppSettings.getPublicStorageDirectory(context)?.let(::File) ?: defaultSharedStorageDirectory()

    fun sharedStoragePath(context: Context): String = sharedStorageDirectory(context).absolutePath

    fun isUsingDefaultSharedStorageDirectory(context: Context): Boolean =
        sharedStorageDirectory(context).toPath().normalize() ==
            defaultSharedStorageDirectory().toPath().normalize()

    fun privateRootPath(context: Context): String =
        (context.getExternalFilesDir(null) ?: context.filesDir).absolutePath

    fun privateGamesPath(context: Context): String =
        File(context.getExternalFilesDir(null) ?: context.filesDir, "games").absolutePath

    fun privateSavesPath(context: Context): String =
        File(context.getExternalFilesDir(null) ?: context.filesDir, "saves").absolutePath

    fun activeDisplayPath(context: Context): String =
        publicRoot(context)?.absolutePath ?: privateRootPath(context)

    fun publicRoot(context: Context): File? {
        if (!AppSettings.prefersPublicStorage(context) || !hasPermission(context)) return null
        val dir = sharedStorageDirectory(context)
        if (!isSharedStorageMounted(dir)) return null
        return if ((dir.isDirectory || dir.mkdirs()) && dir.canWrite()) dir else null
    }

    fun ensurePublicDirectories(context: Context): File? {
        val root = publicRoot(context) ?: return null
        for (sub in MIGRATE_SUBDIRS) {
            File(root, sub).mkdirs()
        }
        return root
    }

    fun privateRoot(context: Context): File {
        val base = context.getExternalFilesDir(null) ?: context.filesDir
        base.mkdirs()
        return base
    }

    fun rootDir(context: Context): File = publicRoot(context) ?: privateRoot(context)

    fun gameRoots(context: Context): List<File> {
        val roots = LinkedHashSet<File>()
        publicRoot(context)?.let { roots.add(File(it, "games")) }
        roots.add(File(privateRoot(context), "games"))
        return roots.toList()
    }

    fun saveRoots(context: Context): List<File> {
        val roots = LinkedHashSet<File>()
        publicRoot(context)?.let { roots.add(File(it, "saves")) }
        roots.add(File(privateRoot(context), "saves"))
        return roots.toList()
    }

    fun gamesDir(context: Context): File = File(rootDir(context), "games").apply { mkdirs() }
    fun savesRootDir(context: Context): File = File(rootDir(context), "saves").apply { mkdirs() }
    fun gameSaveDir(context: Context, gameId: String): File = File(savesRootDir(context), gameId).apply { mkdirs() }
    fun backupDir(context: Context, gameId: String): File {
        val safeId = File(gameId).name.ifBlank { "default" }
        return File(rootDir(context), "save_backups/$safeId")
    }
    fun cacheDir(context: Context): File = File(context.cacheDir, "eushully_tmp").apply { mkdirs() }
    fun iconCacheDir(context: Context): File = File(context.cacheDir, "game_icons").apply { mkdirs() }
    fun fontsDir(context: Context): File = File(rootDir(context), "fonts").apply { mkdirs() }

    private fun isMigratableEntry(f: File): Boolean {
        val n = f.name
        if (n.startsWith(".staging_") || n.startsWith(".import_") || n.startsWith(".migrating_") ||
            n.startsWith(".migrated-") || n.startsWith(MIGRATION_STAGING_PREFIX) || n.endsWith(".tmp")
        ) {
            return false
        }
        return if (f.isDirectory) f.listFiles()?.isNotEmpty() == true else f.isFile
    }

    fun resolveGamePath(context: Context, path: String): String {
        if (File(path).exists()) return path
        val moved = context.getSharedPreferences(PATH_PREFS, Context.MODE_PRIVATE).getString(path, null)
        val target = moved?.let(::File) ?: return path
        val targetParent = target.parentFile?.let(::resolveCanonicalOrNormalizedPath) ?: return path
        val validParents = gameRoots(context).map(::resolveCanonicalOrNormalizedPath)
        if (targetParent !in validParents) return path
        return target.takeIf { it.isDirectory }?.absolutePath ?: path
    }

    fun migrateManually(context: Context, toPublic: Boolean, progress: (MigrationProgress) -> Unit): ManualResult =
        WebDavSaveSync.withCrossProcessSyncLock(context) {
            synchronized(this) { moveManagedData(context, toPublic, progress) }
        }

    private fun gameDirectoryKey(name: String): String = name.lowercase(Locale.ROOT)

    private fun existsNoFollow(file: File): Boolean =
        Files.exists(file.toPath(), LinkOption.NOFOLLOW_LINKS)

    private fun isRealDirectory(file: File): Boolean =
        Files.isDirectory(file.toPath(), LinkOption.NOFOLLOW_LINKS)

    private fun isNoMediaRegularFile(file: File): Boolean =
        file.name == NOMEDIA && Files.isRegularFile(file.toPath(), LinkOption.NOFOLLOW_LINKS)

    private fun isEmptyDirectory(file: File): Boolean =
        isRealDirectory(file) && file.list()?.isEmpty() == true

    private fun isNoMediaOnlyDirectory(file: File): Boolean {
        if (!isRealDirectory(file)) return false
        val children = file.listFiles() ?: return false
        return children.size == 1 && isNoMediaRegularFile(children[0])
    }

    private fun isEmptyOrNoMediaOnlyDirectory(file: File): Boolean =
        isEmptyDirectory(file) || isNoMediaOnlyDirectory(file)

    private fun ensureNoMediaFile(dir: File) {
        runCatching {
            val marker = File(dir, NOMEDIA)
            if (!existsNoFollow(marker)) {
                marker.createNewFile()
            }
        }
    }

    private fun isDetectedGameDirectory(entry: File): Boolean {
        if (!isRealDirectory(entry)) return false
        return GameList.findSys4GameRoot(entry, maxDepth = 3) != null
    }

    private fun moveManagedData(
        context: Context,
        toPublic: Boolean,
        progress: (MigrationProgress) -> Unit
    ): ManualResult {
        val shared = sharedStorageDirectory(context)
        val privRoot = privateRoot(context)
        val privateGames = File(privRoot, GAMES)
        val privateRoots = buildList {
            add(privateGames)
            val internalGames = File(context.filesDir, GAMES)
            if (resolveCanonicalOrNormalizedPath(internalGames) != resolveCanonicalOrNormalizedPath(privateGames)) {
                add(internalGames)
            }
        }
        val publicGames = File(shared, GAMES)
        val unavailable = ManualResult(R.string.manual_storage_unavailable)
        if (!hasPermission(context) || !isSharedStorageMounted(shared) ||
            Files.isSymbolicLink(shared.toPath()) || (!toPublic && !isRealDirectory(shared))
        ) return unavailable
        val sharedPath = resolveCanonicalOrNormalizedPath(shared)
        for (root in privateRoots + listOf(privRoot, context.filesDir)) {
            val privatePath = resolveCanonicalOrNormalizedPath(root)
            if (sharedPath.startsWith(privatePath) || privatePath.startsWith(sharedPath)) return unavailable
        }

        val transfers = mutableListOf<Transfer>()
        val names = mutableSetOf<Pair<File, String>>()
        fun conflict(file: File) = ManualResult(R.string.manual_storage_conflict, file.name)
        fun queue(from: File, to: File, game: Boolean): ManualResult? {
            if (!existsNoFollow(from)) return null
            if (!isRealDirectory(from) || (existsNoFollow(to) && !isRealDirectory(to))) return unavailable
            val entries = from.listFiles() ?: return unavailable
            val existing = if (existsNoFollow(to)) to.list()?.groupBy(::gameDirectoryKey) ?: return unavailable else emptyMap()
            for (entry in entries) {
                if (entry.name.startsWith(".")) continue
                if (Files.isSymbolicLink(entry.toPath())) return conflict(entry)
                if (game && !isDetectedGameDirectory(entry)) continue
                if (isEmptyOrNoMediaOnlyDirectory(entry)) continue
                val key = gameDirectoryKey(entry.name)
                if (!names.add(to to key) || existing[key].orEmpty().any { it != entry.name }) return conflict(entry)
                val target = File(to, entry.name)
                if (existsNoFollow(target) && !isEmptyOrNoMediaOnlyDirectory(target) &&
                    !sameContents(entry, target) {}
                ) return conflict(entry)
                transfers.add(Transfer(entry, target, game))
            }
            return null
        }

        if (toPublic) {
            for (root in privateRoots) queue(root, publicGames, true)?.let { return it }
        } else {
            queue(publicGames, privateGames, true)?.let { return it }
            for (root in privateRoots) {
                if (resolveCanonicalOrNormalizedPath(root) == resolveCanonicalOrNormalizedPath(privateGames)) continue
                if (!existsNoFollow(root)) continue
                if (!isRealDirectory(root)) return unavailable
                for (name in root.list() ?: return unavailable) {
                    if ((privateGames to gameDirectoryKey(name)) in names) return conflict(File(root, name))
                }
            }
        }
        for (group in listOf(SAVES, SAVE_BACKUPS, FONTS)) {
            val privateDir = File(privRoot, group)
            val publicDir = File(shared, group)
            val issue = if (toPublic) queue(privateDir, publicDir, false) else queue(publicDir, privateDir, false)
            if (issue != null) return issue
        }
        if (transfers.isEmpty()) return ManualResult(R.string.manual_storage_empty)
        if (toPublic) {
            for (dir in listOf(publicGames, File(shared, SAVES), File(shared, SAVE_BACKUPS), File(shared, FONTS))) {
                if (!existsNoFollow(dir)) dir.mkdirs()
                if (!isRealDirectory(dir) || !dir.canWrite()) return unavailable
                ensureNoMediaFile(dir)
            }
        }

        // Stage on the destination volume. Nothing is removed until the entire batch has
        // been verified, published and the new storage preference has been persisted.
        try {
            for ((index, move) in transfers.withIndex()) {
                val (source, target) = move.from to move.to
                progress(MigrationProgress(source.name, index * 90 / transfers.size))
                if (existsNoFollow(target) && !isEmptyOrNoMediaOnlyDirectory(target)) continue
                val parent = target.parentFile!!
                if (!existsNoFollow(parent)) parent.mkdirs()
                if (!isRealDirectory(parent)) return unavailable
                val staging = Files.createTempDirectory(parent.toPath(), MIGRATION_STAGING_PREFIX).toFile()
                move.staging = staging
                val copy = File(staging, "data")
                val bytes = entrySize(source).coerceAtLeast(1L).toDouble() * 2
                var done = 0L
                var last = -1
                val update: (Int) -> Unit = { n ->
                    done += n
                    val percent = ((index + (done / bytes).coerceAtMost(1.0)) * 90 / transfers.size).toInt()
                    if (percent != last) {
                        progress(MigrationProgress(source.name, percent))
                        last = percent
                    }
                }
                copyEntry(source, copy, update)
                if (!sameContents(source, copy, update)) throw IOException("Verification failed for $source")
            }
            if (!hasPermission(context) || sharedStorageDirectory(context) != shared ||
                !isSharedStorageMounted(shared)
            ) return unavailable
            for (move in transfers) {
                val staging = move.staging ?: continue
                val target = move.to
                if (existsNoFollow(target)) {
                    if (!isEmptyOrNoMediaOnlyDirectory(target)) return conflict(target)
                    if (isNoMediaOnlyDirectory(target)) Files.delete(File(target, NOMEDIA).toPath())
                    Files.delete(target.toPath())
                }
                Files.move(File(staging, "data").toPath(), target.toPath())
            }
            val paths = context.getSharedPreferences(PATH_PREFS, Context.MODE_PRIVATE).edit()
            for (move in transfers) {
                if (move.game) paths.putString(move.from.absolutePath, move.to.absolutePath)
            }
            if (!paths.commit()) throw IOException("Cannot record moved paths")
            AppSettings.commitMigratedStorage(context, toPublic)
            var retained = 0
            for ((index, move) in transfers.withIndex()) {
                progress(MigrationProgress(move.from.name, 90 + index * 10 / transfers.size))
                try {
                    // A public directory may have been edited externally during another copy.
                    if (sameContents(move.from, move.to) {}) retireEntry(move.from) else retained++
                } catch (e: IOException) {
                    Log.w("AppStorage", "Keeping source after migration", e)
                    retained++
                }
            }
            progress(MigrationProgress(transfers.last().from.name, 100))
            return if (retained == 0) ManualResult(R.string.manual_storage_done, transfers.size.toString())
            else ManualResult(R.string.manual_storage_retained, retained.toString())
        } finally {
            for (move in transfers) move.staging?.let { runCatching { deleteStaging(it) } }
        }
    }

    private fun retireEntry(source: File) {
        val retired = Files.createTempDirectory(source.parentFile!!.toPath(), ".migrated-").toFile()
        try {
            Files.move(source.toPath(), File(retired, "data").toPath())
        } finally {
            deleteStaging(retired)
        }
    }

    private fun deleteStaging(file: File) {
        if (Files.isDirectory(file.toPath(), LinkOption.NOFOLLOW_LINKS)) {
            for (child in file.listFiles() ?: throw IOException("Cannot list $file")) deleteStaging(child)
        }
        Files.deleteIfExists(file.toPath())
    }

    private fun entrySize(file: File): Long = when {
        Files.isSymbolicLink(file.toPath()) -> 0L
        file.isDirectory -> file.listFiles()?.sumOf(::entrySize) ?: 0L
        else -> file.length()
    }

    private fun copyEntry(source: File, destination: File, onBytes: (Int) -> Unit) {
        when {
            Files.isSymbolicLink(source.toPath()) -> throw IOException("Unexpected symbolic link: $source")
            source.isDirectory -> {
                Files.createDirectory(destination.toPath())
                for (child in source.listFiles() ?: throw IOException("Cannot list $source")) {
                    copyEntry(child, File(destination, child.name), onBytes)
                }
                destination.setLastModified(source.lastModified())
            }
            source.isFile -> {
                source.inputStream().use { input ->
                    Files.newOutputStream(destination.toPath(), StandardOpenOption.CREATE_NEW, StandardOpenOption.WRITE).use { output ->
                        val buffer = ByteArray(65536)
                        while (true) {
                            val count = input.read(buffer)
                            if (count == -1) break
                            output.write(buffer, 0, count)
                            onBytes(count)
                        }
                    }
                }
                destination.setLastModified(source.lastModified())
            }
            else -> throw IOException("Cannot copy $source")
        }
    }

    private fun sameContents(first: File, second: File, onBytes: (Int) -> Unit): Boolean {
        if (Files.isSymbolicLink(first.toPath()) || Files.isSymbolicLink(second.toPath())) return false
        if (first.isDirectory && second.isDirectory) {
            val children = first.listFiles()?.filterNot { isNoMediaRegularFile(it) } ?: return false
            val others = second.listFiles()?.filterNot { isNoMediaRegularFile(it) }?.mapTo(HashSet()) { it.name } ?: return false
            return children.size == others.size && children.all {
                it.name in others && sameContents(it, File(second, it.name), onBytes)
            }
        }
        if (!first.isFile || !second.isFile || first.length() != second.length()) return false
        return DataInputStream(first.inputStream().buffered()).use { a ->
            DataInputStream(second.inputStream().buffered()).use { b ->
                val expected = ByteArray(65536)
                val actual = ByteArray(expected.size)
                var left = first.length()
                while (left > 0) {
                    val count = minOf(left, expected.size.toLong()).toInt()
                    a.readFully(expected, 0, count)
                    b.readFully(actual, 0, count)
                    if (!expected.contentEquals(actual)) return false
                    left -= count
                    onBytes(count)
                }
                a.read() == -1 && b.read() == -1
            }
        }
    }

    fun hasPrivateDataToMigrate(context: Context): Boolean {
        val pub = publicRoot(context) ?: return false
        val priv = privateRoot(context)
        if (pub.canonicalFile == priv.canonicalFile) return false
        for (sub in MIGRATE_SUBDIRS) {
            val srcRoot = File(priv, sub)
            if (!srcRoot.isDirectory) continue
            val entries = srcRoot.listFiles()?.filter { isMigratableEntry(it) }.orEmpty()
            if (entries.isEmpty()) continue
            val dstRoot = File(pub, sub)
            for (entry in entries) {
                val dst = File(dstRoot, entry.name)
                if (!dst.exists() || (dst.isDirectory && dst.list().isNullOrEmpty())) return true
                if (sub != "games" && entry.isDirectory && dst.isDirectory) {
                    val hasMissing = entry.walkTopDown().any { f ->
                        f.isFile && !File(dst, f.relativeTo(entry).path).exists()
                    }
                    if (hasMissing) return true
                }
            }
        }
        return false
    }

    @Synchronized
    fun migratePrivateToPublic(context: Context, onProgress: (String) -> Unit = {}): Int {
        val pub = ensurePublicDirectories(context) ?: return 0
        val priv = privateRoot(context)
        if (pub.canonicalFile == priv.canonicalFile) return 0
        var movedCount = 0
        for (sub in MIGRATE_SUBDIRS) {
            val srcRoot = File(priv, sub)
            if (!srcRoot.isDirectory) continue
            val dstRoot = File(pub, sub).apply { mkdirs() }
            val entries = srcRoot.listFiles()?.filter { isMigratableEntry(it) }?.sortedBy { it.name }.orEmpty()
            for (entry in entries) {
                val dst = File(dstRoot, entry.name)
                if (dst.exists() && dst.isDirectory && dst.list().isNullOrEmpty()) {
                    dst.delete()
                }
                if (!dst.exists()) {
                    onProgress("$sub/${entry.name}")
                    if (movePathSafe(entry, dst)) {
                        movedCount++
                    }
                } else if (sub != "games" && entry.isDirectory && dst.isDirectory) {
                    onProgress("$sub/${entry.name}")
                    var mergedAny = false
                    entry.walkTopDown().filter { it.isFile }.forEach { srcFile ->
                        val rel = srcFile.relativeTo(entry).path
                        val dstFile = File(dst, rel)
                        if (!dstFile.exists()) {
                            dstFile.parentFile?.mkdirs()
                            if (movePathSafe(srcFile, dstFile)) {
                                mergedAny = true
                            }
                        }
                    }
                    if (mergedAny) movedCount++
                    cleanupEmptyDirs(entry)
                }
            }
        }
        return movedCount
    }

    private fun movePathSafe(src: File, dst: File): Boolean {
        val dstParent = dst.parentFile ?: return false
        dstParent.mkdirs()
        if (src.renameTo(dst)) return true
        val neededBytes = if (src.isDirectory) {
            src.walkTopDown().filter { it.isFile }.sumOf { it.length() }
        } else {
            src.length()
        }
        val availBytes = runCatching { StatFs(dstParent.absolutePath).availableBytes }.getOrDefault(Long.MAX_VALUE)
        if (availBytes < neededBytes + MIGRATE_SPACE_MARGIN_BYTES) {
            return false
        }
        val tmp = File(dstParent, ".migrating_${System.currentTimeMillis()}_${dst.name}")
        return try {
            if (src.isDirectory) {
                copyDirRecursive(src, tmp)
                if (!verifyDirSizes(src, tmp)) {
                    tmp.deleteRecursively()
                    return false
                }
            } else {
                src.copyTo(tmp, overwrite = true, bufferSize = 256 * 1024)
                if (tmp.length() != src.length()) {
                    tmp.delete()
                    return false
                }
            }
            if (!tmp.renameTo(dst)) {
                tmp.deleteRecursively()
                return false
            }
            src.deleteRecursively()
            true
        } catch (_: Throwable) {
            tmp.deleteRecursively()
            false
        }
    }

    private fun copyDirRecursive(src: File, dst: File) {
        dst.mkdirs()
        src.listFiles()?.forEach { child ->
            val target = File(dst, child.name)
            if (child.isDirectory) copyDirRecursive(child, target)
            else child.copyTo(target, overwrite = true, bufferSize = 256 * 1024)
        }
    }

    private fun verifyDirSizes(src: File, dst: File): Boolean {
        val srcFiles = src.walkTopDown().filter { it.isFile }.toList()
        for (f in srcFiles) {
            val rel = f.relativeTo(src).path
            val df = File(dst, rel)
            if (!df.isFile || df.length() != f.length()) return false
        }
        return true
    }

    private fun cleanupEmptyDirs(dir: File) {
        dir.walkBottomUp().forEach { f ->
            if (f.isDirectory && f.list().isNullOrEmpty()) f.delete()
        }
    }
}
