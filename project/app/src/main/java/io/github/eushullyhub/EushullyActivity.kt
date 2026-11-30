package io.github.eushullyhub

import android.content.Context
import android.os.Bundle
import android.view.KeyEvent
import android.view.MotionEvent
import android.view.View
import android.view.ViewGroup
import android.view.WindowManager
import android.widget.FrameLayout
import org.libsdl.app.SDLActivity

/**
 * Native SDL2 + OpenMaidEngine runtime activity running in the isolated `:game` process.
 * Carries AliceHub's draggable floating modifier/speed overlay, CTRL fast-forward button,
 * full customizable VirtualGamepadView, and Bluetooth/USB physical gamepad routing.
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
    private var gamepadView: VirtualGamepadView? = null
    private var floatingOverlay: FloatingModifierOverlay? = null
    private var gamepadConfigDialog: android.app.AlertDialog? = null
    private var currentGamepadProfile: GamepadProfile = GamepadProfile()

    override fun attachBaseContext(newBase: Context) {
        super.attachBaseContext(AppSettings.wrapThemeContext(newBase))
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
        val cp = intent?.getIntExtra(EXTRA_CODE_PAGE, 0) ?: 0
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
        gameId = intent?.getStringExtra(EXTRA_GAME_ID)?.takeIf { it.isNotBlank() } ?: GameCatalog.ID_BG0
        super.onCreate(savedInstanceState)
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        AppSettings.setRunningGameId(this, gameId)

        // Apply saved game speed
        val savedPct = AppSettings.getGameSpeedPercent(this, gameId)
        runCatching { EushullyBridge.nativeSetSpeed(savedPct / 100f) }

        attachOverlays()
    }

    override fun onResume() {
        super.onResume()
        floatingOverlay?.syncVisibility()
        floatingOverlay?.refreshSpeedBadge()
        reloadGamepadProfile()
    }

    override fun onDestroy() {
        GamepadBridge.onEmulatorCommand = null
        GamepadBridge.onCtrlToggleChanged = null
        GamepadBridge.nativeClearVirtualInputs()
        try { if (gamepadConfigDialog?.isShowing == true) gamepadConfigDialog?.dismiss() } catch (_: Throwable) {}
        gamepadConfigDialog = null
        floatingOverlay?.detach()
        AppSettings.setRunningGameId(this, null)
        super.onDestroy()
    }

    private fun attachOverlays() {
        val root = window.decorView as? FrameLayout ?: return

        val gp = VirtualGamepadView(this).apply {
            passthroughTargetProvider = { mSurface }
        }
        gamepadView = gp
        root.addView(
            gp,
            FrameLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT)
        )

        val overlay = FloatingModifierOverlay(
            activity = this,
            gameId = gameId,
            onToggleCtrlSkip = { held ->
                runCatching { EushullyBridge.nativeSetCtrlSkip(held) }
                gamepadView?.setCtrlToggleLatched(held)
            },
            onSpeedChanged = { pct ->
                runCatching { EushullyBridge.nativeSetSpeed(pct / 100f) }
            },
            onOpenGamepadConfig = { openGamepadConfigDialog() },
            onRightClick = {
                runCatching {
                    EushullyBridge.nativeInjectMouse(1, true, 400, 300)
                    EushullyBridge.nativeInjectMouse(1, false, 400, 300)
                }
            },
            onReturnToTitle = { runCatching { EushullyBridge.nativeReturnToTitle() } },
            onSaveAndExit = {
                runCatching { EushullyBridge.nativeRequestQuit() }
                finish()
            }
        )
        floatingOverlay = overlay
        overlay.attach(root)

        GamepadBridge.onEmulatorCommand = { cmd ->
            when (cmd) {
                GamepadBridge.EMU_OPEN_MENU -> floatingOverlay?.openMainMenu()
                GamepadBridge.EMU_TOGGLE_VPAD -> {
                    val toggled = currentGamepadProfile.copy(
                        virtual = currentGamepadProfile.virtual.copy(enabled = !currentGamepadProfile.virtual.enabled)
                    )
                    currentGamepadProfile = toggled
                    GamepadBridge.syncProfileToNative(toggled)
                    gamepadView?.setProfile(toggled)
                }
                GamepadBridge.EMU_TOGGLE_CURSOR -> GamepadBridge.nativeResetGamepadCursor(true)
            }
        }
        GamepadBridge.onCtrlToggleChanged = { latched ->
            floatingOverlay?.setCtrlLatched(latched)
            gamepadView?.setCtrlToggleLatched(latched)
        }

        reloadGamepadProfile()
    }

    private fun reloadGamepadProfile() {
        val prof = GamepadBridge.loadAndSyncToNative(this, gameId)
        currentGamepadProfile = prof
        gamepadView?.setProfile(prof)
    }

    private fun openGamepadConfigDialog() {
        val desc = GameCatalog.descriptorFor(this, gameId)
        val ctx = android.view.ContextThemeWrapper(
            AppSettings.wrapThemeContext(this),
            AppSettings.resolveThemeRes(this)
        )
        val vOn = currentGamepadProfile.virtual.enabled
        val pOn = currentGamepadProfile.physical.enabled
        val items = arrayOf(
            "${GamepadBridge.tr(this, "虚拟手柄", "仮想パッド", "Virtual Gamepad")}: ${if (vOn) "ON" else "OFF"}",
            "${GamepadBridge.tr(this, "实体手柄", "物理コントローラー", "Physical Controller")}: ${if (pOn) "ON" else "OFF"}",
            "${GamepadBridge.tr(this, "切换预设", "プリセット切替", "Switch Preset")}: ${GamepadBridge.presetShortName(this, currentGamepadProfile.virtual.presetId)}"
        )
        try { if (gamepadConfigDialog?.isShowing == true) gamepadConfigDialog?.dismiss() } catch (_: Throwable) {}
        val dlg = android.app.AlertDialog.Builder(ctx)
            .setTitle("${desc.localizedTitle(this)} · ${getString(R.string.settings_gamepad)}")
            .setItems(items) { _, which ->
                val next = when (which) {
                    0 -> currentGamepadProfile.copy(virtual = currentGamepadProfile.virtual.copy(enabled = !vOn))
                    1 -> currentGamepadProfile.copy(physical = currentGamepadProfile.physical.copy(enabled = !pOn))
                    else -> {
                        val nextPreset = if (currentGamepadProfile.virtual.presetId == GamepadBridge.PRESET_VN_MOUSE) {
                            GamepadBridge.PRESET_RPG_DUNGEON
                        } else {
                            GamepadBridge.PRESET_VN_MOUSE
                        }
                        currentGamepadProfile.copy(
                            virtual = currentGamepadProfile.virtual.copy(
                                enabled = true,
                                presetId = nextPreset,
                                controls = GamepadBridge.buildPresetControls(nextPreset)
                            )
                        )
                    }
                }
                val saved = GamepadBridge.saveProfile(
                    this, next, gameId, GamepadBridge.hasPerGameOverride(this, gameId)
                )
                currentGamepadProfile = saved
                GamepadBridge.syncProfileToNative(saved)
                gamepadView?.setProfile(saved)
            }
            .setNegativeButton(R.string.cancel, null)
            .show()
        UiKit.tintAlertDialog(dlg, desc.accentColor)
        gamepadConfigDialog = dlg
    }

    override fun dispatchKeyEvent(event: KeyEvent): Boolean {
        if (currentGamepadProfile.physical.enabled && GamepadBridge.isGamepadKeyEvent(event)) {
            if (event.repeatCount == 0 && (event.action == KeyEvent.ACTION_DOWN || event.action == KeyEvent.ACTION_UP)) {
                GamepadBridge.nativeSetAndroidControllerKey(
                    event.deviceId,
                    event.keyCode,
                    event.action == KeyEvent.ACTION_DOWN
                )
            }
            return true
        }
        return super.dispatchKeyEvent(event)
    }

    override fun dispatchGenericMotionEvent(event: MotionEvent): Boolean {
        if (currentGamepadProfile.physical.enabled) {
            val axes = GamepadBridge.extractMotionAxes(event)
            if (axes != null) {
                GamepadBridge.nativeSetAndroidControllerMotion(
                    event.deviceId,
                    axes[0], axes[1], axes[2], axes[3], axes[4], axes[5], axes[6], axes[7]
                )
                return true
            }
        }
        return super.dispatchGenericMotionEvent(event)
    }

    @Deprecated("Deprecated in Java")
    override fun onBackPressed() {
        floatingOverlay?.openMainMenu()
    }
}
