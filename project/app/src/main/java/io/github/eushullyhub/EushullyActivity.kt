package io.github.eushullyhub

import android.app.AlertDialog
import android.app.Dialog
import android.content.Context
import android.content.Intent
import android.hardware.input.InputManager
import android.graphics.Color
import android.graphics.Typeface
import android.graphics.drawable.ColorDrawable
import android.graphics.drawable.GradientDrawable
import android.os.Build
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.os.Process
import android.os.SystemClock
import android.text.InputFilter
import android.text.InputType
import android.util.Log
import android.util.TypedValue
import android.view.ContextThemeWrapper
import android.view.Gravity
import android.view.InputDevice
import android.view.KeyEvent
import android.view.MotionEvent
import android.view.View
import android.view.ViewGroup
import android.view.Window
import android.view.WindowManager
import android.view.animation.DecelerateInterpolator
import android.view.inputmethod.EditorInfo
import android.widget.Button
import android.widget.EditText
import android.widget.FrameLayout
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.TextView
import android.widget.Toast
import android.window.OnBackInvokedCallback
import android.window.OnBackInvokedDispatcher
import org.libsdl.app.SDLActivity
import java.io.File
import java.lang.ref.WeakReference
import java.util.Locale
import java.util.concurrent.CountDownLatch
import java.util.concurrent.atomic.AtomicBoolean
import java.util.concurrent.atomic.AtomicReference

/**
 * Native SDL2 + OpenMaidEngine runtime activity running in the isolated `:game` process.
 * Carries AliceHub's draggable floating modifier/speed overlay, CTRL fast-forward button,
 * full customizable VirtualGamepadView, Bluetooth/USB physical gamepad routing,
 * Material 3 exit confirmation dialog, and crash report integration.
 */
class EushullyActivity : SDLActivity() {
    companion object {
        private const val TAG = "EushullyActivity"
        const val EXTRA_GAME_ID = "GAME_ID"
        const val EXTRA_GAME_ROOT = "GAME_ROOT"
        const val EXTRA_SAVE_DIR = "SAVE_DIR"
        const val EXTRA_CODE_PAGE = "CODE_PAGE"
        const val EXTRA_GAME_FONT = "GAME_FONT"
        const val EXTRA_SELFTEST = "SELFTEST"

        @JvmStatic
        fun appendDeveloperArgs(args: MutableList<String>, config: DeveloperConfig.Config) {
            if (config.forceSoftwareRenderer) {
                args.add("--software")
            }
            val extra = DeveloperConfig.parseExtraArgs(config.extraEngineArgs)
            if (extra.isNotEmpty()) {
                args.addAll(extra)
            }
        }

        @Volatile
        private var activeInstance: WeakReference<EushullyActivity>? = null

        fun showTextEntryDialog(title: String, prompt: String, initial: String, maxChars: Int): String? {
            if (Looper.myLooper() == Looper.getMainLooper()) {
                Log.w(TAG, "showTextEntryDialog called on main thread; refusing to block")
                return null
            }
            val act = activeInstance?.get() ?: return null
            if (act.isFinishing || act.isDestroyed || act.exitRequested) return null
            return act.showTextEntryDialogBlocking(title, prompt, initial, maxChars)
        }
    }

    private var gameId: String = GameCatalog.ID_BG0
    private val mainHandler = Handler(Looper.getMainLooper())
    private var gamepadView: VirtualGamepadView? = null
    private var cursorOverlay: VirtualCursorOverlayView? = null
    private var floatingOverlay: FloatingModifierOverlay? = null
    private var aiTranslatorOverlay: FloatingTranslatorOverlay? = null
    private var isActivityResumed = false
    private var debugHud: DeveloperDebugHud? = null
    private var gamepadConfigDialog: AlertDialog? = null
    private val textEntryLock = Any()
    private var textEntryDialog: AlertDialog? = null
    private var textEntryLatch: CountDownLatch? = null
    private var destroying = false
    private var exitConfirmDialog: Dialog? = null
    private var pendingRightClickRelease: Runnable? = null
    private var currentGamepadProfile: GamepadProfile = GamepadProfile()
    private var backInvokedCallback: Any? = null
    private var inputDeviceListener: InputManager.InputDeviceListener? = null
    private var surfaceLayoutListener: View.OnLayoutChangeListener? = null
    private var backHandledInCurrentGesture = false
    private var lastBackDispatchMs = 0L
    @Volatile private var exitRequested = false
    private val fallbackFinishRunnable = Runnable {
        if (!isFinishing && !isDestroyed) {
            finish()
        }
    }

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
        val baseFontDir = AppStorage.fontsDir(this).absolutePath
        val crashLogPath = File(getExternalFilesDir(null) ?: filesDir, "crash.log").absolutePath
        SDLActivity.nativeSetenv("EUSHULLY_CRASH_LOG_PATH", crashLogPath)
        val devCfg = DeveloperConfig.load(this)
        applyDeveloperEnvironment(devCfg)
        if (selftest) {
            return arrayOf(
                "--selftest",
                "--codepage", "936",
                "--font-dir", baseFontDir,
                "--crash-log", crashLogPath
            )
        }
        val root = intent?.getStringExtra(EXTRA_GAME_ROOT) ?: ""
        val saveDir = intent?.getStringExtra(EXTRA_SAVE_DIR) ?: AppStorage.gameSaveDir(this, gameId).absolutePath
        val cp = intent?.getIntExtra(EXTRA_CODE_PAGE, 0) ?: 0
        val savedPct = AppSettings.getGameSpeedPercent(this, gameId)
        val speedArg = String.format(Locale.US, "%.2f", savedPct / 100f)
        val customFont = if (intent?.hasExtra(EXTRA_GAME_FONT) == true) {
            intent?.getStringExtra(EXTRA_GAME_FONT)
        } else {
            GameFontSettings.resolveEffectiveFontPath(this, gameId, root.takeIf { it.isNotBlank() }?.let { File(it) })
        }
        val effectiveFontDir = GameFontSettings.prepareEngineFontDirArg(this, customFont, baseFontDir)
        val args = mutableListOf(
            "--game-root", root,
            "--save-dir", saveDir,
            "--codepage", cp.toString(),
            "--speed", speedArg,
            "--font-dir", effectiveFontDir,
            "--crash-log", crashLogPath
        )
        if (gameId.isNotBlank() && !gameId.startsWith("custom_")) {
            args += listOf("--game", gameId)
        }
        appendDeveloperArgs(args, devCfg)
        DeveloperLogger.logIfEnabled(
            this,
            TAG,
            "INFO",
            "Launching gameId=$gameId root=$root saveDir=$saveDir cp=$cp speed=$speedArg font=${customFont ?: "default"} args=${args.joinToString(" ")}"
        )
        return args.toTypedArray()
    }

    private fun applyDeveloperEnvironment(devCfg: DeveloperConfig.Config) {
        if (devCfg.sdlVerboseLog) {
            SDLActivity.nativeSetenv("SDL_EVENT_LOGGING", "1")
        }
        when (devCfg.vsyncOverride) {
            DeveloperConfig.VSYNC_ON -> SDLActivity.nativeSetenv("SDL_RENDER_VSYNC", "1")
            DeveloperConfig.VSYNC_OFF -> SDLActivity.nativeSetenv("SDL_RENDER_VSYNC", "0")
        }
        if (devCfg.audioDriverOverride != DeveloperConfig.AUDIO_AUTO) {
            SDLActivity.nativeSetenv("SDL_AUDIODRIVER", devCfg.audioDriverOverride)
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        ErrorReportKit.installUncaughtExceptionHandler(this)
        ErrorReportKit.ensureSeenBaselineInitialized(this, offsetMs = -1000L)
        gameId = intent?.getStringExtra(EXTRA_GAME_ID)?.takeIf { it.isNotBlank() } ?: GameCatalog.ID_BG0
        activeInstance = WeakReference(this)
        super.onCreate(savedInstanceState)
        EushullyBridge.ensureLoaded()
        GamepadBridge.invalidateCanvasSizeCache()
        applyImmersiveFullscreen()
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        AppSettings.setRunningGameIdSync(this, gameId)

        attachOverlays()
        registerModernBackCallback()
        registerControllerDisconnectListener()
    }

    private fun registerControllerDisconnectListener() {
        val im = getSystemService(Context.INPUT_SERVICE) as? InputManager ?: return
        if (inputDeviceListener != null) return
        val listener = object : InputManager.InputDeviceListener {
            override fun onInputDeviceAdded(deviceId: Int) {
                GamepadBridge.invalidateDeviceCaps(deviceId)
            }
            override fun onInputDeviceChanged(deviceId: Int) {
                GamepadBridge.invalidateDeviceCaps(deviceId)
            }
            override fun onInputDeviceRemoved(deviceId: Int) {
                GamepadBridge.onAndroidControllerRemoved(deviceId)
            }
        }
        inputDeviceListener = listener
        runCatching { im.registerInputDeviceListener(listener, mainHandler) }
    }

    private fun unregisterControllerDisconnectListener() {
        val listener = inputDeviceListener ?: return
        inputDeviceListener = null
        val im = getSystemService(Context.INPUT_SERVICE) as? InputManager ?: return
        runCatching { im.unregisterInputDeviceListener(listener) }
    }

    override fun onNewIntent(intent: Intent?) {
        super.onNewIntent(intent)
        val incomingId = intent?.getStringExtra(EXTRA_GAME_ID)?.takeIf { it.isNotBlank() }
        if (incomingId != null && incomingId != gameId) {
            // Do not overwrite runningGameId or switch intents; this :game process is still executing gameId.
            AppSettings.setRunningGameIdSync(this, gameId)
            val curTitle = GameCatalog.descriptorFor(this, gameId).localizedTitle(this)
            Toast.makeText(
                this,
                GamepadBridge.tr(
                    this,
                    "《$curTitle》仍在后台运行，请先退出当前游戏后再启动其他游戏",
                    "「$curTitle」が実行中です。終了してから他のゲームを起動してください",
                    "\"$curTitle\" is still running. Exit it before launching another game."
                ),
                Toast.LENGTH_LONG
            ).show()
        }
    }

    override fun onResume() {
        super.onResume()
        isActivityResumed = true
        AppSettings.invalidateGamePrefCache()
        aiTranslatorOverlay?.onActivityResume()
        floatingOverlay?.syncVisibility()
        floatingOverlay?.refreshSpeedBadge()
        reloadGamepadProfile()
    }

    override fun onPause() {
        isActivityResumed = false
        aiTranslatorOverlay?.onActivityPause()
        pendingRightClickRelease?.let { mainHandler.removeCallbacks(it) }
        pendingRightClickRelease = null
        releaseAllRuntimeInputs()
        val saveDir = File(intent?.getStringExtra(EXTRA_SAVE_DIR) ?: AppStorage.gameSaveDir(this, gameId).absolutePath)
        WebDavSaveSync.triggerBackgroundUploadAsync(this, saveDir)
        super.onPause()
    }

    fun currentAiTranslateGameKey(): String? =
        AiTranslateConfig.normalizeGameKey(gameId)

    fun currentAiTranslateEffectiveConfig(): AiTranslateConfig.EffectiveConfig =
        AiTranslateConfig.load(this).effectiveForGame(currentAiTranslateGameKey())

    fun isAiTranslateEnabled(): Boolean =
        currentAiTranslateEffectiveConfig().enabled

    fun isAiOverlayActive(): Boolean {
        val cfg = currentAiTranslateEffectiveConfig()
        return cfg.enabled && !cfg.isInjectMode
    }

    fun isAiOverlayTransparent(): Boolean =
        currentAiTranslateEffectiveConfig().overlayTransparent

    fun isAiOverlayLocked(): Boolean =
        currentAiTranslateEffectiveConfig().overlayLocked

    private fun ensureAiTranslatorAttached() {
        if (isFinishing || isDestroyed) return
        if (aiTranslatorOverlay == null) {
            aiTranslatorOverlay = FloatingTranslatorOverlay(this).also { it.attach(isActivityResumed) }
        } else {
            aiTranslatorOverlay?.reloadConfigAndSync()
        }
    }

    fun toggleAiTranslateEnabled(): AiTranslateConfig.EffectiveConfig {
        val key = currentAiTranslateGameKey()
        val cur = AiTranslateConfig.load(this).effectiveForGame(key)
        val updated = AiTranslateConfig.updateEnabledForGame(this, key, !cur.enabled)
        ensureAiTranslatorAttached()
        aiTranslatorOverlay?.reloadConfigAndSync()
        return updated.effectiveForGame(key)
    }

    fun toggleAiOverlayTransparent(): AiTranslateConfig.EffectiveConfig {
        val key = currentAiTranslateGameKey()
        val cur = AiTranslateConfig.load(this).effectiveForGame(key)
        val updated = AiTranslateConfig.updateOverlayTransparent(this, !cur.overlayTransparent)
        ensureAiTranslatorAttached()
        aiTranslatorOverlay?.reloadConfigAndSync()
        return updated.effectiveForGame(key)
    }

    fun toggleAiOverlayLocked(): AiTranslateConfig.EffectiveConfig {
        val key = currentAiTranslateGameKey()
        val cur = AiTranslateConfig.load(this).effectiveForGame(key)
        val updated = AiTranslateConfig.updateOverlayLocked(this, !cur.overlayLocked)
        ensureAiTranslatorAttached()
        aiTranslatorOverlay?.reloadConfigAndSync()
        return updated.effectiveForGame(key)
    }

    @Suppress("DEPRECATION")
    override fun onTrimMemory(level: Int) {
        super.onTrimMemory(level)
        val trimLevel = when {
            level == android.content.ComponentCallbacks2.TRIM_MEMORY_RUNNING_CRITICAL ||
                level >= android.content.ComponentCallbacks2.TRIM_MEMORY_COMPLETE -> 2
            level == android.content.ComponentCallbacks2.TRIM_MEMORY_RUNNING_LOW ||
                level >= android.content.ComponentCallbacks2.TRIM_MEMORY_UI_HIDDEN -> 1
            else -> return
        }
        EushullyBridge.trimMemorySafe(trimLevel)
    }

    override fun onWindowFocusChanged(hasFocus: Boolean) {
        super.onWindowFocusChanged(hasFocus)
        if (hasFocus) {
            if (!isFinishing && !isDestroyed) {
                applyImmersiveFullscreen()
            }
        } else {
            pendingRightClickRelease?.let { mainHandler.removeCallbacks(it) }
            pendingRightClickRelease = null
            releaseAllRuntimeInputs()
        }
    }

    private fun releaseAllRuntimeInputs() {
        if (exitRequested) {
            gamepadView?.releaseAllInputs(notifyNative = false)
            GamepadBridge.clearLocalVirtualInputState()
        } else {
            val gp = gamepadView
            if (gp != null) {
                gp.releaseAllInputs(notifyNative = true)
            } else {
                runCatching { GamepadBridge.nativeClearVirtualInputs() }
            }
        }
    }

    private fun dismissTextEntryAndUnblock(markDestroying: Boolean) {
        val dlgToDismiss: AlertDialog?
        val latchToRelease: CountDownLatch?
        synchronized(textEntryLock) {
            if (markDestroying) destroying = true
            dlgToDismiss = textEntryDialog
            textEntryDialog = null
            latchToRelease = textEntryLatch
            textEntryLatch = null
        }
        if (dlgToDismiss != null) {
            if (Looper.myLooper() == Looper.getMainLooper()) {
                try { if (dlgToDismiss.isShowing) dlgToDismiss.dismiss() } catch (_: Throwable) {}
            } else {
                mainHandler.post {
                    try { if (dlgToDismiss.isShowing) dlgToDismiss.dismiss() } catch (_: Throwable) {}
                }
            }
        }
        latchToRelease?.countDown()
    }

    override fun onDestroy() {
        if (activeInstance?.get() === this) {
            activeInstance = null
        }
        pendingRightClickRelease?.let { mainHandler.removeCallbacks(it) }
        pendingRightClickRelease = null
        runCatching { window?.decorView?.removeCallbacks(fallbackFinishRunnable) }
        unregisterModernBackCallback()
        unregisterControllerDisconnectListener()
        surfaceLayoutListener?.let { listener ->
            runCatching { mSurface?.removeOnLayoutChangeListener(listener) }
        }
        surfaceLayoutListener = null
        GamepadBridge.onEmulatorCommand = null
        GamepadBridge.onCtrlToggleChanged = null
        GamepadBridge.onCursorUpdated = null
        GamepadBridge.invalidateCanvasSizeCache()
        cursorOverlay?.hide()
        cursorOverlay = null
        if (exitRequested) {
            gamepadView?.releaseAllInputs(notifyNative = false)
            GamepadBridge.clearLocalVirtualInputState()
        } else {
            gamepadView?.releaseAllInputs(notifyNative = false)
            runCatching { GamepadBridge.nativeClearVirtualInputs() }
        }
        dismissTextEntryAndUnblock(markDestroying = true)
        try { if (exitConfirmDialog?.isShowing == true) exitConfirmDialog?.dismiss() } catch (_: Throwable) {}
        exitConfirmDialog = null
        try { if (gamepadConfigDialog?.isShowing == true) gamepadConfigDialog?.dismiss() } catch (_: Throwable) {}
        gamepadConfigDialog = null
        floatingOverlay?.detach()
        aiTranslatorOverlay?.destroy()
        aiTranslatorOverlay = null
        debugHud?.detach()
        debugHud = null
        // Synchronously clear runningGameId marker file and flush any queued gamepad profile write before killing :game.
        AppSettings.clearRunningGameIdSync(this)
        GamepadBridge.flushPendingProfileWrites()
        exitRequested = true
        runCatching { EushullyBridge.nativeRequestQuit() }
        if (!mBrokenLibraries) {
            runCatching { SDLActivity.nativeSendQuit() }
        }
        val sdlThread = mSDLThread
        if (sdlThread != null && sdlThread.isAlive) {
            runCatching { sdlThread.join(1200L) }
        }
        if (sdlThread != null && sdlThread.isAlive) {
            Log.w(TAG, "SDL thread still alive after 1200ms timeout; terminating :game process directly")
            Process.killProcess(Process.myPid())
            return
        }
        try {
            // Let SDL finalize teardown now that its native thread has exited.
            super.onDestroy()
        } finally {
            Process.killProcess(Process.myPid())
        }
    }

    @Deprecated("Deprecated in Java")
    override fun onActivityResult(requestCode: Int, resultCode: Int, data: Intent?) {
        if (ErrorReportKit.handleActivityResult(this, requestCode, resultCode, data)) {
            return
        }
        @Suppress("DEPRECATION")
        super.onActivityResult(requestCode, resultCode, data)
    }

    private fun applyImmersiveFullscreen() {
        val win = window ?: return
        if (Build.VERSION.SDK_INT >= 28) {
            val lp = win.attributes
            if (lp.layoutInDisplayCutoutMode != WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES) {
                lp.layoutInDisplayCutoutMode = WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES
                win.attributes = lp
            }
        }
        @Suppress("DEPRECATION")
        val flags = View.SYSTEM_UI_FLAG_FULLSCREEN or
            View.SYSTEM_UI_FLAG_HIDE_NAVIGATION or
            View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY or
            View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN or
            View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION or
            View.SYSTEM_UI_FLAG_LAYOUT_STABLE
        @Suppress("DEPRECATION")
        run {
            win.decorView.systemUiVisibility = flags
            win.addFlags(WindowManager.LayoutParams.FLAG_FULLSCREEN)
            win.clearFlags(WindowManager.LayoutParams.FLAG_FORCE_NOT_FULLSCREEN)
        }
        mFullscreenModeActive = true
    }

    private fun registerModernBackCallback() {
        if (Build.VERSION.SDK_INT >= 33 && backInvokedCallback == null) {
            val cb = OnBackInvokedCallback {
                handleGameBackPressed()
            }
            onBackInvokedDispatcher.registerOnBackInvokedCallback(
                OnBackInvokedDispatcher.PRIORITY_DEFAULT,
                cb
            )
            backInvokedCallback = cb
        }
    }

    private fun unregisterModernBackCallback() {
        if (Build.VERSION.SDK_INT >= 33) {
            val cb = backInvokedCallback as? OnBackInvokedCallback ?: return
            try {
                onBackInvokedDispatcher.unregisterOnBackInvokedCallback(cb)
            } catch (_: Throwable) {
            }
            backInvokedCallback = null
        }
    }

    private fun handleGameBackPressed() {
        if (exitRequested || isFinishing || isDestroyed) {
            return
        }
        if (exitConfirmDialog?.isShowing == true) {
            return
        }
        val now = SystemClock.uptimeMillis()
        if (now - lastBackDispatchMs < 350L) {
            return
        }
        lastBackDispatchMs = now
        showExitConfirmDialog()
    }

    private fun showExitConfirmDialog() {
        if (exitRequested || isFinishing || isDestroyed) return
        if (exitConfirmDialog?.isShowing == true) return

        // Release CTRL fast-forward via the authoritative bridge so gamepad & overlay stay in sync.
        GamepadBridge.setCtrlSkipLatched(false)
        floatingOverlay?.setCtrlLatched(false)
        gamepadView?.setCtrlToggleLatched(false)

        val uiCtx = ContextThemeWrapper(
            AppSettings.wrapThemeContext(this),
            AppSettings.resolveThemeRes(this)
        )
        fun dp(v: Int): Int = UiKit.dpInt(uiCtx, v)

        val dialog = Dialog(this)
        dialog.requestWindowFeature(Window.FEATURE_NO_TITLE)
        exitConfirmDialog = dialog

        val dm = uiCtx.resources.displayMetrics
        val cardWidth = dp(332).coerceAtMost((dm.widthPixels - dp(48)).coerceAtLeast(dp(260)))
        val cardRadius = uiCtx.resources.getDimension(R.dimen.ui_radius_dialog)

        val card = LinearLayout(uiCtx).apply {
            orientation = LinearLayout.VERTICAL
            val padH = dp(24)
            setPadding(padH, dp(22), padH, dp(20))
            elevation = dp(20).toFloat()
            background = GradientDrawable().apply {
                cornerRadius = cardRadius
                setColor(UiKit.surfaceDialogColor(uiCtx))
                setStroke(dp(1), uiCtx.getColor(R.color.ui_outline))
            }
            clipToOutline = true
            isClickable = true
        }

        val titleView = TextView(uiCtx).apply {
            text = uiCtx.getString(R.string.game_exit_title)
            setTextSize(TypedValue.COMPLEX_UNIT_SP, 19f)
            typeface = Typeface.DEFAULT_BOLD
            setTextColor(uiCtx.getColor(R.color.ui_text_primary))
        }
        card.addView(
            titleView,
            LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT,
                ViewGroup.LayoutParams.WRAP_CONTENT
            )
        )

        val messageView = TextView(uiCtx).apply {
            text = uiCtx.getString(R.string.game_exit_message)
            setTextSize(TypedValue.COMPLEX_UNIT_SP, 14.5f)
            setTextColor(uiCtx.getColor(R.color.ui_text_secondary))
            setLineSpacing(dp(3).toFloat(), 1.18f)
        }
        val msgScroll = ScrollView(uiCtx).apply {
            isVerticalScrollBarEnabled = true
            addView(
                messageView,
                FrameLayout.LayoutParams(
                    ViewGroup.LayoutParams.MATCH_PARENT,
                    ViewGroup.LayoutParams.WRAP_CONTENT
                )
            )
        }
        card.addView(
            msgScroll,
            LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT,
                ViewGroup.LayoutParams.WRAP_CONTENT
            ).apply {
                topMargin = dp(12)
            }
        )

        val mediumFont = Typeface.create("sans-serif-medium", Typeface.NORMAL)
        val btnRow = LinearLayout(uiCtx).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.END or Gravity.CENTER_VERTICAL
        }

        val cancelBtn = Button(uiCtx).apply {
            text = uiCtx.getString(R.string.cancel)
            isAllCaps = false
            setTextSize(TypedValue.COMPLEX_UNIT_SP, 14f)
            typeface = mediumFont
            gravity = Gravity.CENTER
            minHeight = dp(42)
            minimumHeight = dp(42)
            elevation = 0f
            stateListAnimator = null
            setPadding(dp(14), dp(8), dp(14), dp(8))
            background = uiCtx.getDrawable(R.drawable.bg_btn_tonal)?.mutate()
            setTextColor(uiCtx.getColor(R.color.ui_text_primary))
            setOnClickListener {
                dialog.dismiss()
            }
        }

        val confirmBtn = Button(uiCtx).apply {
            text = uiCtx.getString(R.string.game_exit_title)
            isAllCaps = false
            setTextSize(TypedValue.COMPLEX_UNIT_SP, 14f)
            typeface = mediumFont
            gravity = Gravity.CENTER
            minHeight = dp(42)
            minimumHeight = dp(42)
            elevation = 0f
            stateListAnimator = null
            setPadding(dp(14), dp(8), dp(14), dp(8))
            background = uiCtx.getDrawable(R.drawable.bg_btn_filled)?.mutate()
            setTextColor(UiKit.onPrimaryColor(uiCtx))
            setOnClickListener {
                if (exitRequested) return@setOnClickListener
                exitRequested = true
                dismissTextEntryAndUnblock(markDestroying = false)
                if (exitConfirmDialog === dialog) {
                    exitConfirmDialog = null
                }
                try {
                    dialog.dismiss()
                } catch (_: Throwable) {
                }
                runCatching { GamepadBridge.nativeClearVirtualInputs() }
                runCatching { EushullyBridge.nativeRequestQuit() }
                runCatching { SDLActivity.nativeSendQuit() }
                val sdlThread = mSDLThread
                if (sdlThread == null || !sdlThread.isAlive) {
                    finish()
                } else {
                    // Let SDLMain exit cleanly while Surface/EGL/Audio are still alive, then finish().
                    window?.decorView?.postDelayed(fallbackFinishRunnable, 2500L)
                }
            }
        }

        btnRow.addView(
            cancelBtn,
            LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f)
        )
        btnRow.addView(
            confirmBtn,
            LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f).apply {
                marginStart = dp(10)
            }
        )
        card.addView(
            btnRow,
            LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT,
                ViewGroup.LayoutParams.WRAP_CONTENT
            ).apply {
                topMargin = dp(22)
            }
        )

        val backdrop = FrameLayout(this).apply {
            setOnClickListener {
                dialog.dismiss()
            }
            addView(
                card,
                FrameLayout.LayoutParams(
                    cardWidth,
                    ViewGroup.LayoutParams.WRAP_CONTENT,
                    Gravity.CENTER
                )
            )
        }

        dialog.setContentView(backdrop)
        dialog.setCancelable(true)
        dialog.setCanceledOnTouchOutside(true)
        dialog.setOnDismissListener {
            if (exitConfirmDialog === dialog) {
                exitConfirmDialog = null
            }
            if (!exitRequested && !isFinishing && !isDestroyed) {
                applyImmersiveFullscreen()
                window.decorView.post {
                    if (!exitRequested && !isFinishing && !isDestroyed) {
                        applyImmersiveFullscreen()
                    }
                }
            }
        }
        dialog.setOnKeyListener { _, keyCode, event ->
            when (keyCode) {
                KeyEvent.KEYCODE_BACK, KeyEvent.KEYCODE_ESCAPE -> {
                    if (event.action == KeyEvent.ACTION_UP && !event.isCanceled) {
                        cancelBtn.performClick()
                    }
                    true
                }
                else -> false
            }
        }

        dialog.window?.apply {
            setBackgroundDrawable(ColorDrawable(Color.TRANSPARENT))
            setLayout(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT)
            setGravity(Gravity.CENTER)
            setDimAmount(0.55f)
            addFlags(WindowManager.LayoutParams.FLAG_DIM_BEHIND)
            addFlags(WindowManager.LayoutParams.FLAG_NOT_FOCUSABLE)
        }

        card.alpha = 0f
        card.scaleX = 0.96f
        card.scaleY = 0.96f

        if (isFinishing || isDestroyed) {
            if (exitConfirmDialog === dialog) {
                exitConfirmDialog = null
            }
            return
        }
        try {
            dialog.show()
        } catch (e: WindowManager.BadTokenException) {
            Log.w(TAG, "Cannot show exit confirm dialog: invalid window token", e)
            if (exitConfirmDialog === dialog) {
                exitConfirmDialog = null
            }
            return
        } catch (e: Exception) {
            Log.w(TAG, "Failed to show exit confirm dialog", e)
            if (exitConfirmDialog === dialog) {
                exitConfirmDialog = null
            }
            return
        }

        dialog.window?.let { dlgWin ->
            @Suppress("DEPRECATION")
            dlgWin.decorView.systemUiVisibility = window.decorView.systemUiVisibility
            dlgWin.clearFlags(WindowManager.LayoutParams.FLAG_NOT_FOCUSABLE)
        }

        card.animate()
            .alpha(1f)
            .scaleX(1f)
            .scaleY(1f)
            .setDuration(140L)
            .setInterpolator(DecelerateInterpolator())
            .start()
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

        val cursor = VirtualCursorOverlayView(this).apply {
            viewportTargetProvider = { mSurface }
        }
        cursorOverlay = cursor
        root.addView(
            cursor,
            FrameLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT)
        )
        mSurface?.let { surf ->
            val listener = View.OnLayoutChangeListener { _, l, t, r, b, oldL, oldT, oldR, oldB ->
                if (r - l != oldR - oldL || b - t != oldB - oldT || l != oldL || t != oldT) {
                    GamepadBridge.invalidateCanvasSizeCache()
                    cursorOverlay?.invalidate()
                }
            }
            surfaceLayoutListener = listener
            surf.addOnLayoutChangeListener(listener)
        }

        val overlay = FloatingModifierOverlay(
            activity = this,
            gameId = gameId,
            onToggleCtrlSkip = { held ->
                GamepadBridge.setCtrlSkipLatched(held)
            },
            onSpeedChanged = { pct ->
                runCatching { EushullyBridge.nativeSetSpeed(pct / 100f) }
            },
            onOpenGamepadConfig = { openGamepadConfigDialog() },
            onRightClick = { triggerOverlayRightClick() },
            onReturnToTitle = { runCatching { EushullyBridge.nativeReturnToTitle() } },
            onExitGame = { showExitConfirmDialog() }
        )
        floatingOverlay = overlay
        overlay.attach(root)

        ensureAiTranslatorAttached()

        val devCfg = DeveloperConfig.load(this)
        if (devCfg.showPerfHud || devCfg.showTouchDebug) {
            val engineLabel = if (devCfg.forceSoftwareRenderer) "OME · SW" else "OME · GLES3"
            debugHud = DeveloperDebugHud(this, engineLabel, devCfg).also { it.attach() }
        }

        GamepadBridge.onCursorUpdated = { cx, cy, cw, ch, vis ->
            cursorOverlay?.updateCanvasPosition(cx, cy, cw, ch, vis)
        }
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
                GamepadBridge.EMU_TOGGLE_CURSOR -> GamepadBridge.toggleGamepadCursor()
            }
        }
        GamepadBridge.onCtrlToggleChanged = { latched ->
            floatingOverlay?.setCtrlLatched(latched)
            gamepadView?.setCtrlToggleLatched(latched)
        }

        reloadGamepadProfile()
    }

    private fun triggerOverlayRightClick() {
        if (exitRequested || isFinishing || isDestroyed) return
        pendingRightClickRelease?.let { mainHandler.removeCallbacks(it) }
        pendingRightClickRelease = null

        val (x, y) = GamepadBridge.getCurrentPointerOrCenter()
        runCatching {
            EushullyBridge.nativeInjectPointerMove(x, y)
            EushullyBridge.nativeInjectMouse(1, true, x, y)
        }
        val release = Runnable {
            pendingRightClickRelease = null
            if (!exitRequested && !isDestroyed) {
                runCatching {
                    EushullyBridge.nativeInjectMouse(1, false, x, y)
                }
            }
        }
        pendingRightClickRelease = release
        mainHandler.postDelayed(release, 65L)
    }

    private fun showTextEntryDialogBlocking(
        title: String,
        prompt: String,
        initial: String,
        maxChars: Int
    ): String? {
        val latch = CountDownLatch(1)
        val done = AtomicBoolean(false)
        val result = AtomicReference<String?>(null)
        synchronized(textEntryLock) {
            if (destroying || exitRequested || isFinishing || isDestroyed) {
                return null
            }
            textEntryLatch = latch
        }

        fun complete(value: String?) {
            if (done.compareAndSet(false, true)) {
                result.set(value)
                synchronized(textEntryLock) {
                    if (textEntryLatch === latch) {
                        textEntryLatch = null
                    }
                }
                latch.countDown()
            }
        }

        val posted = mainHandler.post {
            val aborted = synchronized(textEntryLock) {
                destroying || exitRequested || isFinishing || isDestroyed || textEntryLatch !== latch
            }
            if (aborted) {
                complete(null)
                return@post
            }
            val uiCtx = ContextThemeWrapper(
                AppSettings.wrapThemeContext(this),
                AppSettings.resolveThemeRes(this)
            )
            val desc = GameCatalog.descriptorFor(this, gameId)
            val resolvedTitle = title.trim().ifEmpty {
                GamepadBridge.tr(uiCtx, "输入文本", "テキスト入力", "Enter Text")
            }
            val padH = UiKit.dpInt(uiCtx, 20)
            val padV = UiKit.dpInt(uiCtx, 8)
            val edit = EditText(uiCtx).apply {
                inputType = InputType.TYPE_CLASS_TEXT
                isSingleLine = true
                imeOptions = EditorInfo.IME_ACTION_DONE
                if (maxChars > 0) {
                    filters = arrayOf(InputFilter.LengthFilter(maxChars))
                }
                setText(initial)
                setSelection(text?.length ?: 0)
            }
            val container = FrameLayout(uiCtx).apply {
                setPadding(padH, padV, padH, padV)
                addView(
                    edit,
                    FrameLayout.LayoutParams(
                        ViewGroup.LayoutParams.MATCH_PARENT,
                        ViewGroup.LayoutParams.WRAP_CONTENT
                    )
                )
            }

            val prevDlg = synchronized(textEntryLock) { textEntryDialog }
            try { if (prevDlg?.isShowing == true) prevDlg.dismiss() } catch (_: Throwable) {}
            val builder = AlertDialog.Builder(uiCtx)
                .setTitle(resolvedTitle)
                .setView(container)
                .setPositiveButton(R.string.ok) { _, _ ->
                    complete(edit.text?.toString().orEmpty())
                }
                .setNegativeButton(R.string.cancel) { _, _ ->
                    complete(null)
                }
                .setOnCancelListener {
                    complete(null)
                }
            val cleanPrompt = prompt.trim()
            if (cleanPrompt.isNotEmpty() && !cleanPrompt.equals(resolvedTitle, ignoreCase = true)) {
                builder.setMessage(cleanPrompt)
            }

            val dlg = builder.create()
            edit.setOnEditorActionListener { _, actionId, _ ->
                if (actionId == EditorInfo.IME_ACTION_DONE) {
                    complete(edit.text?.toString().orEmpty())
                    try { dlg.dismiss() } catch (_: Throwable) {}
                    true
                } else {
                    false
                }
            }
            dlg.setOnDismissListener {
                synchronized(textEntryLock) {
                    if (textEntryDialog === dlg) {
                        textEntryDialog = null
                    }
                }
                complete(null)
                if (!exitRequested && !isFinishing && !isDestroyed) {
                    applyImmersiveFullscreen()
                    window.decorView.post {
                        if (!exitRequested && !isFinishing && !isDestroyed) {
                            applyImmersiveFullscreen()
                        }
                    }
                }
            }

            synchronized(textEntryLock) {
                if (destroying || exitRequested || isFinishing || isDestroyed || textEntryLatch !== latch) {
                    complete(null)
                    return@post
                }
                textEntryDialog = dlg
            }
            try {
                dlg.show()
                UiKit.tintAlertDialog(dlg, desc.accentColor)
                dlg.window?.setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_STATE_ALWAYS_VISIBLE)
                edit.requestFocus()
            } catch (e: Throwable) {
                Log.w(TAG, "Failed to show text entry dialog", e)
                synchronized(textEntryLock) {
                    if (textEntryDialog === dlg) {
                        textEntryDialog = null
                    }
                }
                complete(null)
            }
        }
        if (!posted) {
            complete(null)
            return null
        }
        return try {
            latch.await()
            result.get()
        } catch (_: InterruptedException) {
            Thread.currentThread().interrupt()
            null
        }
    }

    private fun reloadGamepadProfile() {
        val prof = GamepadBridge.loadAndSyncToNative(this, gameId)
        currentGamepadProfile = prof
        gamepadView?.setProfile(prof)
    }

    private fun openGamepadConfigDialog() {
        if (isFinishing || isDestroyed) return
        val desc = GameCatalog.descriptorFor(this, gameId)
        val ctx = ContextThemeWrapper(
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
            .create()
        try {
            dlg.show()
            UiKit.tintAlertDialog(dlg, desc.accentColor)
            gamepadConfigDialog = dlg
        } catch (_: WindowManager.BadTokenException) {
        }
    }

    override fun dispatchTouchEvent(ev: MotionEvent?): Boolean {
        debugHud?.observeTouch(ev)
        return super.dispatchTouchEvent(ev)
    }

    override fun dispatchKeyEvent(event: KeyEvent): Boolean {
        if (currentGamepadProfile.physical.enabled &&
            GamepadBridge.isGamepadKeyEvent(event) &&
            GamepadBridge.androidKeyCodeToPadSlot(event.keyCode) != null
        ) {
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

    override fun onKeyDown(keyCode: Int, event: KeyEvent): Boolean {
        if (keyCode == KeyEvent.KEYCODE_BACK &&
            (event.source and InputDevice.SOURCE_MOUSE) != InputDevice.SOURCE_MOUSE &&
            GamepadBridge.androidKeyCodeToPadSlot(keyCode) == null
        ) {
            if (event.repeatCount == 0) {
                backHandledInCurrentGesture = false
            }
            event.startTracking()
            return true
        }
        return super.onKeyDown(keyCode, event)
    }

    override fun onKeyUp(keyCode: Int, event: KeyEvent): Boolean {
        if (keyCode == KeyEvent.KEYCODE_BACK &&
            (event.source and InputDevice.SOURCE_MOUSE) != InputDevice.SOURCE_MOUSE &&
            GamepadBridge.androidKeyCodeToPadSlot(keyCode) == null
        ) {
            if (!event.isCanceled && !backHandledInCurrentGesture) {
                backHandledInCurrentGesture = true
                handleGameBackPressed()
            }
            return true
        }
        return super.onKeyUp(keyCode, event)
    }

    @Deprecated("Deprecated in Java")
    override fun onBackPressed() {
        backHandledInCurrentGesture = true
        handleGameBackPressed()
    }
}
