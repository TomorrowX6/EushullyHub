package io.github.eushullyhub

object EushullyBridge {
    @Volatile
    private var loaded = false

    @Synchronized
    fun ensureLoaded(): Boolean {
        if (loaded) return true
        return try {
            System.loadLibrary("SDL2")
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
    @JvmStatic external fun nativeReadGlobalInt(addr: Int): Long
    @JvmStatic external fun nativeWriteGlobalInt(addr: Int, value: Long): Boolean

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
    fun showTextEntryDialog(title: String, prompt: String, initial: String, maxChars: Int): String? {
        return EushullyActivity.showTextEntryDialog(title, prompt, initial, maxChars)
    }
}
