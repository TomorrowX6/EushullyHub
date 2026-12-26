package io.github.eushullyhub

import android.animation.Animator
import android.animation.AnimatorListenerAdapter
import android.app.AlertDialog
import android.app.Dialog
import android.content.ContentValues
import android.content.Context
import android.content.Intent
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.hardware.input.InputManager
import android.graphics.Color
import android.graphics.Typeface
import android.graphics.drawable.ColorDrawable
import android.graphics.drawable.GradientDrawable
import android.media.MediaScannerConnection
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.os.Environment
import android.os.Handler
import android.os.Looper
import android.os.Process
import android.os.SystemClock
import android.provider.MediaStore
import android.text.InputFilter
import android.text.InputType
import android.util.Log
import android.util.SparseArray
import android.util.TypedValue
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
import java.io.FileOutputStream
import java.lang.ref.WeakReference
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale
import java.util.concurrent.CountDownLatch
import java.util.concurrent.Executors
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
        private const val SDL_DESTROY_WATCHDOG_MS = 1500L
        private const val SDL_BUTTON_RETURNKEY_DEFAULT = 0x00000001
        private const val SDL_BUTTON_ESCAPEKEY_DEFAULT = 0x00000002

        /**
         * Guard the blocking SDLActivity.onDestroy() join. A paused SDL thread can fail to
         * process the quit request, which would otherwise leave the whole :game process alive
         * after its task is dismissed. The watchdog waits for a graceful exit first and kills
         * only this process if the native thread is still stuck after [timeoutMs].
         */
        @JvmStatic
        @JvmOverloads
        @JvmName("armSdlDestroyWatchdog")
        internal fun armSdlDestroyWatchdog(
            sdlThread: Thread?,
            timeoutMs: Long = SDL_DESTROY_WATCHDOG_MS
        ): Thread? {
            if (sdlThread == null || !sdlThread.isAlive) return null
            val watchdog = Thread({
                try {
                    sdlThread.join(timeoutMs.coerceAtLeast(1L))
                } catch (_: InterruptedException) {
                    return@Thread
                }
                if (sdlThread.isAlive) {
                    Log.w(TAG, "SDL thread did not exit during destroy; killing game process")
                    Process.killProcess(Process.myPid())
                }
            }, "GameDestroyWatchdog")
            watchdog.isDaemon = true
            watchdog.start()
            return watchdog
        }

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

        private val screenshotExecutor = Executors.newSingleThreadExecutor { r ->
            Thread(r, "EushullyScreenshot").apply { isDaemon = true }
        }

        private val INVALID_FILENAME_CHARS = Regex("[/\\\\:*?\"<>|\\x00-\\x1F]+")
        private val WHITESPACE_RUN = Regex("\\s+")

        @JvmStatic
        internal fun sanitizeScreenshotGameName(raw: String?): String {
            if (raw.isNullOrBlank()) return "Game"
            val cleaned = raw
                .trim()
                .replace(INVALID_FILENAME_CHARS, "_")
                .replace(WHITESPACE_RUN, "_")
                .replace(Regex("_+"), "_")
                .trim('_', '.')
            if (cleaned.isEmpty()) return "Game"
            return if (cleaned.length > 48) cleaned.substring(0, 48).trimEnd('_', '.') else cleaned
        }

        @JvmStatic
        internal fun buildCleanScreenshotFileName(
            gameName: String?,
            timestampMs: Long = System.currentTimeMillis()
        ): String {
            val safeName = sanitizeScreenshotGameName(gameName)
            val stamp = SimpleDateFormat("yyyyMMdd_HHmmss_SSS", Locale.US).format(Date(timestampMs))
            return "EushullyHub_${safeName}_${stamp}.png"
        }

        @JvmStatic
        internal fun formatCleanScreenshotSavedMessage(
            context: Context,
            displayName: String,
            savedToGallery: Boolean,
            locationLabel: String
        ): String {
            return if (savedToGallery) {
                GamepadBridge.tr(
                    context,
                    "纯净截图已保存至相册 ($locationLabel)：$displayName",
                    "クリーンショットをアルバム ($locationLabel) に保存：$displayName",
                    "Clean screenshot saved to $locationLabel: $displayName"
                )
            } else {
                GamepadBridge.tr(
                    context,
                    "纯净截图已保存至 $locationLabel：$displayName",
                    "クリーンショットを $locationLabel に保存：$displayName",
                    "Clean screenshot saved to $locationLabel: $displayName"
                )
            }
        }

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
    private val highRefreshRate by lazy { HighRefreshRate.WindowController(this) }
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
    @Volatile private var destroying = false
    private var messageboxDone = true
    private var activeMessageBoxDialog: Dialog? = null
    private var exitConfirmDialog: Dialog? = null
    private var pendingRightClickRelease: Runnable? = null
    private var currentGamepadProfile: GamepadProfile = GamepadProfile()
    private var backInvokedCallback: Any? = null
    private var inputDeviceListener: InputManager.InputDeviceListener? = null
    private var surfaceLayoutListener: View.OnLayoutChangeListener? = null
    private var backHandledInCurrentGesture = false
    private var lastBackDispatchMs = 0L
    @Volatile private var exitRequested = false
    private val screenshotInFlight = AtomicBoolean(false)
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
        "ome_movie_ffmpeg",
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
        SDLActivity.nativeSetenv("SDL_VIDEO_ALLOW_SCREENSAVER", if (devCfg.keepScreenOn) "0" else "1")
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

    override fun applyKeepScreenOnCommand(enabled: Boolean) {
        val win = window ?: return
        GameScreenOn.applyFromSettings(this, win)
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        ErrorReportKit.installUncaughtExceptionHandler(this)
        ErrorReportKit.ensureSeenBaselineInitialized(this, offsetMs = -1000L)
        gameId = intent?.getStringExtra(EXTRA_GAME_ID)?.takeIf { it.isNotBlank() } ?: GameCatalog.ID_BG0
        activeInstance = WeakReference(this)
        super.onCreate(savedInstanceState)
        highRefreshRate.apply()
        EushullyBridge.ensureLoaded()
        AudioMixerDialog.applySavedToNative(this, gameId)
        GamepadBridge.invalidateCanvasSizeCache()
        applyImmersiveFullscreen()
        GameScreenOn.applyFromSettings(this, window)
        AppSettings.setRunningGameIdSync(this, gameId)

        attachOverlays()
        registerModernBackCallback()
        registerControllerDisconnectListener()
    }

    override fun onStart() {
        super.onStart()
        highRefreshRate.startListening()
    }

    override fun onAttachedToWindow() {
        super.onAttachedToWindow()
        highRefreshRate.apply()
        GameScreenOn.applyFromSettings(this, window)
    }

    override fun onConfigurationChanged(newConfig: android.content.res.Configuration) {
        super.onConfigurationChanged(newConfig)
        highRefreshRate.apply()
    }

    override fun onStop() {
        highRefreshRate.stopListening()
        super.onStop()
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
        highRefreshRate.apply()
        try {
            val enabled = GameScreenOn.isEnabled(this)
            GameScreenOn.apply(window, enabled)
            window.decorView.post {
                if (!isFinishing && !isDestroyed) {
                    GameScreenOn.apply(window, enabled)
                }
            }
        } catch (_: Throwable) {
        }
        isActivityResumed = true
        AppSettings.invalidateGamePrefCache()
        AudioMixerDialog.applySavedToNative(this, gameId)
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
        AiTranslateConfig.load(this).effectiveForGame(this, currentAiTranslateGameKey())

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
        val cur = AiTranslateConfig.load(this).effectiveForGame(this, key)
        val updated = AiTranslateConfig.updateEnabledForGame(this, key, !cur.enabled)
        ensureAiTranslatorAttached()
        aiTranslatorOverlay?.reloadConfigAndSync()
        return updated.effectiveForGame(this, key)
    }

    fun toggleAiOverlayTransparent(): AiTranslateConfig.EffectiveConfig {
        val key = currentAiTranslateGameKey()
        val cur = AiTranslateConfig.load(this).effectiveForGame(this, key)
        val updated = AiTranslateConfig.updateOverlayTransparent(this, !cur.overlayTransparent)
        ensureAiTranslatorAttached()
        aiTranslatorOverlay?.reloadConfigAndSync()
        return updated.effectiveForGame(this, key)
    }

    fun toggleAiOverlayLocked(): AiTranslateConfig.EffectiveConfig {
        val key = currentAiTranslateGameKey()
        val cur = AiTranslateConfig.load(this).effectiveForGame(this, key)
        val updated = AiTranslateConfig.updateOverlayLocked(this, !cur.overlayLocked)
        ensureAiTranslatorAttached()
        aiTranslatorOverlay?.reloadConfigAndSync()
        return updated.effectiveForGame(this, key)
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
                highRefreshRate.apply()
                val enabled = GameScreenOn.isEnabled(this)
                GameScreenOn.apply(window, enabled)
                applyImmersiveFullscreen()
                window.decorView.post {
                    if (!isFinishing && !isDestroyed) {
                        GameScreenOn.apply(window, enabled)
                    }
                }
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

    private fun finishMessageBoxWait() {
        synchronized(messageboxSelection) {
            messageboxDone = true
            @Suppress("PLATFORM_CLASS_MAPPED_TO_KOTLIN")
            (messageboxSelection as Object).notifyAll()
        }
    }

    override fun messageboxShowMessageBox(
        flags: Int,
        title: String?,
        message: String?,
        buttonFlags: IntArray,
        buttonIds: IntArray,
        buttonTexts: Array<String?>,
        colors: IntArray?
    ): Int {
        if ((buttonFlags.size != buttonIds.size) && (buttonIds.size != buttonTexts.size)) {
            finishMessageBoxWait()
            return -1
        }
        synchronized(messageboxSelection) {
            if (destroying || isFinishing || isDestroyed) {
                messageboxDone = true
                return -1
            }
            messageboxSelection[0] = -1
            messageboxDone = false
        }
        val args = Bundle().apply {
            putInt("flags", flags)
            putString("title", title)
            putString("message", message)
            putIntArray("buttonFlags", buttonFlags)
            putIntArray("buttonIds", buttonIds)
            putStringArray("buttonTexts", buttonTexts)
            putIntArray("colors", colors)
        }
        runOnUiThread {
            try {
                messageboxCreateAndShow(args)
            } catch (t: Throwable) {
                Log.w(TAG, "messageboxCreateAndShow failed", t)
                activeMessageBoxDialog = null
                finishMessageBoxWait()
            }
        }
        synchronized(messageboxSelection) {
            while (!messageboxDone && !destroying && !isFinishing && !isDestroyed) {
                try {
                    @Suppress("PLATFORM_CLASS_MAPPED_TO_KOTLIN")
                    (messageboxSelection as Object).wait()
                } catch (_: InterruptedException) {
                    Thread.currentThread().interrupt()
                    return -1
                }
            }
            return if (destroying || isFinishing || isDestroyed) -1 else messageboxSelection[0]
        }
    }

    override fun messageboxCreateAndShow(args: Bundle) {
        if (destroying || isFinishing || isDestroyed) {
            finishMessageBoxWait()
            return
        }
        activeMessageBoxDialog?.let { prev ->
            if (!isDestroyed && prev.isShowing) {
                try {
                    prev.dismiss()
                } catch (_: Throwable) {
                }
            }
        }
        activeMessageBoxDialog = null

        val uiCtx = AppSettings.wrapDialogContext(this)
        val rawTitle = args.getString("title").orEmpty()
        val rawMessage = args.getString("message").orEmpty()
        val buttonFlags = args.getIntArray("buttonFlags") ?: IntArray(0)
        val buttonIds = args.getIntArray("buttonIds") ?: IntArray(0)
        val buttonTexts = args.getStringArray("buttonTexts") ?: emptyArray()

        val dialog = AlertDialog.Builder(uiCtx).create()
        dialog.setTitle(rawTitle.ifBlank { uiCtx.getString(R.string.app_name) })
        dialog.setCancelable(false)
        dialog.setOnDismissListener {
            if (activeMessageBoxDialog === dialog) {
                activeMessageBoxDialog = null
            }
            finishMessageBoxWait()
        }

        val messageView = TextView(uiCtx).apply {
            gravity = Gravity.CENTER
            text = rawMessage
            val pad = UiKit.dpInt(uiCtx, 16)
            setPadding(pad, pad, pad, pad)
        }
        val mapping = SparseArray<Button>()
        val buttons = LinearLayout(uiCtx).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER
        }
        for (i in buttonTexts.indices) {
            val button = Button(uiCtx)
            val id = buttonIds.getOrElse(i) { i }
            button.text = buttonTexts[i].orEmpty()
            button.setOnClickListener {
                messageboxSelection[0] = id
                try {
                    dialog.dismiss()
                } catch (_: Throwable) {
                    finishMessageBoxWait()
                }
            }
            val bFlag = buttonFlags.getOrElse(i) { 0 }
            if ((bFlag and SDL_BUTTON_RETURNKEY_DEFAULT) != 0) {
                mapping.put(KeyEvent.KEYCODE_ENTER, button)
            }
            if ((bFlag and SDL_BUTTON_ESCAPEKEY_DEFAULT) != 0) {
                mapping.put(KeyEvent.KEYCODE_ESCAPE, button)
            }
            buttons.addView(button)
        }

        val content = LinearLayout(uiCtx).apply {
            orientation = LinearLayout.VERTICAL
            addView(messageView)
            addView(buttons)
        }
        dialog.setView(content)
        dialog.setOnKeyListener { _, keyCode, event ->
            val button = mapping.get(keyCode)
            if (button != null) {
                if (event.action == KeyEvent.ACTION_UP) {
                    button.performClick()
                }
                true
            } else {
                false
            }
        }
        activeMessageBoxDialog = dialog
        try {
            dialog.show()
        } catch (t: Throwable) {
            Log.w(TAG, "Failed to show SDL messagebox", t)
            if (activeMessageBoxDialog === dialog) {
                activeMessageBoxDialog = null
            }
            finishMessageBoxWait()
        }
    }

    internal fun resumeNativeForCleanQuit() {
        try {
            resumeNativeThread()
        } catch (_: Throwable) {
        }
        try {
            SDLActivity.nativeResume()
        } catch (_: Throwable) {
        }
    }

    override fun onDestroy() {
        destroying = true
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
        activeMessageBoxDialog?.let { dlg ->
            if (!isDestroyed && dlg.isShowing) {
                try {
                    dlg.dismiss()
                } catch (_: Throwable) {
                }
            }
        }
        activeMessageBoxDialog = null
        finishMessageBoxWait()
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
        try {
            sendBroadcast(Intent(GameCatalog.ACTION_GAME_PROCESS_EXITED).setPackage(packageName))
        } catch (_: Throwable) {
        }
        exitRequested = true
        val sdlThread = mSDLThread
        if (sdlThread != null && sdlThread.isAlive) {
            // Dismissing the dedicated game task from Recents destroys an already-paused
            // Activity. Request a direct native quit first so games exit cleanly without
            // waiting for the watchdog, then wake SDL before SDLActivity joins the native thread.
            runCatching { EushullyBridge.nativeRequestQuit() }
            resumeNativeForCleanQuit()
            armSdlDestroyWatchdog(sdlThread)
        } else {
            runCatching { EushullyBridge.nativeRequestQuit() }
        }
        try {
            // Let SDL stop and join its native thread before terminating the game process.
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

        val uiCtx = AppSettings.wrapDialogContext(this)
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
            onExitGame = { showExitConfirmDialog() },
            onCaptureScreenshot = { captureCleanScreenshot() },
            onQuickCloseGame = { quickCloseGame() }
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
                GamepadBridge.EMU_SCREENSHOT -> captureCleanScreenshot()
                GamepadBridge.EMU_TOGGLE_ABXY_SWAP -> gamepadView?.toggleAbxySwap()
            }
        }
        GamepadBridge.onCtrlToggleChanged = { latched ->
            floatingOverlay?.setCtrlLatched(latched)
            gamepadView?.setCtrlToggleLatched(latched)
        }

        reloadGamepadProfile()
    }

    private data class SavedScreenshotResult(
        val displayName: String,
        val savedToGallery: Boolean,
        val locationLabel: String,
        val contentUri: Uri? = null
    )

    private fun saveCleanScreenshotBitmap(
        appCtx: Context,
        bmp: Bitmap,
        fileName: String
    ): SavedScreenshotResult? {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q) {
            try {
                val resolver = appCtx.contentResolver
                val values = ContentValues().apply {
                    put(MediaStore.Images.Media.DISPLAY_NAME, fileName)
                    put(MediaStore.Images.Media.MIME_TYPE, "image/png")
                    put(MediaStore.Images.Media.RELATIVE_PATH, Environment.DIRECTORY_PICTURES + "/EushullyHub")
                    put(MediaStore.Images.Media.IS_PENDING, 1)
                }
                val uri = resolver.insert(MediaStore.Images.Media.EXTERNAL_CONTENT_URI, values)
                if (uri != null) {
                    val compressed = try {
                        resolver.openOutputStream(uri)?.use { out ->
                            val ok = bmp.compress(Bitmap.CompressFormat.PNG, 100, out)
                            out.flush()
                            ok
                        } ?: false
                    } catch (_: Throwable) {
                        false
                    }
                    if (compressed) {
                        try {
                            val publish = ContentValues().apply {
                                put(MediaStore.Images.Media.IS_PENDING, 0)
                            }
                            resolver.update(uri, publish, null, null)
                        } catch (_: Throwable) {
                        }
                        return SavedScreenshotResult(
                            displayName = fileName,
                            savedToGallery = true,
                            locationLabel = "Pictures/EushullyHub",
                            contentUri = uri
                        )
                    } else {
                        try {
                            resolver.delete(uri, null, null)
                        } catch (_: Throwable) {
                        }
                    }
                }
            } catch (_: Throwable) {
            }
        }

        try {
            @Suppress("DEPRECATION")
            val publicPictures = Environment.getExternalStoragePublicDirectory(Environment.DIRECTORY_PICTURES)
            if (publicPictures != null) {
                val publicDir = File(publicPictures, "EushullyHub")
                if (publicDir.isDirectory || publicDir.mkdirs()) {
                    val outFile = File(publicDir, fileName)
                    val ok = FileOutputStream(outFile).use { fos ->
                        val c = bmp.compress(Bitmap.CompressFormat.PNG, 100, fos)
                        fos.flush()
                        c
                    }
                    if (ok) {
                        try {
                            MediaScannerConnection.scanFile(
                                appCtx,
                                arrayOf(outFile.absolutePath),
                                arrayOf("image/png"),
                                null
                            )
                        } catch (_: Throwable) {
                        }
                        return SavedScreenshotResult(
                            displayName = outFile.name,
                            savedToGallery = true,
                            locationLabel = "Pictures/EushullyHub",
                            contentUri = null
                        )
                    }
                }
            }
        } catch (_: Throwable) {
        }

        try {
            val fallbackDir = appCtx.getExternalFilesDir(Environment.DIRECTORY_PICTURES)
                ?: File(appCtx.filesDir, "screenshots")
            if (fallbackDir.isDirectory || fallbackDir.mkdirs()) {
                val outFile = File(fallbackDir, fileName)
                val ok = FileOutputStream(outFile).use { fos ->
                    val c = bmp.compress(Bitmap.CompressFormat.PNG, 100, fos)
                    fos.flush()
                    c
                }
                if (ok) {
                    return SavedScreenshotResult(
                        displayName = outFile.name,
                        savedToGallery = false,
                        locationLabel = fallbackDir.name,
                        contentUri = null
                    )
                }
            }
        } catch (_: Throwable) {
        }

        return null
    }

    private fun playScreenshotShutterFlash() {
        if (isFinishing || isDestroyed) return
        val decor = window?.decorView as? ViewGroup ?: return
        val flashView = View(this).apply {
            setBackgroundColor(Color.WHITE)
            alpha = 0.42f
            isClickable = false
            isFocusable = false
            isFocusableInTouchMode = false
            importantForAccessibility = View.IMPORTANT_FOR_ACCESSIBILITY_NO
        }
        decor.addView(
            flashView,
            ViewGroup.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT,
                ViewGroup.LayoutParams.MATCH_PARENT
            )
        )
        flashView.animate()
            .alpha(0f)
            .setDuration(180L)
            .setListener(object : AnimatorListenerAdapter() {
                private var removed = false
                private fun cleanup() {
                    if (removed) return
                    removed = true
                    try {
                        (flashView.parent as? ViewGroup)?.removeView(flashView)
                    } catch (_: Throwable) {
                    }
                }
                override fun onAnimationEnd(animation: Animator) = cleanup()
                override fun onAnimationCancel(animation: Animator) = cleanup()
            })
            .start()
    }

    private fun showScreenshotErrorToast(appCtx: Context) {
        Toast.makeText(
            appCtx,
            GamepadBridge.tr(
                appCtx,
                "纯净截图失败，请重试",
                "スクリーンショットの保存に失敗しました",
                "Clean screenshot failed"
            ),
            Toast.LENGTH_SHORT
        ).show()
    }

    fun captureCleanScreenshot() {
        if (exitRequested || isFinishing || isDestroyed) return
        if (!screenshotInFlight.compareAndSet(false, true)) return
        val appCtx = applicationContext
        val gameName = GameCatalog.descriptorFor(this, gameId).localizedTitle(this)
        val tmpDir = File(cacheDir, "screenshots_tmp").apply { mkdirs() }
        val tmpBmp = File(tmpDir, "shot_${System.currentTimeMillis()}.bmp")
        val requested = try {
            EushullyBridge.ensureLoaded() && EushullyBridge.nativeRequestScreenshot(tmpBmp.absolutePath) == 0
        } catch (_: Throwable) {
            false
        }
        if (!requested) {
            screenshotInFlight.set(false)
            runCatching { tmpBmp.delete() }
            showScreenshotErrorToast(appCtx)
            return
        }
        runCatching { EushullyBridge.nativeRequestRedraw() }
        playScreenshotShutterFlash()

        try {
            screenshotExecutor.execute {
                var saved: SavedScreenshotResult? = null
                try {
                    val deadline = SystemClock.uptimeMillis() + 2000L
                    var pollResult = 0
                    while (SystemClock.uptimeMillis() < deadline && !exitRequested) {
                        pollResult = try {
                            EushullyBridge.nativePollScreenshotResult()
                        } catch (_: Throwable) {
                            -1
                        }
                        if (pollResult != 0) break
                        try {
                            Thread.sleep(15L)
                        } catch (_: InterruptedException) {
                            break
                        }
                    }
                    if (pollResult == 1 && tmpBmp.isFile && tmpBmp.length() > 0L) {
                        val bmp = BitmapFactory.decodeFile(tmpBmp.absolutePath)
                        if (bmp != null) {
                            try {
                                val fileName = buildCleanScreenshotFileName(gameName)
                                saved = saveCleanScreenshotBitmap(appCtx, bmp, fileName)
                            } finally {
                                bmp.recycle()
                            }
                        }
                    }
                } catch (t: Throwable) {
                    Log.w(TAG, "Clean screenshot failed", t)
                } finally {
                    runCatching { if (tmpBmp.exists()) tmpBmp.delete() }
                    screenshotInFlight.set(false)
                    mainHandler.post {
                        val res = saved
                        if (res != null) {
                            Toast.makeText(
                                appCtx,
                                formatCleanScreenshotSavedMessage(
                                    appCtx,
                                    res.displayName,
                                    res.savedToGallery,
                                    res.locationLabel
                                ),
                                Toast.LENGTH_SHORT
                            ).show()
                        } else {
                            showScreenshotErrorToast(appCtx)
                        }
                    }
                }
            }
        } catch (_: Throwable) {
            runCatching { tmpBmp.delete() }
            screenshotInFlight.set(false)
            showScreenshotErrorToast(appCtx)
        }
    }

    fun quickCloseGame() {
        if (exitRequested) return
        exitRequested = true
        GamepadBridge.setCtrlSkipLatched(false)
        floatingOverlay?.setCtrlLatched(false)
        gamepadView?.setCtrlToggleLatched(false)
        releaseAllRuntimeInputs()
        AppSettings.clearRunningGameIdSync(this)
        GamepadBridge.flushPendingProfileWrites()
        try {
            sendBroadcast(Intent(GameCatalog.ACTION_GAME_PROCESS_EXITED).setPackage(packageName))
        } catch (_: Throwable) {
        }
        runCatching { EushullyBridge.nativeRequestQuit() }
        if (!mBrokenLibraries) {
            runCatching { SDLActivity.nativeSendQuit() }
        }
        try {
            finishAndRemoveTask()
        } catch (_: Throwable) {
            try {
                finish()
            } catch (_: Throwable) {
            }
        }
        Process.killProcess(Process.myPid())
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
            val uiCtx = AppSettings.wrapDialogContext(this)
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
        val ctx = AppSettings.wrapDialogContext(this)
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
