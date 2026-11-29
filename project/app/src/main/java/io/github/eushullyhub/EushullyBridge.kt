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
    @JvmStatic external fun nativeSetSpeed(speed: Float)
    @JvmStatic external fun nativeGetSpeed(): Float
    @JvmStatic external fun nativeSetCtrlSkip(held: Boolean)
    @JvmStatic external fun nativeRequestRedraw()
    @JvmStatic external fun nativeReturnToTitle()
    @JvmStatic external fun nativeRequestQuit()
    @JvmStatic external fun nativeInjectKey(win32Vk: Int, pressed: Boolean)
    @JvmStatic external fun nativeInjectMouse(button: Int, pressed: Boolean, x: Int, y: Int)
    @JvmStatic external fun nativeReadGlobalInt(addr: Int): Long
    @JvmStatic external fun nativeWriteGlobalInt(addr: Int, value: Long): Boolean
}
