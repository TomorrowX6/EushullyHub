using System.Runtime.InteropServices;

public class FfmpegMovieNativeTests
{
    [Theory]
    [InlineData(true, false, Architecture.X64, "win-x64")]
    [InlineData(true, false, Architecture.Arm64, "win-arm64")]
    [InlineData(false, true, Architecture.X64, "osx-x64")]
    [InlineData(false, true, Architecture.Arm64, "osx-arm64")]
    [InlineData(false, false, Architecture.X64, "linux-x64")]
    [InlineData(false, false, Architecture.Arm64, "linux-arm64")]
    public void ResolverUsesOperatingSystemAndProcessArchitecture(
        bool isWindows,
        bool isMacOS,
        Architecture architecture,
        string expected)
    {
        Assert.Equal(
            expected,
            FfmpegMovieNative.RuntimeIdentifierFor(isWindows, isMacOS, architecture));
    }

    [Fact]
    public void ResolverRejectsUnreservedArchitectures()
    {
        var error = Assert.Throws<PlatformNotSupportedException>(() =>
            FfmpegMovieNative.RuntimeIdentifierFor(false, false, Architecture.Wasm));

        Assert.Contains("Linux/Wasm", error.Message);
    }

    [Theory]
    [InlineData("/data/app/~~abc/io.github.eushullyhub-xyz/base.apk!/lib/arm64-v8a", true)]
    [InlineData("/data/app/io.github.eushullyhub/split_config.arm64_v8a.APK!/lib/arm64-v8a", true)]
    [InlineData("/data/app/io.github.eushullyhub/lib/arm64", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsApkBackedDirectoryDetectsAndroidUnextractedNativeLibs(string? directory, bool expected)
    {
        Assert.Equal(expected, FfmpegMovieNative.IsApkBackedDirectory(directory));
    }

    [Fact]
    public void OwnLibraryDirectoryDoesNotThrow()
    {
        // Under JIT OwnLibrary.Directory is null; under NativeAOT it resolves via dladdr/GetModuleHandleExW
        // without crashing if libdl.so.2 is absent (e.g. Android Bionic uses libdl.so).
        _ = OwnLibrary.Directory;
    }
}
