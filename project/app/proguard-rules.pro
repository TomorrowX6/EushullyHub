# ProGuard / R8 rules for EushullyHub (Android)

# Preserve readable stack traces for ErrorReportKit crash logs.
-keepattributes SourceFile,LineNumberTable

# SDL2 Java bridge classes invoked from libSDL2.so via JNI FindClass/GetMethodID/RegisterNatives.
-keep class org.libsdl.app.** { *; }

# SDL.java probes optional ReLinker via reflection inside a try/catch block.
-dontwarn com.getkeepsafe.relinker.**

# Keep all app classes declaring native (Kotlin external) methods and their exact JNI signatures.
-keepclasseswithmembers,includedescriptorclasses class io.github.eushullyhub.** {
    native <methods>;
}

# JNI callbacks invoked from native/eushully_sdl/src/android_bridge.c via GetStaticMethodID.
-keep class io.github.eushullyhub.EushullyBridge {
    public static java.lang.String showTextEntryDialog(java.lang.String, java.lang.String, java.lang.String, int);
}
-keep class io.github.eushullyhub.EushullyActivity {
    public static java.lang.String showTextEntryDialog(java.lang.String, java.lang.String, java.lang.String, int);
}
-keep class io.github.eushullyhub.EushullyActivity$Companion {
    public java.lang.String showTextEntryDialog(java.lang.String, java.lang.String, java.lang.String, int);
}

# ArchiveExtractor JNI callback interface and concrete implementations invoked from libarchive_jni.so
# via GetObjectClass + GetMethodID on the callback instance.
-keep interface io.github.eushullyhub.ArchiveExtractor$NativeCallback {
    public java.lang.String onEntry(byte[], long);
    public void onProgress(long);
}
-keepclassmembers class * implements io.github.eushullyhub.ArchiveExtractor$NativeCallback {
    public java.lang.String onEntry(byte[], long);
    public void onProgress(long);
}

# AiTranslateBridge JNI callbacks invoked from native/eushully_sdl/src/android_bridge.c via GetStaticMethodID.
-keep class io.github.eushullyhub.AiTranslateBridge {
    native <methods>;
    public static byte[] translateForInject(byte[], boolean);
    public static byte[] beginTranslateForInject(byte[], boolean);
    public static byte[] pollTranslateForInject(byte[]);
    public static void prefetchBatchForInject(byte[], boolean);
}
