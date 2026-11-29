package io.github.eushullyhub

import android.app.AlertDialog
import android.content.Context
import android.graphics.Color
import android.graphics.Typeface
import android.graphics.drawable.GradientDrawable
import android.os.Bundle
import android.text.InputType
import android.view.Gravity
import android.view.View
import android.view.ViewGroup
import android.view.WindowManager
import android.widget.Button
import android.widget.EditText
import android.widget.FrameLayout
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.TextView
import android.widget.Toast
import org.libsdl.app.SDLActivity

/**
 * Native SDL2 + OpenMaidEngine runtime activity running in the isolated `:game` process,
 * carrying AliceHub's floating quick-menu pill, game speed control, Ctrl fast-forward,
 * virtual gamepad overlay, and live global memory modifier.
 */
class EushullyActivity : SDLActivity() {
    companion object {
        const val EXTRA_GAME_ID = "GAME_ID"
        const val EXTRA_GAME_ROOT = "GAME_ROOT"
        const val EXTRA_SAVE_DIR = "SAVE_DIR"
        const val EXTRA_CODE_PAGE = "CODE_PAGE"
        const val EXTRA_SELFTEST = "SELFTEST"
    }

    private var gameId: String = GameCatalog.ID_BG0
    private var ctrlSkipHeld: Boolean = false
    private var currentSpeed: Float = 1.0f
    private var gamepadView: VirtualGamepadView? = null
    private lateinit var speedBadge: TextView
    private lateinit var ctrlPill: TextView

    override fun attachBaseContext(newBase: Context) {
        super.attachBaseContext(AppSettings.wrapContext(newBase))
    }

    override fun getLibraries(): Array<String> = arrayOf(
        "SDL2",
        "ome_engine",
        "eushully_sdl"
    )

    override fun getMainSharedObject(): String =
        applicationInfo.nativeLibraryDir + "/libeushully_sdl.so"

    override fun getArguments(): Array<String> {
        val selftest = intent?.getBooleanExtra(EXTRA_SELFTEST, false) ?: false
        val fontDir = AppStorage.fontsDir(this).absolutePath
        if (selftest) {
            return arrayOf(
                "--selftest",
                "--codepage", "936",
                "--font-dir", fontDir
            )
        }
        val root = intent?.getStringExtra(EXTRA_GAME_ROOT) ?: ""
        val saveDir = intent?.getStringExtra(EXTRA_SAVE_DIR) ?: AppStorage.gameSaveDir(this, gameId).absolutePath
        val cp = intent?.getIntExtra(EXTRA_CODE_PAGE, 932) ?: 932
        val args = mutableListOf(
            "--game-root", root,
            "--save-dir", saveDir,
            "--codepage", cp.toString(),
            "--font-dir", fontDir
        )
        if (gameId.isNotBlank() && !gameId.startsWith("custom_")) {
            args += listOf("--game", gameId)
        }
        return args.toTypedArray()
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        gameId = intent?.getStringExtra(EXTRA_GAME_ID) ?: GameCatalog.ID_BG0
        super.onCreate(savedInstanceState)
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        attachOverlayControls()
    }

    private fun dp(v: Int): Int = (v * resources.displayMetrics.density + 0.5f).toInt()

    private fun makePill(textLabel: String, bgColor: Int): TextView {
        return TextView(this).apply {
            text = textLabel
            textSize = 12f
            typeface = Typeface.DEFAULT_BOLD
            setTextColor(Color.WHITE)
            setPadding(dp(11), dp(6), dp(11), dp(6))
            background = GradientDrawable().apply {
                cornerRadius = dp(999).toFloat()
                setColor(bgColor)
                setStroke(dp(1), 0x55FFFFFF)
            }
        }
    }

    private fun attachOverlayControls() {
        val root = window.decorView as? FrameLayout ?: return

        // Virtual gamepad layer
        val gp = VirtualGamepadView(
            this,
            onKey = { vk, pressed -> runCatching { EushullyBridge.nativeInjectKey(vk, pressed) } },
            onRightClick = { pressed -> runCatching { EushullyBridge.nativeInjectMouse(1, pressed, 400, 300) } }
        ).apply {
            visibility = if (AppSettings.virtualGamepadDefault(this@EushullyActivity)) View.VISIBLE else View.GONE
        }
        gamepadView = gp
        root.addView(gp, FrameLayout.LayoutParams(
            ViewGroup.LayoutParams.MATCH_PARENT,
            ViewGroup.LayoutParams.MATCH_PARENT
        ))

        // AliceHub-style floating top-right HUD pills (CTRL fast-forward + Speed + MENU)
        val bar = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
        }

        ctrlPill = makePill("CTRL", 0x88171A21.toInt()).apply {
            setOnClickListener { toggleCtrlSkip() }
        }
        speedBadge = makePill("1.0x", 0x88171A21.toInt()).apply {
            setOnClickListener { cycleSpeed() }
        }
        val menuPill = makePill("MENU", 0xBB4A6CF7.toInt()).apply {
            setOnClickListener { showInGameMenu() }
        }

        val lp = LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.WRAP_CONTENT,
            ViewGroup.LayoutParams.WRAP_CONTENT
        ).apply { marginStart = dp(6) }

        bar.addView(ctrlPill)
        bar.addView(speedBadge, lp)
        bar.addView(menuPill, lp)

        root.addView(bar, FrameLayout.LayoutParams(
            ViewGroup.LayoutParams.WRAP_CONTENT,
            ViewGroup.LayoutParams.WRAP_CONTENT,
            Gravity.TOP or Gravity.END
        ).apply {
            topMargin = dp(10)
            marginEnd = dp(12)
        })
    }

    private fun toggleCtrlSkip() {
        ctrlSkipHeld = !ctrlSkipHeld
        runCatching { EushullyBridge.nativeSetCtrlSkip(ctrlSkipHeld) }
        (ctrlPill.background as? GradientDrawable)?.setColor(
            if (ctrlSkipHeld) 0xCC10B981.toInt() else 0x88171A21.toInt()
        )
    }

    private fun cycleSpeed() {
        val steps = floatArrayOf(1.0f, 1.5f, 2.0f, 4.0f, 0.5f)
        val idx = steps.indexOfFirst { kotlin.math.abs(it - currentSpeed) < 0.05f }
        currentSpeed = steps[(idx + 1) % steps.size]
        runCatching { EushullyBridge.nativeSetSpeed(currentSpeed) }
        speedBadge.text = "${currentSpeed}x"
    }

    private fun showInGameMenu() {
        val gpVisible = gamepadView?.visibility == View.VISIBLE
        val items = arrayOf(
            "${getString(R.string.ingame_speed)}: ${currentSpeed}x",
            "${getString(R.string.ingame_ctrl_skip)}: ${if (ctrlSkipHeld) "ON" else "OFF"}",
            getString(R.string.ingame_right_click),
            "${getString(R.string.ingame_gamepad)}: ${if (gpVisible) "ON" else "OFF"}",
            getString(R.string.ingame_modifier),
            getString(R.string.ingame_return_title),
            getString(R.string.ingame_exit)
        )
        AlertDialog.Builder(this)
            .setTitle(R.string.ingame_menu_title)
            .setItems(items) { _, which ->
                when (which) {
                    0 -> showSpeedDialog()
                    1 -> toggleCtrlSkip()
                    2 -> {
                        runCatching {
                            EushullyBridge.nativeInjectMouse(1, true, 400, 300)
                            EushullyBridge.nativeInjectMouse(1, false, 400, 300)
                        }
                    }
                    3 -> {
                        gamepadView?.visibility = if (gpVisible) View.GONE else View.VISIBLE
                    }
                    4 -> showLiveModifierDialog()
                    5 -> runCatching { EushullyBridge.nativeReturnToTitle() }
                    6 -> {
                        runCatching { EushullyBridge.nativeRequestQuit() }
                        finish()
                    }
                }
            }
            .setNegativeButton(R.string.cancel, null)
            .show()
    }

    private fun showSpeedDialog() {
        val presets = floatArrayOf(0.5f, 1.0f, 1.5f, 2.0f, 3.0f, 4.0f, 8.0f)
        val labels = presets.map { "${it}x" }.toTypedArray()
        AlertDialog.Builder(this)
            .setTitle(R.string.ingame_speed)
            .setItems(labels) { _, which ->
                currentSpeed = presets[which]
                runCatching { EushullyBridge.nativeSetSpeed(currentSpeed) }
                speedBadge.text = "${currentSpeed}x"
            }
            .show()
    }

    private fun showLiveModifierDialog() {
        val desc = GameCatalog.findById(gameId)
        val presets = desc?.modifierPresets.orEmpty()

        val scroll = ScrollView(this)
        val box = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(18), dp(12), dp(18), dp(12))
        }
        scroll.addView(box)

        // Preset rows (e.g. 战女神ZERO Celica HP/MP/TP/ATK/DEF)
        for (preset in presets) {
            val curVal = runCatching { EushullyBridge.nativeReadGlobalInt(preset.address) }.getOrDefault(Long.MIN_VALUE)
            val label = TextView(this).apply {
                text = "${preset.label(this@EushullyActivity)}  [0x${preset.address.toString(16)}] = ${
                    if (curVal == Long.MIN_VALUE) "?" else curVal.toString()
                }"
                textSize = 13f
                typeface = Typeface.DEFAULT_BOLD
            }
            val row = LinearLayout(this).apply {
                orientation = LinearLayout.HORIZONTAL
                setPadding(0, dp(4), 0, dp(10))
            }
            for (qv in preset.quickValues) {
                val b = Button(this).apply {
                    text = qv.toString()
                    setOnClickListener {
                        val ok = runCatching { EushullyBridge.nativeWriteGlobalInt(preset.address, qv) }.getOrDefault(false)
                        if (ok) {
                            label.text = "${preset.label(this@EushullyActivity)}  [0x${preset.address.toString(16)}] = $qv"
                            Toast.makeText(this@EushullyActivity, "OK: $qv", Toast.LENGTH_SHORT).show()
                        }
                    }
                }
                row.addView(b)
            }
            box.addView(label)
            box.addView(row)
        }

        // Custom global address editor
        val customTitle = TextView(this).apply {
            text = "自定义全局变量 (Hex/Dec 地址)"
            typeface = Typeface.DEFAULT_BOLD
            setPadding(0, dp(8), 0, dp(4))
        }
        val addrInput = EditText(this).apply {
            hint = "Address (e.g. 0x8b48f)"
            inputType = InputType.TYPE_CLASS_TEXT
        }
        val valInput = EditText(this).apply {
            hint = "Value (integer)"
            inputType = InputType.TYPE_CLASS_NUMBER or InputType.TYPE_NUMBER_FLAG_SIGNED
        }
        val btnRow = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL }
        val btnRead = Button(this).apply {
            text = "Read"
            setOnClickListener {
                val addr = parseAddr(addrInput.text.toString()) ?: return@setOnClickListener
                val v = runCatching { EushullyBridge.nativeReadGlobalInt(addr) }.getOrDefault(Long.MIN_VALUE)
                if (v != Long.MIN_VALUE) valInput.setText(v.toString())
            }
        }
        val btnWrite = Button(this).apply {
            text = "Write"
            setOnClickListener {
                val addr = parseAddr(addrInput.text.toString()) ?: return@setOnClickListener
                val v = valInput.text.toString().trim().toLongOrNull() ?: return@setOnClickListener
                val ok = runCatching { EushullyBridge.nativeWriteGlobalInt(addr, v) }.getOrDefault(false)
                Toast.makeText(this@EushullyActivity, if (ok) "Written $v" else "Write failed", Toast.LENGTH_SHORT).show()
            }
        }
        btnRow.addView(btnRead)
        btnRow.addView(btnWrite)
        box.addView(customTitle)
        box.addView(addrInput)
        box.addView(valInput)
        box.addView(btnRow)

        AlertDialog.Builder(this)
            .setTitle(R.string.ingame_modifier)
            .setView(scroll)
            .setPositiveButton(R.string.ok, null)
            .show()
    }

    private fun parseAddr(s: String): Int? {
        val t = s.trim()
        return if (t.startsWith("0x", ignoreCase = true)) {
            t.substring(2).toIntOrNull(16)
        } else {
            t.toIntOrNull()
        }
    }

    @Deprecated("Deprecated in Java")
    override fun onBackPressed() {
        showInGameMenu()
    }
}
