package io.github.eushullyhub

import android.app.Activity
import android.app.AlertDialog
import android.content.Context
import android.graphics.Color
import android.view.Gravity
import android.view.ViewGroup
import android.widget.Button
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.SeekBar
import android.widget.TextView
import org.json.JSONObject
import java.io.File

data class AudioMixerConfig(
    val masterPct: Int = AudioMixerDialog.DEFAULT_PCT,
    val bgmPct: Int = AudioMixerDialog.DEFAULT_PCT,
    val sePct: Int = AudioMixerDialog.DEFAULT_PCT,
    val voicePct: Int = AudioMixerDialog.DEFAULT_PCT,
    val muteMask: Int = 0
) {
    fun clamped(): AudioMixerConfig = copy(
        masterPct = masterPct.coerceIn(AudioMixerDialog.MIN_PCT, AudioMixerDialog.MAX_PCT),
        bgmPct = bgmPct.coerceIn(AudioMixerDialog.MIN_PCT, AudioMixerDialog.MAX_PCT),
        sePct = sePct.coerceIn(AudioMixerDialog.MIN_PCT, AudioMixerDialog.MAX_PCT),
        voicePct = voicePct.coerceIn(AudioMixerDialog.MIN_PCT, AudioMixerDialog.MAX_PCT),
        muteMask = muteMask and AudioMixerDialog.ALL_MUTE_MASK
    )

    fun isMuted(flag: Int): Boolean = (muteMask and flag) != 0

    fun toJson(): JSONObject = JSONObject().apply {
        val c = clamped()
        put("master_pct", c.masterPct)
        put("bgm_pct", c.bgmPct)
        put("se_pct", c.sePct)
        put("voice_pct", c.voicePct)
        put("mute_mask", c.muteMask)
    }

    companion object {
        fun fromJson(obj: JSONObject?): AudioMixerConfig {
            if (obj == null) return AudioMixerConfig()
            return AudioMixerConfig(
                masterPct = obj.optInt("master_pct", AudioMixerDialog.DEFAULT_PCT),
                bgmPct = obj.optInt("bgm_pct", AudioMixerDialog.DEFAULT_PCT),
                sePct = obj.optInt("se_pct", AudioMixerDialog.DEFAULT_PCT),
                voicePct = obj.optInt("voice_pct", AudioMixerDialog.DEFAULT_PCT),
                muteMask = obj.optInt("mute_mask", 0)
            ).clamped()
        }
    }
}

object AudioMixerDialog {
    const val MIN_PCT = 0
    const val MAX_PCT = 100
    const val DEFAULT_PCT = 100

    const val MUTE_MASTER = 1 shl 0
    const val MUTE_BGM = 1 shl 1
    const val MUTE_SE = 1 shl 2
    const val MUTE_VOICE = 1 shl 3
    const val ALL_MUTE_MASK = MUTE_MASTER or MUTE_BGM or MUTE_SE or MUTE_VOICE

    private const val PREFS_NAME = "eushullyhub_audio_mixer"
    private const val DIR_NAME = ".audio_mixer"
    private val ioLock = Any()

    private fun safeKey(gameId: String?): String =
        (gameId?.trim()?.ifBlank { "default" } ?: "default")
            .replace(Regex("[^a-zA-Z0-9._-]"), "_")

    private fun configFile(context: Context, gameId: String?): File =
        File(File((context.applicationContext ?: context).filesDir, DIR_NAME), "mixer_${safeKey(gameId)}.json")

    private fun prefs(context: Context) =
        (context.applicationContext ?: context).getSharedPreferences(PREFS_NAME, Context.MODE_PRIVATE)

    @JvmStatic
    fun load(context: Context, gameId: String?): AudioMixerConfig = synchronized(ioLock) {
        val key = "mixer_${safeKey(gameId)}"
        val file = configFile(context, gameId)
        if (file.isFile) {
            try {
                val raw = file.readText(Charsets.UTF_8).trim()
                if (raw.isNotEmpty()) {
                    return AudioMixerConfig.fromJson(JSONObject(raw))
                }
            } catch (_: Throwable) {
            }
        }
        val rawPref = prefs(context).getString(key, null)
        if (!rawPref.isNullOrBlank()) {
            try {
                return AudioMixerConfig.fromJson(JSONObject(rawPref))
            } catch (_: Throwable) {
            }
        }
        return AudioMixerConfig()
    }

    @JvmStatic
    fun save(context: Context, gameId: String?, config: AudioMixerConfig): AudioMixerConfig = synchronized(ioLock) {
        val clamped = config.clamped()
        val payload = clamped.toJson().toString()
        val key = "mixer_${safeKey(gameId)}"
        prefs(context).edit().putString(key, payload).apply()
        val file = configFile(context, gameId)
        val tmp = File(file.parentFile, "${file.name}.${android.os.Process.myPid()}.${System.nanoTime()}.tmp")
        try {
            file.parentFile?.mkdirs()
            tmp.writeText(payload, Charsets.UTF_8)
            if (!tmp.renameTo(file)) {
                file.writeText(payload, Charsets.UTF_8)
            }
        } catch (_: Throwable) {
        } finally {
            if (tmp.exists()) tmp.delete()
        }
        clamped
    }

    @JvmStatic
    fun reset(context: Context, gameId: String?): AudioMixerConfig =
        save(context, gameId, AudioMixerConfig())

    @JvmStatic
    fun applyToNative(config: AudioMixerConfig) {
        val c = config.clamped()
        EushullyBridge.applyAudioMixerSafe(c)
    }

    @JvmStatic
    fun applySavedToNative(context: Context, gameId: String?): AudioMixerConfig {
        val cfg = load(context, gameId)
        applyToNative(cfg)
        return cfg
    }

    private data class ChannelSpec(
        val label: String,
        val muteFlag: Int,
        val maxPct: Int,
        val getPct: () -> Int,
        val setPct: (Int) -> Unit
    )

    fun show(
        activity: Activity,
        accentColor: Int,
        initialConfig: AudioMixerConfig,
        isLiveSession: Boolean,
        dialogBuilder: () -> AlertDialog.Builder,
        onLivePreview: ((AudioMixerConfig) -> Unit)? = null,
        onSave: (AudioMixerConfig, Boolean) -> Unit
    ) {
        val lang = AppSettings.resolveLocale(activity).language
        val isZh = lang.startsWith("zh")
        val isJa = lang.startsWith("ja")
        fun tr(zh: String, ja: String, en: String): String = when {
            isZh -> zh
            isJa -> ja
            else -> en
        }

        val uiCtx = AppSettings.wrapDialogContext(activity)
        val density = uiCtx.resources.displayMetrics.density
        fun dp(v: Int): Int = (v * density).toInt()

        val initial = initialConfig.clamped()
        var current = initial
        var lastPreviewed = initial
        var confirmed = false
        var syncingViews = false

        fun previewIfLive(cfg: AudioMixerConfig) {
            if (onLivePreview != null && cfg != lastPreviewed) {
                lastPreviewed = cfg
                onLivePreview(cfg)
            }
        }

        val channels = listOf(
            ChannelSpec(
                label = tr("主音量", "マスター音量", "Master"),
                muteFlag = MUTE_MASTER,
                maxPct = MAX_PCT,
                getPct = { current.masterPct },
                setPct = { v -> current = current.copy(masterPct = v).clamped() }
            ),
            ChannelSpec(
                label = tr("背景音乐 (BGM)", "BGM", "BGM"),
                muteFlag = MUTE_BGM,
                maxPct = MAX_PCT,
                getPct = { current.bgmPct },
                setPct = { v -> current = current.copy(bgmPct = v).clamped() }
            ),
            ChannelSpec(
                label = tr("音效 (SE)", "効果音 (SE)", "SE"),
                muteFlag = MUTE_SE,
                maxPct = MAX_PCT,
                getPct = { current.sePct },
                setPct = { v -> current = current.copy(sePct = v).clamped() }
            ),
            ChannelSpec(
                label = tr("角色语音", "キャラクター音声", "Voice"),
                muteFlag = MUTE_VOICE,
                maxPct = MAX_PCT,
                getPct = { current.voicePct },
                setPct = { v -> current = current.copy(voicePct = v).clamped() }
            )
        )

        val scroll = ScrollView(uiCtx)
        val container = LinearLayout(uiCtx).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(22), dp(6), dp(22), dp(8))
            clipToPadding = false
        }

        val descTv = TextView(uiCtx).apply {
            text = if (isLiveSession) {
                tr(
                    "仅对当前游戏生效 · 拖动滑块或切换静音实时生效，不修改游戏自带音量设置",
                    "このゲームのみ適用 · スライダーや消音はリアルタイム反映（ゲーム設定は変更しません）",
                    "Per-game live mixer · Changes apply immediately without altering in-game settings"
                )
            } else {
                tr(
                    "仅对当前游戏生效 · 下次启动或回到游戏时自动应用，不修改游戏自带音量设置",
                    "このゲームのみ適用 · 次回起動・復帰時に自動反映（ゲーム設定は変更しません）",
                    "Per-game audio mixer · Applied automatically on game launch without altering in-game settings"
                )
            }
            setTextAppearance(R.style.TextAppearance_Launcher_Caption)
            textSize = 13f
            setLineSpacing(dp(2).toFloat(), 1f)
            setPadding(0, 0, 0, dp(12))
        }
        container.addView(descTv)

        val mutedColor = Color.parseColor("#C62828")
        val quantum = 5
        val rowRefreshers = mutableListOf<() -> Unit>()

        for ((idx, ch) in channels.withIndex()) {
            val rowWrap = LinearLayout(uiCtx).apply {
                orientation = LinearLayout.VERTICAL
                background = UiKit.accentCard(uiCtx, accentColor, R.dimen.ui_radius_card, clickable = false)
                setPadding(dp(14), dp(10), dp(14), dp(8))
                layoutParams = LinearLayout.LayoutParams(
                    ViewGroup.LayoutParams.MATCH_PARENT,
                    ViewGroup.LayoutParams.WRAP_CONTENT
                ).apply {
                    if (idx > 0) topMargin = dp(10)
                }
            }

            val topRow = LinearLayout(uiCtx).apply {
                orientation = LinearLayout.HORIZONTAL
                gravity = Gravity.CENTER_VERTICAL
                layoutParams = LinearLayout.LayoutParams(
                    ViewGroup.LayoutParams.MATCH_PARENT,
                    ViewGroup.LayoutParams.WRAP_CONTENT
                )
            }

            val nameTv = TextView(uiCtx).apply {
                text = ch.label
                setTextAppearance(R.style.TextAppearance_Launcher_CardTitle)
                textSize = 14f
                layoutParams = LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f)
            }

            val pctTv = TextView(uiCtx).apply {
                setTextAppearance(R.style.TextAppearance_Launcher_Caption)
                textSize = 13f
                setPadding(dp(8), 0, dp(10), 0)
            }

            val muteBtn = Button(uiCtx, null, 0, R.style.Widget_Launcher_Button_Small).apply {
                minWidth = dp(64)
                minimumWidth = dp(64)
                layoutParams = LinearLayout.LayoutParams(
                    ViewGroup.LayoutParams.WRAP_CONTENT,
                    ViewGroup.LayoutParams.WRAP_CONTENT
                )
            }

            val seekBar = SeekBar(uiCtx).apply {
                max = ch.maxPct / quantum
                UiKit.tintSeekBar(this, accentColor)
                setPadding(dp(6), dp(10), dp(6), dp(6))
                layoutParams = LinearLayout.LayoutParams(
                    ViewGroup.LayoutParams.MATCH_PARENT,
                    ViewGroup.LayoutParams.WRAP_CONTENT
                ).apply {
                    marginStart = -dp(6)
                    marginEnd = -dp(6)
                }
            }

            fun refreshRow(syncBar: Boolean) {
                val pct = ch.getPct()
                val muted = current.isMuted(ch.muteFlag)
                pctTv.text = if (muted) {
                    tr("已静音", "消音", "Muted")
                } else {
                    "$pct%"
                }
                muteBtn.text = if (muted) {
                    tr("已静音", "消音中", "Muted")
                } else {
                    tr("静音", "消音", "Mute")
                }
                if (muted) {
                    muteBtn.background = UiKit.accentButtonBackground(uiCtx, mutedColor, 12f)
                    muteBtn.setTextColor(UiKit.contrastOn(mutedColor))
                } else {
                    UiKit.styleTonalAccentButton(muteBtn, accentColor)
                }
                seekBar.alpha = if (muted) 0.45f else 1.0f
                if (syncBar) {
                    syncingViews = true
                    seekBar.progress = (pct / quantum).coerceIn(0, seekBar.max)
                    syncingViews = false
                }
            }

            muteBtn.setOnClickListener {
                val nextMask = current.muteMask xor ch.muteFlag
                current = current.copy(muteMask = nextMask).clamped()
                refreshRow(syncBar = false)
                previewIfLive(current)
            }

            seekBar.setOnSeekBarChangeListener(object : SeekBar.OnSeekBarChangeListener {
                override fun onProgressChanged(bar: SeekBar?, progress: Int, fromUser: Boolean) {
                    if (syncingViews || !fromUser) return
                    val pct = (progress * quantum).coerceIn(MIN_PCT, ch.maxPct)
                    ch.setPct(pct)
                    if (pct > 0 && current.isMuted(ch.muteFlag)) {
                        current = current.copy(muteMask = current.muteMask and ch.muteFlag.inv()).clamped()
                    }
                    refreshRow(syncBar = false)
                    previewIfLive(current)
                }

                override fun onStartTrackingTouch(bar: SeekBar?) {}
                override fun onStopTrackingTouch(bar: SeekBar?) {
                    previewIfLive(current)
                }
            })

            rowRefreshers.add { refreshRow(syncBar = true) }

            topRow.addView(nameTv)
            topRow.addView(pctTv)
            topRow.addView(muteBtn)
            rowWrap.addView(topRow)
            rowWrap.addView(seekBar)
            container.addView(rowWrap)
        }

        rowRefreshers.forEach { it() }
        scroll.addView(container)

        val dlg = dialogBuilder()
            .setTitle(tr("独立混音器", "オーディオミキサー", "Audio Mixer"))
            .setView(scroll)
            .setPositiveButton(R.string.ok) { _, _ ->
                confirmed = true
                lastPreviewed = current
                onSave(current, false)
            }
            .setNeutralButton(tr("恢复默认", "標準に戻す", "Reset")) { _, _ ->
                confirmed = true
                val resetCfg = AudioMixerConfig()
                current = resetCfg
                lastPreviewed = resetCfg
                onSave(resetCfg, true)
            }
            .setNegativeButton(R.string.cancel, null)
            .show()
        HighRefreshRate.apply(dlg)
        dlg.setOnDismissListener {
            if (!confirmed && lastPreviewed != initial) {
                lastPreviewed = initial
                onLivePreview?.invoke(initial)
            }
        }
    }
}
