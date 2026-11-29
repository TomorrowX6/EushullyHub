package io.github.eushullyhub

import android.app.Activity
import android.app.AlertDialog
import android.content.Context
import android.content.Intent
import android.os.Bundle
import android.view.MenuItem
import android.widget.Button
import android.widget.Toast

class SettingsActivity : Activity() {
    private lateinit var btnLang: Button
    private lateinit var btnPalette: Button
    private lateinit var btnEncoding: Button
    private lateinit var btnStorage: Button
    private lateinit var btnGamepad: Button
    private lateinit var btnClearCache: Button
    private lateinit var btnEngineCheck: Button
    private lateinit var btnLicenses: Button

    override fun attachBaseContext(newBase: Context) {
        super.attachBaseContext(AppSettings.wrapContext(newBase))
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        AppSettings.applyTheme(this)
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_settings)
        actionBar?.setDisplayHomeAsUpEnabled(true)

        btnLang = findViewById(R.id.btn_setting_language)
        btnPalette = findViewById(R.id.btn_setting_palette)
        btnEncoding = findViewById(R.id.btn_setting_encoding)
        btnStorage = findViewById(R.id.btn_setting_storage)
        btnGamepad = findViewById(R.id.btn_setting_gamepad)
        btnClearCache = findViewById(R.id.btn_setting_clear_cache)
        btnEngineCheck = findViewById(R.id.btn_setting_engine_check)
        btnLicenses = findViewById(R.id.btn_setting_licenses)

        btnLang.setOnClickListener { pickLanguage() }
        btnPalette.setOnClickListener { pickPalette() }
        btnEncoding.setOnClickListener { pickDefaultEncoding() }
        btnStorage.setOnClickListener {
            val next = !AppSettings.useSharedStorage(this)
            AppSettings.setUseSharedStorage(this, next)
            refreshLabels()
            Toast.makeText(this, AppStorage.rootDir(this).absolutePath, Toast.LENGTH_LONG).show()
        }
        btnGamepad.setOnClickListener {
            AppSettings.setVirtualGamepadDefault(this, !AppSettings.virtualGamepadDefault(this))
            refreshLabels()
        }
        btnClearCache.setOnClickListener {
            AppStorage.cacheDir(this).deleteRecursively()
            Toast.makeText(this, "Cache cleared", Toast.LENGTH_SHORT).show()
        }
        btnEngineCheck.setOnClickListener {
            val ok = EushullyBridge.ensureLoaded()
            val ver = if (ok) runCatching { EushullyBridge.nativeEngineVersion() }.getOrDefault(-1) else -1
            val msg = if (ver > 0) {
                "OpenMaid NativeAOT ABI v$ver · Ready\nApp ${BuildConfig.VERSION_NAME} (${BuildConfig.GIT_COMMIT.take(7)})"
            } else {
                "Native library check failed (arm64-v8a required)"
            }
            Toast.makeText(this, msg, Toast.LENGTH_LONG).show()
        }
        btnLicenses.setOnClickListener {
            startActivity(Intent(this, LicensesActivity::class.java))
        }

        refreshLabels()
    }

    override fun onOptionsItemSelected(item: MenuItem): Boolean {
        if (item.itemId == android.R.id.home) {
            finish()
            return true
        }
        return super.onOptionsItemSelected(item)
    }

    private fun refreshLabels() {
        val langLabel = when (AppSettings.getLanguage(this)) {
            "zh" -> "简体中文"
            "ja" -> "日本語"
            "en" -> "English"
            else -> "System"
        }
        btnLang.text = "${getString(R.string.settings_language)}: $langLabel"
        btnPalette.text = "${getString(R.string.settings_color_palette)}: ${AppSettings.getPalette(this)}"
        val cpLabel = when (AppSettings.getDefaultCodePage(this)) {
            932 -> "CP932 (Shift-JIS)"
            936 -> "CP936 (GBK)"
            else -> "Auto"
        }
        btnEncoding.text = "${getString(R.string.settings_game_sort)}: $cpLabel"
        btnStorage.text = "${getString(R.string.storage_location)}: ${AppStorage.rootDir(this).absolutePath}"
        btnGamepad.text = "${getString(R.string.settings_gamepad)}: ${if (AppSettings.virtualGamepadDefault(this)) "ON" else "OFF"}"
    }

    private fun pickLanguage() {
        val labels = arrayOf("System Default", "简体中文", "English", "日本語")
        val codes = arrayOf("", "zh", "en", "ja")
        val cur = codes.indexOf(AppSettings.getLanguage(this)).coerceAtLeast(0)
        AlertDialog.Builder(this)
            .setTitle(R.string.settings_language)
            .setSingleChoiceItems(labels, cur) { d, which ->
                AppSettings.setLanguage(this, codes[which])
                d.dismiss()
                recreate()
            }
            .show()
    }

    private fun pickPalette() {
        val labels = arrayOf("Indigo (Default)", "Monet (Dynamic)", "Sakura", "Ocean", "Forest", "Amber", "Violet")
        val keys = arrayOf("indigo", "monet", "sakura", "ocean", "forest", "amber", "violet")
        val cur = keys.indexOf(AppSettings.getPalette(this)).coerceAtLeast(0)
        AlertDialog.Builder(this)
            .setTitle(R.string.settings_color_palette)
            .setSingleChoiceItems(labels, cur) { d, which ->
                AppSettings.setPalette(this, keys[which])
                d.dismiss()
                recreate()
            }
            .show()
    }

    private fun pickDefaultEncoding() {
        val labels = arrayOf(
            getString(R.string.encoding_auto),
            getString(R.string.encoding_sjis),
            getString(R.string.encoding_gbk)
        )
        val cps = intArrayOf(0, 932, 936)
        val cur = cps.indexOf(AppSettings.getDefaultCodePage(this)).coerceAtLeast(0)
        AlertDialog.Builder(this)
            .setTitle(R.string.encoding_dialog_title)
            .setSingleChoiceItems(labels, cur) { d, which ->
                AppSettings.setDefaultCodePage(this, cps[which])
                d.dismiss()
                refreshLabels()
            }
            .show()
    }
}
