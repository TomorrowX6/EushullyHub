using Ome.Engine.Hosting;
using Ome.Engine.Model;
using Ome.Engine.Natives;
using Ome.Engine.Sys4;
using Xunit;
using static GraphicsTestSupport;

namespace Ome.Engine.Tests;

public sealed class SwitchStabilityTests
{
    private const long MiB = 1L << 20;
    private const long GiB = 1L << 30;
    private const long SwitchCapacityBytes = 768L * MiB;
    private const long MonoBogusAvailableBytes = 128L * MiB;

    [Fact]
    public void Graphics_ExplicitManagedMemoryCapacity_OverridesMono128MiBFallbackAndPrevents92MiBThrashing()
    {
        var catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build(["ID0.AGF", "BG.AGF"]));
        long bgId = catalog.EnumerateAssets().Single(a => a.Asset.Name == "BG.AGF").PackedId;
        var store = new InMemoryAssetStore(new Dictionary<string, byte[]>
        {
            ["BG.AGF"] = PngWriter.Write(SolidImage(8, 8, 0x102030)),
        });

        var graphics = new Graphics(
            new ResourceMap(catalog, store),
            new FrameClock(),
            new Sys4LogicalCanvas(32, 32),
            managedMemoryCapacityBytes: SwitchCapacityBytes);

        Assert.Equal(SwitchCapacityBytes, graphics.ManagedMemoryCapacityBytes);
        Assert.Equal(SwitchCapacityBytes, graphics.ResolveManagedMemoryCapacityBytes(MonoBogusAvailableBytes));

        graphics.LoadSurface(1, bgId, 0x102030);
        Assert.NotNull(graphics.SurfacePixels(1));
        Assert.Equal(1, graphics.DecodedImageCount);
        Assert.Equal(1, graphics.ColorKeyedImageCount);

        int pressureCalls = 0;
        graphics.SetMemoryPressureHandler(() => pressureCalls++);

        // 92 MiB / 110 MiB / 400 MiB committed would exceed 72% of Mono-NX's bogus 128 MiB fallback,
        // but must NOT trigger compaction or cache thrashing under the 768 MiB Switch capacity.
        Assert.Equal((false, false), graphics.EvaluateMemoryPressure(
            MonoBogusAvailableBytes, 92L * MiB, 0, 0.55, 48L * MiB, 0.72));
        Assert.Equal((false, false), graphics.EvaluateMemoryPressure(
            MonoBogusAvailableBytes, 110L * MiB, 0, 0.55, 48L * MiB, 0.72));
        Assert.Equal((false, false), graphics.EvaluateMemoryPressure(
            MonoBogusAvailableBytes, 400L * MiB, 0, 0.55, 48L * MiB, 0.72));

        Assert.False(graphics.TryCompactIfFragmentedForTesting(
            runtimeAvailableBytes: MonoBogusAvailableBytes,
            committedBytes: 92L * MiB,
            lohFragmentationBytes: 0,
            nowMs: 10_000));
        Assert.Equal(0, pressureCalls);
        Assert.Equal(1, graphics.DecodedImageCount);
        Assert.Equal(1, graphics.ColorKeyedImageCount);
    }

    [Fact]
    public void Graphics_ExplicitManagedMemoryCapacity_TriggersHighCommitCompactionAndBackoffAt72Percent()
    {
        var catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build(["ID0.AGF", "BG.AGF"]));
        long bgId = catalog.EnumerateAssets().Single(a => a.Asset.Name == "BG.AGF").PackedId;
        var store = new InMemoryAssetStore(new Dictionary<string, byte[]>
        {
            ["BG.AGF"] = PngWriter.Write(SolidImage(8, 8, 0x223344)),
        });

        var graphics = new Graphics(
            new ResourceMap(catalog, store),
            new FrameClock(),
            new Sys4LogicalCanvas(32, 32),
            managedMemoryCapacityBytes: SwitchCapacityBytes);

        graphics.LoadSurface(1, bgId, 0x223344);
        Assert.NotNull(graphics.SurfacePixels(1));
        Assert.Equal(1, graphics.ColorKeyedImageCount);

        int pressureCalls = 0;
        graphics.SetMemoryPressureHandler(() => pressureCalls++);

        // 560 MiB >= 72% of 768 MiB (~552.96 MiB) -> high-commit compaction + host cache shedding.
        // Post-compaction commit remains high (560 MiB), so cooldown doubles from 3000 ms to 6000 ms.
        Assert.True(graphics.TryCompactIfFragmentedForTesting(
            runtimeAvailableBytes: MonoBogusAvailableBytes,
            committedBytes: 560L * MiB,
            lohFragmentationBytes: 0,
            nowMs: 10_000,
            afterSample: () => (MonoBogusAvailableBytes, 560L * MiB)));
        Assert.Equal(1, pressureCalls);
        Assert.Equal(0, graphics.ColorKeyedImageCount);
        Assert.Equal(6000, graphics.PressureCompactCooldownMsForTesting);

        // Within the 6000 ms backoff window, another high-commit probe is skipped.
        Assert.False(graphics.TryCompactIfFragmentedForTesting(
            runtimeAvailableBytes: MonoBogusAvailableBytes,
            committedBytes: 560L * MiB,
            lohFragmentationBytes: 0,
            nowMs: 13_500,
            afterSample: () => (MonoBogusAvailableBytes, 560L * MiB)));
        Assert.Equal(1, pressureCalls);

        // Once the 6000 ms cooldown elapses and compaction brings committed memory below 72% of 768 MiB
        // (even though Mono still reports bogus 128 MiB available), cooldown resets back to 3000 ms.
        Assert.True(graphics.TryCompactIfFragmentedForTesting(
            runtimeAvailableBytes: MonoBogusAvailableBytes,
            committedBytes: 560L * MiB,
            lohFragmentationBytes: 0,
            nowMs: 16_001,
            afterSample: () => (MonoBogusAvailableBytes, 200L * MiB)));
        Assert.Equal(2, pressureCalls);
        Assert.Equal(3000, graphics.PressureCompactCooldownMsForTesting);
    }

    [Fact]
    public void Graphics_ExplicitManagedMemoryCapacity_CompactsFragmentationOnlyBetween55And72Percent()
    {
        var graphics = new Graphics(
            resources: null,
            new FrameClock(),
            new Sys4LogicalCanvas(32, 32),
            managedMemoryCapacityBytes: SwitchCapacityBytes);

        int pressureCalls = 0;
        graphics.SetMemoryPressureHandler(() => pressureCalls++);

        // 440 MiB is >= 55% of 768 MiB (~422.4 MiB) and < 72% (~552.96 MiB).
        Assert.Equal((false, false), graphics.EvaluateMemoryPressure(
            MonoBogusAvailableBytes, 440L * MiB, 16L * MiB, 0.55, 48L * MiB, 0.72));
        Assert.Equal((true, false), graphics.EvaluateMemoryPressure(
            MonoBogusAvailableBytes, 440L * MiB, 50L * MiB, 0.55, 48L * MiB, 0.72));

        Assert.True(graphics.TryCompactIfFragmentedForTesting(
            runtimeAvailableBytes: MonoBogusAvailableBytes,
            committedBytes: 440L * MiB,
            lohFragmentationBytes: 50L * MiB,
            nowMs: 20_000,
            afterSample: () => (MonoBogusAvailableBytes, 440L * MiB)));
        Assert.Equal(0, pressureCalls);
        Assert.Equal(3000, graphics.PressureCompactCooldownMsForTesting);
    }

    [Fact]
    public void Graphics_DefaultCapacity_GuardsAgainstMono128MiBHighCommitThrashingWhilePreservingDesktopThresholds()
    {
        var graphics = new Graphics(resources: null, new FrameClock(), new Sys4LogicalCanvas(32, 32));
        Assert.Equal(0, graphics.ManagedMemoryCapacityBytes);

        int pressureCalls = 0;
        graphics.SetMemoryPressureHandler(() => pressureCalls++);

        // Untrusted <= 256 MiB runtime available memory without explicit capacity must never falsely trigger highCommit.
        Assert.Equal((false, false), graphics.EvaluateMemoryPressure(
            MonoBogusAvailableBytes, 96L * MiB, 0, 0.55, 48L * MiB, 0.72));
        Assert.Equal((false, false), graphics.EvaluateMemoryPressure(
            Graphics.UntrustedAvailableMemoryFloorBytes, 200L * MiB, 0, 0.55, 48L * MiB, 0.72));
        Assert.False(graphics.TryCompactIfFragmentedForTesting(
            runtimeAvailableBytes: MonoBogusAvailableBytes,
            committedBytes: 96L * MiB,
            lohFragmentationBytes: 0,
            nowMs: 30_000));
        Assert.Equal(0, pressureCalls);

        // Genuine LOH fragmentation can still compact without falsely elevating to highCommit.
        Assert.Equal((true, false), graphics.EvaluateMemoryPressure(
            MonoBogusAvailableBytes, 96L * MiB, 50L * MiB, 0.55, 48L * MiB, 0.72));

        // Normal desktop/mobile (> 256 MiB available) preserves standard highCommit behavior.
        Assert.Equal((true, true), graphics.EvaluateMemoryPressure(
            4L * GiB, 3L * GiB, 0, 0.55, 48L * MiB, 0.72));
        Assert.Equal((false, false), graphics.EvaluateMemoryPressure(
            0, 100L * MiB, 64L * MiB, 0.55, 48L * MiB, 0.72));
    }

    [Fact]
    public void Graphics_NonPositiveManagedMemoryCapacity_NormalizesToRuntimeAvailable()
    {
        var graphics = new Graphics(
            resources: null,
            new FrameClock(),
            new Sys4LogicalCanvas(32, 32),
            managedMemoryCapacityBytes: -1024);

        Assert.Equal(0, graphics.ManagedMemoryCapacityBytes);
        Assert.Equal(4L * GiB, graphics.ResolveManagedMemoryCapacityBytes(4L * GiB));
    }

    private static RgbaImage SolidImage(int width, int height, int rgb)
    {
        byte r = (byte)((rgb >> 16) & 0xff);
        byte g = (byte)((rgb >> 8) & 0xff);
        byte b = (byte)(rgb & 0xff);
        return Image(width, height, (_, _) => [r, g, b, 255]);
    }

    private sealed class InMemoryAssetStore(Dictionary<string, byte[]> files) : IAssetStore
    {
        public Stream Open(AssetEntry entry) => new MemoryStream(files[entry.Name], writable: false);
        public byte[] ReadAll(AssetEntry entry) => (byte[])files[entry.Name].Clone();
        public (byte[] Bytes, bool Png) ReadImage(AssetEntry entry) => (ReadAll(entry), true);
    }
}
