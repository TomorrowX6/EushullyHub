package io.github.eushullyhub

import android.annotation.SuppressLint
import android.app.AlertDialog
import android.content.Intent
import android.graphics.Typeface
import android.os.Bundle
import android.view.Gravity
import android.view.LayoutInflater
import android.view.MenuItem
import android.view.View
import android.view.ViewGroup
import android.widget.BaseAdapter
import android.widget.Button
import android.widget.LinearLayout
import android.widget.ListView
import android.widget.SeekBar
import android.widget.Switch
import android.widget.TextView
import android.widget.Toast
import java.io.File
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale

@SuppressLint("MissingInflatedId")
class GameModifierActivity : ThemedActivity(), GameAccentHost {
    companion object {
        const val EXTRA_GAME_ID = "EXTRA_GAME_ID"
    }

    private var gameId: String = GameCatalog.ID_BG0
    private lateinit var descriptor: GameDescriptor
    private lateinit var saveDir: File
    private var saveFiles: List<File> = emptyList()
    private lateinit var adapter: SavePreviewAdapter
    private var updatingSwitches = false
    private val trackedDialogs = mutableListOf<android.app.Dialog>()
    private val dateFormat = SimpleDateFormat("yyyy-MM-dd HH:mm", Locale.getDefault())

    override fun activeGameAccentColor(): Int =
        if (::descriptor.isInitialized) descriptor.accentColor else UiKit.primaryColor(this)

    private fun trackDialog(dlg: android.app.Dialog) {
        if (dlg is AlertDialog) UiKit.tintAlertDialog(dlg, activeGameAccentColor())
        trackedDialogs.removeAll { !it.isShowing }
        trackedDialogs.add(dlg)
    }

    private fun dismissTrackedDialogs() {
        for (dlg in trackedDialogs.toList()) {
            if (dlg.isShowing) try { dlg.dismiss() } catch (_: Throwable) {}
        }
        trackedDialogs.clear()
    }

    private fun tr(zh: String, ja: String, en: String): String =
        GamepadBridge.tr(this, zh, ja, en)

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_game_modifier)
        actionBar?.setDisplayHomeAsUpEnabled(true)

        gameId = intent.getStringExtra(EXTRA_GAME_ID)?.takeIf { it.isNotBlank() } ?: GameCatalog.ID_BG0
        descriptor = GameCatalog.descriptorFor(this, gameId)
        saveDir = AppStorage.gameSaveDir(this, gameId)

        val modLabel = getString(R.string.action_game_modifier)
        title = "${descriptor.localizedTitle(this)} · $modLabel"

        val listView = findViewById<ListView>(R.id.mod_save_list)
        val header = layoutInflater.inflate(R.layout.game_modifier_header, listView, false)
        listView.addHeaderView(header, null, false)

        val accent = descriptor.accentColor
        header.findViewById<View>(R.id.mod_header_card).background =
            UiKit.accentCard(this, accent, R.dimen.ui_radius_card, clickable = false)

        header.findViewById<TextView>(R.id.label_floating_modifier).text =
            tr("悬浮窗修改器", "フローティング改造", "Floating Modifier")
        header.findViewById<TextView>(R.id.label_ctrl_overlay).text =
            tr("Ctrl 快进键", "Ctrl 早送りキー", "Ctrl Skip Key")

        val swFloating = header.findViewById<Switch>(R.id.switch_floating_modifier)
        val swCtrl = header.findViewById<Switch>(R.id.switch_ctrl_overlay)
        swFloating.isSaveEnabled = false
        swCtrl.isSaveEnabled = false
        UiKit.tintSwitch(swFloating, accent)
        UiKit.tintSwitch(swCtrl, accent)

        swFloating.setOnCheckedChangeListener { _, isChecked ->
            if (updatingSwitches) return@setOnCheckedChangeListener
            AppSettings.setFloatingModifierEnabled(this, isChecked)
            refreshHeader()
        }
        swCtrl.setOnCheckedChangeListener { _, isChecked ->
            if (updatingSwitches) return@setOnCheckedChangeListener
            AppSettings.setCtrlOverlayEnabled(this, isChecked)
            refreshHeader()
        }

        val btnSpeed = header.findViewById<Button>(R.id.btn_mod_full_unlock)
        val btnPresets = header.findViewById<Button>(R.id.btn_mod_global_save)
        val btnSaves = header.findViewById<Button>(R.id.btn_mod_floating_cfg)
        val btnEncoding = header.findViewById<Button>(R.id.btn_mod_switch_dir)
        val btnFont = header.findViewById<Button>(R.id.btn_mod_font_size)
        val btnScroll = header.findViewById<Button>(R.id.btn_mod_scrollbar)
        val btnGamepad = header.findViewById<Button>(R.id.btn_mod_gamepad)

        btnSpeed.text = tr("默认倍速", "既定速度", "Default Speed")
        btnPresets.text = tr("修改预设", "プリセット", "Presets")
        btnSaves.text = getString(R.string.action_save_manager)
        btnEncoding.text = getString(R.string.hub_boot_entry)
        btnGamepad.text = getString(R.string.settings_gamepad)

        // Hide xsystem4-only font/scrollbar row cleanly
        (btnFont.parent as? View)?.visibility = View.GONE
        btnScroll.visibility = View.GONE

        for (btn in listOf(btnSpeed, btnPresets, btnSaves, btnEncoding, btnGamepad)) {
            UiKit.styleTonalAccentButton(btn, accent)
        }

        btnSpeed.setOnClickListener { showSpeedConfigDialog() }
        btnPresets.setOnClickListener { showPresetsDialog() }
        btnSaves.setOnClickListener {
            startActivity(Intent(this, SaveManagerActivity::class.java).apply {
                putExtra(GameHubActivity.EXTRA_GAME_ID, gameId)
            })
        }
        btnEncoding.setOnClickListener { showEncodingDialog() }
        btnGamepad.setOnClickListener {
            startActivity(Intent(this, GamepadSettingsActivity::class.java).apply {
                putExtra(GamepadSettingsActivity.EXTRA_GAME_ID, gameId)
                putExtra(GamepadSettingsActivity.EXTRA_PROFILE_KEY, gameId)
                putExtra(GamepadSettingsActivity.EXTRA_GAME_TITLE, descriptor.localizedTitle(this@GameModifierActivity))
            })
        }

        adapter = SavePreviewAdapter()
        listView.adapter = adapter
        listView.setOnItemClickListener { _, _, pos, _ ->
            val index = pos - listView.headerViewsCount
            if (index in saveFiles.indices) {
                startActivity(Intent(this, SaveManagerActivity::class.java).apply {
                    putExtra(GameHubActivity.EXTRA_GAME_ID, gameId)
                })
            }
        }

        refreshHeader()
    }

    override fun onResume() {
        super.onResume()
        refreshHeader()
    }

    override fun onDestroy() {
        dismissTrackedDialogs()
        super.onDestroy()
    }

    override fun onOptionsItemSelected(item: MenuItem): Boolean {
        if (item.itemId == android.R.id.home) {
            finish()
            return true
        }
        return super.onOptionsItemSelected(item)
    }

    private fun refreshHeader() {
        updatingSwitches = true
        try {
            findViewById<Switch>(R.id.switch_floating_modifier)?.isChecked =
                AppSettings.isFloatingModifierEnabled(this)
            findViewById<Switch>(R.id.switch_ctrl_overlay)?.isChecked =
                AppSettings.isCtrlOverlayEnabled(this)
        } finally {
            updatingSwitches = false
        }

        saveFiles = saveDir.walkTopDown().filter { it.isFile }.sortedByDescending { it.lastModified() }.toList()
        val speedStr = AppSettings.formatGameSpeed(AppSettings.getGameSpeedPercent(this, gameId))
        val charSpec = PartyModifierCatalog.findByGameId(gameId)
        val presetCount = descriptor.modifierPresets.size

        findViewById<TextView>(R.id.mod_target_title)?.text = descriptor.localizedTitle(this)
        findViewById<TextView>(R.id.mod_target_summary)?.text = if (charSpec != null) {
            tr(
                "默认倍速：$speedStr · 预设：$presetCount 项 · 角色：${charSpec.characters.size} 名",
                "既定速度：$speedStr · プリセット：$presetCount 件 · キャラ：${charSpec.characters.size} 名",
                "Speed: $speedStr · Presets: $presetCount · Party: ${charSpec.characters.size}"
            )
        } else {
            tr(
                "默认倍速：$speedStr · 预设：$presetCount 项",
                "既定速度：$speedStr · プリセット：$presetCount 件",
                "Speed: $speedStr · Presets: $presetCount"
            )
        }

        findViewById<Button>(R.id.btn_mod_full_unlock)?.text =
            "${tr("默认倍速", "既定速度", "Speed")} ($speedStr)"

        val emptyView = findViewById<TextView>(R.id.mod_empty_view)
        if (emptyView != null) {
            if (saveFiles.isEmpty()) {
                UiKit.bindEmptyState(
                    emptyView,
                    R.drawable.ic_tune,
                    tr(
                        "游戏内点击悬浮图标即可调速或修改数值",
                        "ゲーム中のフローティングアイコンから速度変更や改造ができます",
                        "Tap the floating icon in-game to adjust speed or values"
                    )
                )
                emptyView.visibility = View.VISIBLE
            } else {
                emptyView.visibility = View.GONE
            }
        }
        adapter.notifyDataSetChanged()
    }

    private fun showSpeedConfigDialog() {
        val currentPct = AppSettings.getGameSpeedPercent(this, gameId)
        var selectedPct = currentPct
        val padH = UiKit.dpInt(this, 24)
        val padV = UiKit.dpInt(this, 14)

        val container = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(padH, padV, padH, padV / 2)
        }
        val valueTv = TextView(this).apply {
            text = AppSettings.formatGameSpeed(selectedPct)
            textSize = 22f
            setTypeface(null, Typeface.BOLD)
            gravity = Gravity.CENTER_HORIZONTAL
            setTextColor(getColor(R.color.ui_text_primary))
        }
        // Steps of 25% from 50% to 800% -> 0..30
        val seek = SeekBar(this).apply {
            max = 30
            progress = ((selectedPct - 50) / 25).coerceIn(0, 30)
            UiKit.tintSeekBar(this, descriptor.accentColor)
            setOnSeekBarChangeListener(object : SeekBar.OnSeekBarChangeListener {
                override fun onProgressChanged(sb: SeekBar?, progress: Int, fromUser: Boolean) {
                    selectedPct = 50 + progress * 25
                    valueTv.text = AppSettings.formatGameSpeed(selectedPct)
                }
                override fun onStartTrackingTouch(sb: SeekBar?) {}
                override fun onStopTrackingTouch(sb: SeekBar?) {}
            })
        }
        container.addView(valueTv, LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT).apply {
            bottomMargin = UiKit.dpInt(this@GameModifierActivity, 10)
        })
        container.addView(seek, LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT))

        AlertDialog.Builder(this)
            .setTitle(R.string.ingame_speed)
            .setView(container)
            .setPositiveButton(R.string.ok) { _, _ ->
                AppSettings.setGameSpeedPercent(this, gameId, selectedPct)
                refreshHeader()
            }
            .setNeutralButton("1.0x") { _, _ ->
                AppSettings.setGameSpeedPercent(this, gameId, 100)
                refreshHeader()
            }
            .setNegativeButton(R.string.cancel, null)
            .show()
            .also(::trackDialog)
    }

    private fun showPresetsDialog() {
        val sb = StringBuilder()
        val charSpec = PartyModifierCatalog.findByGameId(gameId)
        val globalPresets = if (charSpec != null) {
            descriptor.modifierPresets.filterNot { charSpec.coversAddress(it.address) }
        } else {
            descriptor.modifierPresets
        }
        if (globalPresets.isNotEmpty()) {
            globalPresets.forEach { p ->
                sb.append("• ${p.label(this)}\n")
            }
            sb.append("\n")
        }
        if (charSpec != null) {
            sb.append(
                tr(
                    "队伍角色全属性修改 (${charSpec.characters.size} 名角色 + 自定义编号 #${charSpec.minCharId}–#${charSpec.maxCharId})：\n",
                    "パーティ全員ステータス改造 (${charSpec.characters.size} 名 + 任意ID #${charSpec.minCharId}–#${charSpec.maxCharId})：\n",
                    "Full Party Character Modifier (${charSpec.characters.size} chars + custom #${charSpec.minCharId}–#${charSpec.maxCharId}):\n"
                )
            )
            sb.append("• ").append(charSpec.stats.joinToString(" / ") { it.label(this) }).append("\n")
            sb.append("• ").append(charSpec.characters.joinToString("、") { it.name(this) }).append("\n\n")
        }
        sb.append(
            tr(
                "游戏内点击悬浮图标即可实时修改以上属性。",
                "ゲーム中のフローティングアイコンからリアルタイムに変更できます。",
                "Tap the floating icon in-game to edit these presets live."
            )
        )
        AlertDialog.Builder(this)
            .setTitle(tr("修改预设", "プリセット", "Presets"))
            .setMessage(sb.toString())
            .setPositiveButton(R.string.ok, null)
            .show()
            .also(::trackDialog)
    }

    private fun showEncodingDialog() {
        val options = arrayOf(
            getString(R.string.encoding_auto),
            getString(R.string.encoding_sjis),
            getString(R.string.encoding_gbk)
        )
        val current = when (AppSettings.getGameCodePage(this, gameId)) {
            932 -> 1
            936 -> 2
            else -> 0
        }
        AlertDialog.Builder(this)
            .setTitle(R.string.encoding_dialog_title)
            .setSingleChoiceItems(options, current) { dlg, which ->
                val cp = when (which) {
                    1 -> 932
                    2 -> 936
                    else -> 0
                }
                AppSettings.setGameCodePage(this, gameId, cp)
                dlg.dismiss()
                Toast.makeText(this, options[which], Toast.LENGTH_SHORT).show()
            }
            .setNegativeButton(R.string.cancel, null)
            .show()
            .also(::trackDialog)
    }

    private inner class SavePreviewAdapter : BaseAdapter() {
        override fun getCount(): Int = saveFiles.size
        override fun getItem(position: Int): File = saveFiles[position]
        override fun getItemId(position: Int): Long = position.toLong()

        override fun getView(position: Int, convertView: View?, parent: ViewGroup): View {
            val view = convertView ?: LayoutInflater.from(this@GameModifierActivity)
                .inflate(R.layout.list_item_entry, parent, false)
            val f = getItem(position)
            val rel = f.relativeTo(saveDir).path
            view.findViewById<TextView>(R.id.title).text = rel
            val kb = String.format(Locale.US, "%.1f KB", f.length() / 1024.0)
            view.findViewById<TextView>(R.id.meta).text = "$kb · ${dateFormat.format(Date(f.lastModified()))}"
            val ext = f.extension.uppercase(Locale.ROOT).ifEmpty { "DAT" }
            UiKit.bindChips(view, listOf(UiKit.Chip(ext, UiKit.Tone.PRIMARY)))
            view.findViewById<TextView>(R.id.chip1)?.let { UiKit.styleAccentChip(it, descriptor.accentColor) }
            return view
        }
    }
}
