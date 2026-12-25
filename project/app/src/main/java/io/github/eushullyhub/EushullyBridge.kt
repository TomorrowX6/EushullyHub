package io.github.eushullyhub

object EushullyBridge {
    @Volatile
    private var loaded = false

    @Synchronized
    fun ensureLoaded(): Boolean {
        if (loaded) return true
        return try {
            System.loadLibrary("SDL2")
            System.loadLibrary("ome_movie_ffmpeg")
            System.loadLibrary("ome_engine")
            System.loadLibrary("eushully_sdl")
            loaded = true
            true
        } catch (_: Throwable) {
            false
        }
    }

    @JvmStatic external fun nativeEngineVersion(): Int
    @JvmStatic external fun nativeProbeGame(gameRoot: String): String?
    @JvmStatic external fun nativeGetCanvasSize(): IntArray
    @JvmStatic external fun nativeSetSpeed(speed: Float)
    @JvmStatic external fun nativeGetSpeed(): Float
    @JvmStatic external fun nativeSetCtrlSkip(held: Boolean)
    @JvmStatic external fun nativeRequestRedraw()
    @JvmStatic external fun nativeTrimMemory(level: Int)
    @JvmStatic external fun nativeReturnToTitle()
    @JvmStatic external fun nativeRequestQuit()
    @JvmStatic external fun nativeInjectKey(win32Vk: Int, pressed: Boolean)
    @JvmStatic external fun nativeInjectMouse(button: Int, pressed: Boolean, x: Int, y: Int)
    @JvmStatic external fun nativeInjectPointerMove(x: Int, y: Int)
    @JvmStatic external fun nativeInjectMouseWheel(delta: Int)
    @JvmStatic external fun nativeInjectJoyButton(button: Int, pressed: Boolean)
    @JvmStatic external fun nativeInjectJoyAxis(axis: Int, value: Float)
    @JvmStatic external fun nativeInjectJoyPov(povHundredthsDeg: Int)
    @JvmStatic external fun nativeCancelTouch()

    const val AUDIO_BUS_MASTER = 0
    const val AUDIO_BUS_BGM = 1
    const val AUDIO_BUS_SE = 2
    const val AUDIO_BUS_VOICE = 3

    @JvmStatic external fun nativeSetUserBusVolume(bus: Int, linearGain: Float)
    @JvmStatic external fun nativeSetUserBusMuted(bus: Int, muted: Boolean)
    @JvmStatic external fun nativeGetUserBusVolume(bus: Int): Float
    @JvmStatic external fun nativeGetUserBusMuted(bus: Int): Boolean
    @JvmStatic external fun nativeRequestScreenshot(path: String): Int
    @JvmStatic external fun nativePollScreenshotResult(): Int

    const val OME_SCAN_RESET = 0
    const val OME_SCAN_FIRST_EXACT = 1
    const val OME_SCAN_NEXT_EXACT = 2
    const val OME_SCAN_NEXT_CHANGED = 3
    const val OME_SCAN_NEXT_UNCHANGED = 4
    const val OME_SCAN_NEXT_INCREASED = 5
    const val OME_SCAN_NEXT_DECREASED = 6
    const val OME_SCAN_REFRESH = 7

    @JvmStatic external fun nativeReadGlobalInt(addr: Int): Long
    @JvmStatic external fun nativeWriteGlobalInt(addr: Int, value: Long): Boolean
    @JvmStatic external fun nativeReadGlobalString(addr: Int): String?
    @JvmStatic external fun nativeReadGlobalIntBatch(addrs: IntArray): LongArray?
    @JvmStatic external fun nativeWriteGlobalIntBatch(addrs: IntArray, values: LongArray): Int
    @JvmStatic external fun nativeQueryItemsJson(
        nameBase: Int, nameStride: Int, nameOffset: Int,
        stockBase: Int, catBase: Int, auxBase: Int, aux2Base: Int,
        minId: Int, maxId: Int
    ): String?
    @JvmStatic external fun nativeGetSavedIntLimit(): Int
    @JvmStatic external fun nativeScanGlobalInts(
        mode: Int, targetValue: Long, maxAddr: Int,
        outAddrs: IntArray?, outVals: LongArray?, maxResults: Int
    ): Int

    @JvmStatic
    fun cancelTouchSafe() {
        try {
            if (ensureLoaded()) {
                nativeCancelTouch()
            }
        } catch (_: Throwable) {
        }
    }

    @JvmStatic
    fun trimMemorySafe(level: Int) {
        try {
            if (loaded) {
                nativeTrimMemory(level)
            }
        } catch (_: Throwable) {
        }
    }

    @JvmStatic
    fun applyAudioMixerSafe(config: AudioMixerConfig) {
        try {
            if (!ensureLoaded()) return
            val c = config.clamped()
            nativeSetUserBusVolume(AUDIO_BUS_MASTER, c.masterPct / 100f)
            nativeSetUserBusMuted(AUDIO_BUS_MASTER, c.isMuted(AudioMixerDialog.MUTE_MASTER))
            nativeSetUserBusVolume(AUDIO_BUS_BGM, c.bgmPct / 100f)
            nativeSetUserBusMuted(AUDIO_BUS_BGM, c.isMuted(AudioMixerDialog.MUTE_BGM))
            nativeSetUserBusVolume(AUDIO_BUS_SE, c.sePct / 100f)
            nativeSetUserBusMuted(AUDIO_BUS_SE, c.isMuted(AudioMixerDialog.MUTE_SE))
            nativeSetUserBusVolume(AUDIO_BUS_VOICE, c.voicePct / 100f)
            nativeSetUserBusMuted(AUDIO_BUS_VOICE, c.isMuted(AudioMixerDialog.MUTE_VOICE))
        } catch (_: Throwable) {
        }
    }

    @JvmStatic
    fun showTextEntryDialog(title: String, prompt: String, initial: String, maxChars: Int): String? {
        return EushullyActivity.showTextEntryDialog(title, prompt, initial, maxChars)
    }
}
