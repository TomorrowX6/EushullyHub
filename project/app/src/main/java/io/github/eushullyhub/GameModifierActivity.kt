package io.github.eushullyhub

import android.app.AlertDialog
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

class GameModifierActivity : ThemedActivity(), GameAccentHost {
    companion object {
        const val EXTRA_GAME_ID = "EXTRA_GAME_ID"
    }

    private data class PreviewRow(
        val title: String,
        val meta: String,
        val chip: String,
        val isParty: Boolean
    )

    private var gameId: String = GameCatalog.ID_BG0
    private lateinit var descriptor: GameDescriptor
    private var previewRows: List<PreviewRow> = emptyList()
    private lateinit var adapter: ModifierPreviewAdapter
    private var updatingSwitches = false
    private val trackedDialogs = mutableListOf<android.app.Dialog>()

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

        val modLabel = getString(R.string.action_game_modifier)
        title = "${descriptor.localizedTitle(this)} · $modLabel"

        val listView = findViewById<ListView>(R.id.mod_preset_list)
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

        val btnSpeed = header.findViewById<Button>(R.id.btn_mod_speed)
        val btnPresets = header.findViewById<Button>(R.id.btn_mod_presets)
        btnSpeed.text = tr("默认倍速", "既定速度", "Default Speed")
        btnPresets.text = tr("修改预设", "プリセット", "Presets")
        UiKit.styleTonalAccentButton(btnSpeed, accent)
        UiKit.styleTonalAccentButton(btnPresets, accent)

        btnSpeed.setOnClickListener { showSpeedConfigDialog() }
        btnPresets.setOnClickListener { showPresetsDialog() }

        adapter = ModifierPreviewAdapter()
        listView.adapter = adapter
        listView.setOnItemClickListener { _, _, pos, _ ->
            val index = pos - listView.headerViewsCount
            val row = previewRows.getOrNull(index) ?: return@setOnItemClickListener
            if (row.isParty) {
                showPresetsDialog()
            } else {
                Toast.makeText(
                    this,
                    tr(
                        "游戏内点击悬浮图标即可实时修改以上属性",
                        "ゲーム中のフローティングアイコンからリアルタイムに変更できます",
                        "Tap the floating icon in-game to edit live"
                    ),
                    Toast.LENGTH_SHORT
                ).show()
            }
        }

        refreshHeader()
    }

    override fun onResume() {
        super.onResume()
        AppSettings.invalidateGamePrefCache()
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

        val speedStr = AppSettings.formatGameSpeed(AppSettings.getGameSpeedPercent(this, gameId))
        val charSpec = PartyModifierCatalog.findByGameId(gameId)
        val itemSpec = ItemModifierCatalog.specFor(gameId)
        val globalPresets = if (charSpec != null) {
            descriptor.modifierPresets.filterNot { charSpec.coversAddress(it.address) }
        } else {
            descriptor.modifierPresets
        }
        val presetCount = descriptor.modifierPresets.size

        findViewById<TextView>(R.id.mod_target_title)?.text = descriptor.localizedTitle(this)
        val baseSummary = if (charSpec != null) {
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
        val capabilityLine = if (itemSpec != null) {
            tr(
                "游戏内悬浮修改器支持全材料/道具修改与全局数值搜索",
                "ゲーム内フローティング改造で全素材・アイテム変更とグローバル変数検索に対応",
                "In-game floating modifier supports materials/items editing & global value scanner"
            )
        } else {
            tr(
                "游戏内悬浮修改器支持全局数值搜索",
                "ゲーム内フローティング改造でグローバル変数検索に対応",
                "In-game floating modifier supports global value scanner"
            )
        }
        findViewById<TextView>(R.id.mod_target_summary)?.text = "$baseSummary\n$capabilityLine"

        findViewById<Button>(R.id.btn_mod_speed)?.text =
            "${tr("默认倍速", "既定速度", "Speed")} ($speedStr)"

        val rows = ArrayList<PreviewRow>(globalPresets.size + 3)
        if (itemSpec != null) {
            rows.add(
                PreviewRow(
                    title = tr(
                        "全材料 / 道具修改",
                        "全素材・アイテム改造",
                        "Materials & Items Modifier"
                    ),
                    meta = itemSpec.banks.joinToString(" / ") { it.label(this) },
                    chip = tr("材料", "素材", "ITEMS"),
                    isParty = false
                )
            )
        }
        rows.add(
            PreviewRow(
                title = tr(
                    "全局数值搜索器",
                    "グローバル変数検索",
                    "Global Value Scanner"
                ),
                meta = tr(
                    "游戏内实时搜索、筛选并修改任意全局变量",
                    "ゲーム内で任意のグローバル変数をリアルタイム検索・変更",
                    "Search, filter and edit any global variable live in-game"
                ),
                chip = tr("搜索", "検索", "SCAN"),
                isParty = false
            )
        )
        if (charSpec != null) {
            rows.add(
                PreviewRow(
                    title = tr(
                        "队伍角色全属性修改 (${charSpec.characters.size} 名角色)",
                        "パーティ全員ステータス改造 (${charSpec.characters.size} 名)",
                        "Party Character Modifier (${charSpec.characters.size} chars)"
                    ),
                    meta = charSpec.stats.joinToString(" / ") { it.label(this) },
                    chip = tr("队伍", "パーティ", "PARTY"),
                    isParty = true
                )
            )
        }
        val presetChip = tr("预设", "プリセット", "PRESET")
        for (p in globalPresets) {
            rows.add(
                PreviewRow(
                    title = p.label(this),
                    meta = p.quickValues.joinToString(" · "),
                    chip = presetChip,
                    isParty = false
                )
            )
        }
        previewRows = rows

        val emptyView = findViewById<TextView>(R.id.mod_empty_view)
        if (emptyView != null) {
            if (previewRows.isEmpty()) {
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
        val itemSpec = ItemModifierCatalog.specFor(gameId)
        val globalPresets = if (charSpec != null) {
            descriptor.modifierPresets.filterNot { charSpec.coversAddress(it.address) }
        } else {
            descriptor.modifierPresets
        }
        if (itemSpec != null) {
            sb.append(
                tr(
                    "材料 / 道具修改：\n",
                    "素材・アイテム改造：\n",
                    "Materials & Items Modifier:\n"
                )
            )
            sb.append("• ").append(itemSpec.banks.joinToString(" / ") { it.label(this) }).append("\n\n")
        }
        sb.append(
            tr(
                "全局数值搜索器：\n• 支持首次搜索、增减/变化筛选及实时写入\n\n",
                "グローバル変数検索：\n• 初回検索・増減/変化フィルタ・リアルタイム書込に対応\n\n",
                "Global Value Scanner:\n• Exact scan, changed/increased/decreased filters & live edit\n\n"
            )
        )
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

    private class PreviewViewHolder(
        val title: TextView,
        val meta: TextView,
        val chip1: TextView
    )

    private inner class ModifierPreviewAdapter : BaseAdapter() {
        override fun getCount(): Int = previewRows.size
        override fun getItem(position: Int): PreviewRow = previewRows[position]
        override fun getItemId(position: Int): Long = position.toLong()

        override fun getView(position: Int, convertView: View?, parent: ViewGroup): View {
            val view: View
            val holder: PreviewViewHolder
            if (convertView != null && convertView.tag is PreviewViewHolder) {
                view = convertView
                holder = view.tag as PreviewViewHolder
            } else {
                view = LayoutInflater.from(this@GameModifierActivity)
                    .inflate(R.layout.list_item_entry, parent, false)
                val chip1 = view.findViewById<TextView>(R.id.chip1)
                chip1.visibility = View.VISIBLE
                UiKit.styleAccentChip(chip1, descriptor.accentColor)
                view.findViewById<View>(R.id.chip2)?.visibility = View.GONE
                view.findViewById<View>(R.id.chip3)?.visibility = View.GONE
                holder = PreviewViewHolder(
                    title = view.findViewById(R.id.title),
                    meta = view.findViewById(R.id.meta),
                    chip1 = chip1
                )
                view.tag = holder
            }
            val row = getItem(position)
            holder.title.text = row.title
            holder.meta.text = row.meta
            holder.chip1.text = row.chip
            return view
        }
    }
}
