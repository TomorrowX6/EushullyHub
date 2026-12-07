using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Ome.Engine.Devices;
using Ome.Engine.Hosting;
using Ome.Engine.Moc;
using Ome.Engine.Model;
using Ome.Engine.Natives;
using Ome.Engine.Sys4;
using Ome.Engine.Vm;
using Xunit;

namespace Ome.Engine.Tests;

using Script = Ome.Engine.Model.Script;

/// <summary>
/// Regression tests for Live2D Cubism 3/4 (.MOC3 + .MOTION3.JSON) support, zero-halt graceful fallback,
/// and secondary Amayui 2 (labyrinth / SYS4485 / 4.85S) battle &amp; transition fixes.
/// </summary>
public sealed class Live2DCubism3AndBattleFixesTests
{
    private const int Imm = 0, Float = 1, Str = 2, GlobalInt = 3;
    private static Operand I(long v) => new(Imm, v);
    private static Operand F(float v) => new(Float, unchecked((uint)BitConverter.SingleToInt32Bits(v)));
    private static Operand S(int idx) => new(Str, idx);
    private static Operand G(int addr) => new(GlobalInt, addr);

    // =========================================================================
    // 1. Moc3Reader (Little-Endian V3.00, Big-Endian V4.00, FIXUP, Hierarchy, Deformers)
    // =========================================================================

    [Theory]
    [InlineData((byte)1, false, false)] // V3.00 LE Y-down
    [InlineData((byte)3, true, false)]  // V4.00 BE Y-down
    [InlineData((byte)4, false, true)]  // V4.02 LE reverseYCoordinate=true
    public void Moc3ReaderParsesDeformersHierarchyBindingsFlagsAndProjectsToCanvas(
        byte formatVersion, bool bigEndian, bool reverseY)
    {
        byte[] moc3 = Moc3TestBuilder.BuildSampleModel(formatVersion, bigEndian, reverseY);
        MocModel model = Moc3Reader.Read(moc3, "TEST.MOC3");

        Assert.True(model.IsCubism3);
        Assert.Equal(10, model.Version);
        Assert.Equal(200, model.CanvasWidth);
        Assert.Equal(200, model.CanvasHeight);
        Assert.Equal(100f, model.PixelsPerUnit);
        Assert.Equal(100f, model.OriginX);
        Assert.Equal(100f, model.OriginY);
        Assert.Equal(reverseY, model.ReverseYCoordinate);
        Assert.Equal(2, model.Parts.Count);
        Assert.Equal(-1, model.Parts[0].ParentPartIndex);
        Assert.Equal(0, model.Parts[1].ParentPartIndex);

        var pose = new MocPose(model);
        // Default: ParamX = 0, ParamY = 0.
        pose.Update();
        Assert.Equal(2, pose.Draws.Count);

        // First draw (drawOrder=100): root mesh under RotationDeformer (baseAngle=90, kf.angle=0, scale=1, origin=(0,0)).
        // Point (0.2, 0) rotated +90 deg -> (0, 0.2) -> canvas (100, 100 +/- 20).
        MocMeshDraw rotDraw = pose.Draws[0];
        Assert.Equal("MeshRot", rotDraw.Mesh.Id);
        Assert.False(rotDraw.Culling); // isDoubleSided = true -> Option bit 5 set -> Culling = false
        Assert.Equal(MocBlend.Additive, rotDraw.Mesh.Blend);
        Assert.Equal(100f, rotDraw.Points[0], 3);
        Assert.Equal(reverseY ? 80f : 120f, rotDraw.Points[1], 3);
        // Cubism 3 OpenGL-convention UVs [(0,0), (1,0), (0,1)] must be V-flipped to [(0,1), (1,1), (0,0)] for top-down textures.
        Assert.Equal([0f, 1f, 1f, 1f, 0f, 0f], rotDraw.Mesh.Uvs);

        // Second draw (drawOrder=200): mesh under WarpDeformer (unit square mapped to [0, 0.5] x [0, 0.5]).
        // Point (0.5, 0.5) -> (0.25, 0.25) -> canvas (125, 100 +/- 25).
        MocMeshDraw warpDraw = pose.Draws[1];
        Assert.Equal("MeshWarp", warpDraw.Mesh.Id);
        Assert.True(warpDraw.Culling); // isDoubleSided = false -> Culling = true
        Assert.Equal(MocBlend.Normal, warpDraw.Mesh.Blend);
        Assert.Equal(125f, warpDraw.Points[0], 3);
        Assert.Equal(reverseY ? 75f : 125f, warpDraw.Points[1], 3);

        // Calling Update() repeatedly with changed params must NOT mutate Interpolated/Transformed in place.
        pose.Parameters.Set(0, 1f); // ParamX = 1 (key 1: MeshRot origin shifts x by +0.5 -> canvas x=150)
        pose.Update();
        Assert.Equal(150f, pose.Draws[0].Points[0], 3);

        pose.Parameters.Set(0, 0f);
        pose.Update();
        Assert.Equal(100f, pose.Draws[0].Points[0], 3);

        // Parameter outside Cubism 3 key range [0, 1] clamps instead of hiding the mesh!
        pose.Parameters.Set(0, 2f); // parameter max is 2, keys are [0, 1]
        pose.Update();
        Assert.Equal(2, pose.Draws.Count);
        Assert.Equal(150f, pose.Draws[0].Points[0], 3);

        // Part hierarchy: setting parent part opacity to 0.5 multiplies child part opacity (0.5 * 0.5 = 0.25).
        pose.SetPartOpacity("PartRoot", 0.5f);
        pose.SetPartOpacity("PartChild", 0.5f);
        pose.Update();
        Assert.Equal(0.5f, pose.Draws[0].Opacity, 4);
        Assert.Equal(0.25f, pose.Draws[1].Opacity, 4);
    }

    [Fact]
    public void Moc3ReaderHandlesEmptyArraysPointingToEofAndRejectsCorruptFiles()
    {
        // Minimal valid .MOC3 with zero parts/deformers/meshes where all empty array offsets point to EOF (FIXUP).
        byte[] emptyEofMoc3 = Moc3TestBuilder.BuildEmptyAtEofModel();
        MocModel empty = Moc3Reader.Read(emptyEofMoc3, "EMPTY.MOC3");
        Assert.True(empty.IsCubism3);
        Assert.Empty(empty.Parts);
        Assert.Empty(empty.Parameters);

        // Bad magic -> MocFormatException
        Assert.Throws<MocFormatException>(() => Moc3Reader.Read("NOPE"u8, "BAD.MOC3"));
        // Truncated header / section table -> MocFormatException
        Assert.Throws<MocFormatException>(() => Moc3Reader.Read("MOC3\x03\x00"u8, "TRUNC.MOC3"));
        // Out-of-bounds offset in non-empty array -> MocFormatException
        byte[] corrupt = Moc3TestBuilder.BuildSampleModel(3, false, false);
        BinaryPrimitives.WriteUInt32LittleEndian(corrupt.AsSpan(0x40 + 3 * 4), (uint)corrupt.Length + 64);
        Assert.Throws<MocFormatException>(() => Moc3Reader.Read(corrupt, "OOB.MOC3"));
    }

    // =========================================================================
    // 2. Motion3JsonReader (Linear, Bezier, Stepped, InverseStepped, PartOpacity)
    // =========================================================================

    [Fact]
    public void Motion3JsonReaderDecodesAllSegmentTypesPartOpacityAndFades()
    {
        const string json = """
        {
            "Version": 3,
            "Meta": {
                "Duration": 1.0,
                "Fps": 10.0,
                "FadeInTime": 0.25,
                "FadeOutTime": 0.4,
                "AreBeziersRestricted": false
            },
            "Curves": [
                {
                    "Target": "Parameter",
                    "Id": "ParamLinear",
                    "FadeInTime": 0.1,
                    "FadeOutTime": 0.2,
                    "Segments": [0.0, 0.0, 0, 1.0, 10.0]
                },
                {
                    "Target": "Parameter",
                    "Id": "ParamBezier",
                    "Segments": [0.0, 0.0, 1, 0.2, 0.0, 0.8, 10.0, 1.0, 10.0]
                },
                {
                    "Target": "Parameter",
                    "Id": "ParamStepped",
                    "Segments": [0.0, 1.0, 2, 0.5, 5.0, 3, 1.0, 9.0]
                },
                {
                    "Target": "PartOpacity",
                    "Id": "PartChild",
                    "Segments": [0.0, 1.0, 0, 1.0, 0.0]
                },
                {
                    "Target": "Model",
                    "Id": "Opacity",
                    "Segments": [0.0, 1.0, 0, 1.0, 1.0]
                }
            ]
        }
        """;

        // Include UTF-8 BOM to ensure BOM stripping works cleanly.
        byte[] withBom = [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(json)];
        MtnMotion motion = Motion3JsonReader.Read(withBom, "TEST.MOTION3.JSON");

        Assert.Equal(10f, motion.Fps);
        Assert.Equal(250, motion.FadeInMs);
        Assert.Equal(400, motion.FadeOutMs);
        Assert.Equal(11, motion.MaxFrames); // frames 0..10 inclusive at 10 fps for 1.0s
        Assert.Equal(4, motion.Tracks.Count); // Model target safely ignored

        MtnTrack linear = motion.Tracks[0];
        Assert.Equal(("ParamLinear", MtnTrackKind.Parameter, 100, 200),
                     (linear.Name, linear.Kind, linear.FadeInMs, linear.FadeOutMs));
        Assert.Equal(0f, linear.Values[0], 4);
        Assert.Equal(5f, linear.Values[5], 4);
        Assert.Equal(10f, linear.Values[10], 4);

        MtnTrack bezier = motion.Tracks[1];
        Assert.Equal(0f, bezier.Values[0], 4);
        Assert.Equal(5f, bezier.Values[5], 3); // Symmetric S-curve passes through (0.5, 5.0)
        Assert.True(bezier.Values[2] < 2f);    // Ease-in starts slower than linear
        Assert.True(bezier.Values[8] > 8f);    // Ease-out ends slower than linear
        Assert.Equal(10f, bezier.Values[10], 4);

        MtnTrack stepped = motion.Tracks[2];
        // [0.0, 0.5): Stepped holds 1.0; at t=0.5: 5.0; (0.5, 1.0]: InverseStepped jumps immediately to 9.0
        Assert.Equal(1f, stepped.Values[0], 4);
        Assert.Equal(1f, stepped.Values[4], 4);
        Assert.Equal(5f, stepped.Values[5], 4);
        Assert.Equal(9f, stepped.Values[6], 4);
        Assert.Equal(9f, stepped.Values[10], 4);

        MtnTrack partOp = motion.Tracks[3];
        Assert.Equal(("PartChild", MtnTrackKind.PartOpacity), (partOp.Name, partOp.Kind));
        Assert.Equal(1f, partOp.Values[0], 4);
        Assert.Equal(0.5f, partOp.Values[5], 4);
        Assert.Equal(0f, partOp.Values[10], 4);

        // Verify MocMotionQueue.Update(MocPose, nowMs) drives BOTH Parameters AND PartOpacity!
        MocModel model = Moc3Reader.Read(Moc3TestBuilder.BuildSampleModel(3, false, false));
        var pose = new MocPose(model);
        var queue = new MocMotionQueue();
        queue.Start(new MocMotion(motion) { FadeInMs = 0, FadeOutMs = 0, Loop = false }, 0);
        queue.Update(pose, 0);
        Assert.Equal(1f, pose.GetPartOpacity("PartChild"), 4);
        queue.Update(pose, 500);
        Assert.Equal(0.5f, pose.GetPartOpacity("PartChild"), 3);
        pose.Update();
        Assert.Equal(0.5f, pose.Draws[1].Opacity, 3);
    }

    // =========================================================================
    // 3. End-to-End Labyrinth BTL.BIN Live2D Cubism 3 Sequence + Graceful Fallback
    // =========================================================================

    [Fact]
    public void LabyrinthMoc3AndMotion3SequenceExecutesAndRendersWithZeroHalts()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS4485");
        byte[] moc3Bytes = Moc3TestBuilder.BuildSampleModel(3, false, false);
        byte[] pngBytes = BuildSolidPng(4, 4, 240, 80, 40, 255);
        byte[] motion3Bytes = Encoding.UTF8.GetBytes("""
            {
                "Version": 3,
                "Meta": { "Duration": 1.0, "Fps": 30.0 },
                "Curves": [
                    { "Target": "Parameter", "Id": "ParamX", "Segments": [0.0, 0.0, 0, 1.0, 1.0] },
                    { "Target": "PartOpacity", "Id": "PartChild", "Segments": [0.0, 1.0, 0, 1.0, 0.5] }
                ]
            }
            """);

        string[] files = ["SLIME.MOC3", "SLIME_00.PNG", "SLIME_ATK.MOTION3.JSON"];
        Sys4AssetCatalog catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build(files, "S4IC485 ", "LabyrinthBtl"));
        var store = new InMemoryAssetStore(new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["SLIME.MOC3"] = moc3Bytes,
            ["SLIME_00.PNG"] = pngBytes,
            ["SLIME_ATK.MOTION3.JSON"] = motion3Bytes,
        });
        var resMap = new ResourceMap(catalog, store);
        long idMoc3 = catalog.ResolveName("SLIME.MOC3")!.PackedId;
        long idPng = catalog.ResolveName("SLIME_00.PNG")!.PackedId;
        long idMotion = catalog.ResolveName("SLIME_ATK.MOTION3.JSON")!.PackedId;

        var clock = new FrameClock();
        var canvas = new Sys4LogicalCanvas(200, 200);
        var graphics = new Graphics(resMap, clock, canvas);
        var host = new RecordingWaits();

        // Exact BTL.BIN sequence: 0x341 load model -> 0x345 load texture -> 0x352 fade override -> 0x34e load motion -> 0x344 attach
        Script script = ScriptAssembler.Assemble(table, "BTL_L2D",
        [
            (0x341, [I(idMoc3), I(0)]),
            (0x345, [I(idPng), I(0), I(0)]),
            (0x352, [I(0), I(0), I(0)]),
            (0x352, [I(0), I(1), I(200)]),
            (0x34e, [I(idMotion), I(0), I(0), I(1)]),
            (0x344, [I(50), I(0)]),
            (0x002, []),
        ], []);

        var vm = new VirtualMachine(script, table, host, graphics: graphics, build: EngineBuilds.Age485S);
        vm.Run();

        Assert.Equal("exit", vm.HaltReason);
        Assert.Empty(host.Diagnostics);
        GfxState.Live2DSlot slot = Assert.IsType<GfxState.Live2DSlot>(vm.Gfx.TryGetLive2DSlot(0));
        Assert.NotNull(slot.Model);
        Assert.True(slot.Model!.IsCubism3);
        Assert.NotNull(slot.Pose);

        // Lower frame and draw through ReferenceRenderer!
        FrameDescription frame = graphics.LowerFrame(500);
        Assert.Equal(2, frame.Items.Count);
        var renderer = new ReferenceRenderer(canvas);
        renderer.Draw(frame);
        bool hasColoredPixel = false;
        for (int i = 0; i < renderer.Pixels.Length; i += 4)
        {
            if (renderer.Pixels[i] > 100 && renderer.Pixels[i + 3] == 255)
            {
                hasColoredPixel = true;
                break;
            }
        }
        Assert.True(hasColoredPixel);
    }

    [Fact]
    public void CorruptMoc3AndCorruptMotion3DegradeGracefullyWithoutHaltingWhileCorruptMoc2StillFails()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS4485");
        string[] files = ["BAD.MOC3", "BAD.MOC", "TEX.PNG", "BAD.MOTION3.JSON"];
        Sys4AssetCatalog catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build(files, "S4IC485 ", "FallbackTest"));
        var store = new InMemoryAssetStore(new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["BAD.MOC3"] = "MOC3\x03\x00CORRUPT_TRUNCATED"u8.ToArray(),
            ["BAD.MOC"] = "moc\x0aCORRUPT_TRUNCATED"u8.ToArray(),
            ["TEX.PNG"] = BuildSolidPng(2, 2, 255, 255, 255, 255),
            ["BAD.MOTION3.JSON"] = "{ not valid json !!!"u8.ToArray(),
        });
        var resMap = new ResourceMap(catalog, store);
        long idBadMoc3 = catalog.ResolveName("BAD.MOC3")!.PackedId;
        long idBadMoc2 = catalog.ResolveName("BAD.MOC")!.PackedId;
        long idTex = catalog.ResolveName("TEX.PNG")!.PackedId;
        long idBadJson = catalog.ResolveName("BAD.MOTION3.JSON")!.PackedId;

        var logs = new List<string>();
        var graphics = new Graphics(resMap, new FrameClock(), new Sys4LogicalCanvas(64, 64), print: logs.Add);
        var host = new RecordingWaits();

        // Corrupt .MOC3 -> placeholder slot (Model == null) -> 0x345, 0x352, 0x34e (corrupt JSON), 0x344 all succeed!
        Script moc3Script = ScriptAssembler.Assemble(table, "BAD_MOC3",
        [
            (0x341, [I(idBadMoc3), I(0)]),
            (0x345, [I(idTex), I(0), I(0)]),
            (0x352, [I(0), I(0), I(0)]),
            (0x34e, [I(idBadJson), I(0), I(0), I(1)]),
            (0x344, [I(99), I(0)]),
            (0x002, []),
        ], []);

        var vm = new VirtualMachine(moc3Script, table, host, graphics: graphics, build: EngineBuilds.Age485S);
        vm.Run();

        Assert.Equal("exit", vm.HaltReason);
        Assert.Empty(host.Diagnostics);
        GfxState.Live2DSlot placeholder = Assert.IsType<GfxState.Live2DSlot>(vm.Gfx.TryGetLive2DSlot(0));
        Assert.Null(placeholder.Model);
        Assert.Null(placeholder.Pose);
        Assert.True(vm.Gfx.SetLive2DTextureColor(0, 1f, 1f, 1f));
        Assert.True(vm.Gfx.SetLive2DPartOpacity(0, "Part0", 0.5f));
        Assert.True(vm.Gfx.StopLive2DMotions(0));
        Assert.Contains(logs, m => m.Contains("Live2D model read failed BAD.MOC3"));
        Assert.Contains(logs, m => m.Contains("Live2D motion JSON parse failed BAD.MOTION3.JSON"));

        // Corrupt Cubism 2 .MOC must STILL fail 0x341 with native's error box (preserving existing Cubism 2 contract!).
        var graphics2 = new Graphics(resMap, new FrameClock(), new Sys4LogicalCanvas(64, 64));
        var host2 = new RecordingWaits();
        Script moc2Script = ScriptAssembler.Assemble(table, "BAD_MOC2",
        [
            (0x341, [I(idBadMoc2), I(0)]),
            (0x002, []),
        ], []);
        var vm2 = new VirtualMachine(moc2Script, table, host2, graphics: graphics2, build: EngineBuilds.Age485S);
        vm2.Run();
        Assert.StartsWith("script-error: ", vm2.HaltReason);
        Assert.Contains("BAD.MOC", vm2.HaltReason);
    }

    // =========================================================================
    // 4. Secondary Labyrinth Fixes: 0x396/0x398, 0x216/0x208 on D2D Slots, 0x224 & SurfaceTransitions
    // =========================================================================

    [Fact]
    public void OpD2DSetScaleAndTranslationUpdateCurrentTransformsAndMarkRetainedMutation()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS4485");
        var graphics = new Graphics(null, new FrameClock(), new Sys4LogicalCanvas(128, 128));
        graphics.State.ConsumePresentationReasons(0); // drain initial dirty flag

        Script script = ScriptAssembler.Assemble(table, "D2D_XFORM",
        [
            (0x384, [I(0), I(255), I(0x00ff00)]),
            (0x390, [I(700), I(0), F(20f), F(20f), F(8f), F(8f), F(0f)]),
            (0x396, [I(700), F(10f), F(15f), F(150f), F(200f)]), // d2d-set-scale
            (0x398, [I(700), F(35f), F(-12f)]),                  // d2d-set-translation
            (0x002, []),
        ], []);

        var vm = new VirtualMachine(script, table, new RecordingWaits(), graphics: graphics, build: EngineBuilds.Age485S);
        vm.Run();

        Assert.Equal("exit", vm.HaltReason);
        GfxState.GfxObject obj = Assert.IsType<GfxState.GfxObject>(vm.Gfx.TryGet(700));
        Assert.True(obj.TransformMarked);
        Assert.Equal((10.0, 15.0, 0.0), obj.V18);
        Assert.Equal((1.5, 2.0, 1.0), obj.ScaleCurrent);
        Assert.Equal((35.0, -12.0, 0.0), obj.TranslationCurrent);
        Assert.True((vm.Gfx.ConsumePresentationReasons(0) & GfxPresentationReason.RetainedMutation) != 0);
    }

    [Fact]
    public void OpQueryGfxFieldAndGetTextureSizeAcceptD2DSurfacePoolSlotsWithoutHaltingOrWarning()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS4485");
        var graphics = new Graphics(null, new FrameClock(), new Sys4LogicalCanvas(128, 128));
        var host = new RecordingWaits();

        Script script = ScriptAssembler.Assemble(table, "D2D_QUERIES",
        [
            (0x384, [I(0), I(255), I(0x336699)]),
            (0x390, [I(800), I(0), F(40f), F(40f), F(12f), F(8f), F(0f)]), // binds D2D pool slot [2048..2143]
            (0x215, [G(10), I(800)]),                                       // G[10] = D2D surface slot
            (0x216, [G(11), G(10)]),                                        // query-gfx-field(D2D slot) -> -1 (no halt!)
            (0x208, [G(10), G(12), G(13)]),                                 // get-texture-size(D2D slot) -> actual w, h (no warning!)
            (0x002, []),
        ], []);

        var vm = new VirtualMachine(script, table, host, graphics: graphics, build: EngineBuilds.Age485S);
        vm.Run();

        Assert.Equal("exit", vm.HaltReason);
        Assert.Empty(host.Warnings);
        Assert.InRange(vm.Globals[10], VirtualMachine.D2DSurfacePoolStart,
                       VirtualMachine.D2DSurfacePoolStart + VirtualMachine.D2DSurfacePoolCount - 1);
        Assert.Equal(-1, vm.Globals[11]);
        var expectedSize = graphics.SurfaceSize((int)vm.Globals[10]);
        Assert.True(expectedSize.Width > 0 && expectedSize.Height > 0);
        Assert.Equal(expectedSize.Width, vm.Globals[12]);
        Assert.Equal(expectedSize.Height, vm.Globals[13]);
    }

    [Fact]
    public void OpClearGfxCommandQueueAndObjectTeardownCleanSurfaceTransitions()
    {
        var gfx = new GfxState();
        gfx.QueueSurfaceAlphaTransition(100, 2, 3, 1, 4, 1, 0, 500);
        gfx.QueueSurfaceAlphaTransition(200, 3, 3, 1, 4, 1, 0, 500);
        Assert.Equal(2, gfx.SnapshotForegroundTransitions(0).Count);

        // Release removes SurfaceTransition by CommandKey.
        gfx.Release(100);
        Assert.Single(gfx.SnapshotForegroundTransitions(0));
        Assert.Equal(200, gfx.SnapshotForegroundTransitions(0)[0].CommandKey);

        // EraseRange removes SurfaceTransition by CommandKey range.
        gfx.QueueSurfaceAlphaTransition(201, 4, 3, 1, 4, 1, 0, 500);
        gfx.EraseRange(200, 2);
        Assert.Empty(gfx.SnapshotForegroundTransitions(0));

        // ClearRetainedObjects clears SurfaceTransitions too.
        gfx.QueueSurfaceAlphaTransition(300, 5, 3, 1, 4, 1, 0, 500);
        gfx.ClearRetainedObjects();
        Assert.Empty(gfx.SnapshotForegroundTransitions(0));

        // Op 0x224 (clear-gfx-command-queue) clears all four queued transition maps.
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS4485");
        Script script = ScriptAssembler.Assemble(table, "CLEAR_Q", [(0x224, []), (0x002, [])], []);
        var vm = new VirtualMachine(script, table, new RecordingWaits(), build: EngineBuilds.Age485S);
        vm.Gfx.QueueSurfaceAlphaTransition(100, 2, 3, 1, 4, 1, 0, 500);
        vm.Gfx.QueuePatternedSurfaceTransition(101, 2, 3, 1, 4, 1, 8, 16, 0, 500);
        vm.Gfx.QueueRadialBlurRangeTransition(102, 14, 70_010, 23, 100, 512, 204, 0, 512, 204, 0, 500);
        vm.Gfx.QueueDirectionalBlurRangeTransition(103, 14, 70_010, 23, 10, 0, 20, 90, 0, 500);

        vm.Run();
        Assert.Equal("exit", vm.HaltReason);
        Assert.Empty(vm.Gfx.SnapshotForegroundTransitions(0));
        Assert.Empty(vm.Gfx.SnapshotPatternedSurfaceTransitions(0));
        Assert.Empty(vm.Gfx.SnapshotRadialBlurRangeTransitions(0));
        Assert.Empty(vm.Gfx.SnapshotDirectionalBlurRangeTransitions(0));
    }

    // =========================================================================
    // Helpers: Synthetic .MOC3 Builder, Minimal PNG Encoder, In-Memory Store
    // =========================================================================

    private sealed class InMemoryAssetStore(Dictionary<string, byte[]> files) : IAssetStore
    {
        public byte[] ReadAll(AssetEntry entry) => files[entry.Name];
        public Stream Open(AssetEntry entry) => new MemoryStream(files[entry.Name], writable: false);
        public (byte[] Bytes, bool Png) ReadImage(AssetEntry entry)
            => (files[entry.Name], entry.Name.EndsWith(".PNG", StringComparison.OrdinalIgnoreCase));
    }

    private static byte[] BuildSolidPng(int w, int h, byte r, byte g, byte b, byte a)
    {
        using var ms = new MemoryStream();
        ms.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0d, 0x0a, 0x1a, 0x0a]);
        void WriteChunk(string type, byte[] payload)
        {
            Span<byte> buf = stackalloc byte[4];
            BinaryPrimitives.WriteInt32BigEndian(buf, payload.Length);
            ms.Write(buf);
            byte[] typeBytes = Encoding.ASCII.GetBytes(type);
            ms.Write(typeBytes);
            ms.Write(payload);
            uint crc = 0xffffffffu;
            foreach (byte x in typeBytes) { crc ^= x; for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xedb88320u : crc >> 1; }
            foreach (byte x in payload) { crc ^= x; for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xedb88320u : crc >> 1; }
            BinaryPrimitives.WriteUInt32BigEndian(buf, crc ^ 0xffffffffu);
            ms.Write(buf);
        }
        byte[] ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0, 4), w);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4, 4), h);
        ihdr[8] = 8; ihdr[9] = 6;
        WriteChunk("IHDR", ihdr);
        byte[] raw = new byte[h * (1 + w * 4)];
        for (int y = 0; y < h; y++)
        {
            int row = y * (1 + w * 4);
            raw[row] = 0;
            for (int x = 0; x < w; x++)
            {
                raw[row + 1 + x * 4] = r;
                raw[row + 2 + x * 4] = g;
                raw[row + 3 + x * 4] = b;
                raw[row + 4 + x * 4] = a;
            }
        }
        using var idat = new MemoryStream();
        using (var zlib = new ZLibStream(idat, CompressionLevel.Fastest, leaveOpen: true))
            zlib.Write(raw, 0, raw.Length);
        WriteChunk("IDAT", idat.ToArray());
        WriteChunk("IEND", []);
        return ms.ToArray();
    }

    private static class Moc3TestBuilder
    {
        public static byte[] BuildEmptyAtEofModel()
        {
            var buf = new List<byte>();
            void PadTo(int len) { while (buf.Count < len) buf.Add(0); }
            buf.AddRange("MOC3"u8.ToArray());
            buf.Add(3); // V4.00
            buf.Add(0); // LE
            PadTo(0x40 + 80 * 4);

            uint countOff = (uint)buf.Count;
            PadTo(buf.Count + 128); // all 23 counts = 0
            uint canvasOff = (uint)buf.Count;
            WriteF32(buf, 100f, false);
            WriteF32(buf, 50f, false);
            WriteF32(buf, 50f, false);
            WriteF32(buf, 100f, false);
            WriteF32(buf, 100f, false);
            buf.Add(0);
            PadTo((int)canvasOff + 64);

            uint eof = (uint)buf.Count;
            byte[] arr = buf.ToArray();
            BinaryPrimitives.WriteUInt32LittleEndian(arr.AsSpan(0x40), countOff);
            BinaryPrimitives.WriteUInt32LittleEndian(arr.AsSpan(0x44), canvasOff);
            for (int i = 2; i < 80; i++)
                BinaryPrimitives.WriteUInt32LittleEndian(arr.AsSpan(0x40 + i * 4), eof);
            return arr;
        }

        // Builds a complete synthetic .MOC3 containing:
        // - 2 Parts: PartRoot (parent=-1), PartChild (parent=0)
        // - 1 Parameter: ParamX (min=-1, max=2, def=0), 1 ParamBinding with keys [0, 1]
        // - 2 Deformers:
        //   - Deformer 0 (Rotation, spec 0, part 0, parentDef=-1): baseAngle=90, 2 keyforms on ParamX [0,1]:
        //     kf0: origin=(0,0), angle=0, scale=1; kf1: origin=(0.5,0), angle=0, scale=1
        //   - Deformer 1 (Warp, spec 0, part 1, parentDef=-1): 1x1 grid (4 verts) mapping [0,1]^2 -> [0,0.5]^2
        // - 2 ArtMeshes:
        //   - Mesh 0 ("MeshRot", part 0, parentDef=0, doubleSided+Additive, drawOrder=100): triangle [(0.2,0),(0.4,0),(0.2,0.2)]
        //   - Mesh 1 ("MeshWarp", part 1, parentDef=1, singleSided+Normal, drawOrder=200): triangle [(0.5,0.5),(0.9,0.5),(0.5,0.9)]
        public static byte[] BuildSampleModel(byte formatVersion, bool bigEndian, bool reverseY)
        {
            var buf = new List<byte>();
            var offs = new uint[80];
            void PadTo(int len) { while (buf.Count < len) buf.Add(0); }
            uint AllocU32(uint[] values) { uint o = (uint)buf.Count; foreach (uint v in values) WriteU32(buf, v, bigEndian); return o; }
            uint AllocI32(int[] values) { uint o = (uint)buf.Count; foreach (int v in values) WriteI32(buf, v, bigEndian); return o; }
            uint AllocF32(float[] values) { uint o = (uint)buf.Count; foreach (float v in values) WriteF32(buf, v, bigEndian); return o; }
            uint AllocI16(short[] values) { uint o = (uint)buf.Count; foreach (short v in values) WriteI16(buf, v, bigEndian); return o; }
            uint AllocU8(byte[] values) { uint o = (uint)buf.Count; buf.AddRange(values); PadTo((buf.Count + 3) & ~3); return o; }
            uint AllocIds(string[] ids)
            {
                uint o = (uint)buf.Count;
                foreach (string id in ids)
                {
                    byte[] slot = new byte[64];
                    Encoding.UTF8.GetBytes(id, slot);
                    buf.AddRange(slot);
                }
                return o;
            }

            // Header (64B) + SectionOffsetTable (80 u32s)
            buf.AddRange("MOC3"u8.ToArray());
            buf.Add(formatVersion);
            buf.Add(bigEndian ? (byte)1 : (byte)0);
            PadTo(0x40 + 80 * 4);

            // KeyformPositions:
            // [0..7]   Warp kf0: 4 vertices (2x2 grid) -> (0,0), (0.5,0), (0,0.5), (0.5,0.5)
            // [8..13]  MeshRot kf0: 3 vertices -> (0.2,0), (0.4,0), (0.2,0.2)
            // [14..19] MeshWarp kf0: 3 vertices -> (0.5,0.5), (0.9,0.5), (0.5,0.9)
            float[] kfPos = [
                0f, 0f,  0.5f, 0f,  0f, 0.5f,  0.5f, 0.5f,
                0.2f, 0f,  0.4f, 0f,  0.2f, 0.2f,
                0.5f, 0.5f,  0.9f, 0.5f,  0.5f, 0.9f,
            ];
            float[] uvs = [
                0f, 0f, 1f, 0f, 0f, 1f,
                0f, 0f, 1f, 0f, 0f, 1f,
            ];
            short[] posIndices = [0, 1, 2, 0, 1, 2];

            // CountInfoTable (23 u32s)
            offs[0] = AllocU32([
                2,  // parts
                2,  // deformers
                1,  // warpDeformers
                1,  // rotationDeformers
                2,  // artMeshes
                1,  // parameters
                0,  // partKeyforms
                1,  // warpDeformerKeyforms
                2,  // rotationDeformerKeyforms
                2,  // artMeshKeyforms
                (uint)kfPos.Length,      // keyformPositions
                1,  // parameterBindingIndices
                1,  // keyformBindings
                1,  // parameterBindings
                2,  // keys
                (uint)uvs.Length,        // uvs
                (uint)posIndices.Length, // positionIndices
                0, 0, 0, 0, 0, 0,
            ]);

            // CanvasInfo
            offs[1] = (uint)buf.Count;
            WriteF32(buf, 100f, bigEndian);
            WriteF32(buf, 100f, bigEndian);
            WriteF32(buf, 100f, bigEndian);
            WriteF32(buf, 200f, bigEndian);
            WriteF32(buf, 200f, bigEndian);
            buf.Add(reverseY ? (byte)1 : (byte)0);
            PadTo((int)offs[1] + 64);

            // Parts (offs 2..9)
            offs[2] = 0;
            offs[3] = AllocIds(["PartRoot", "PartChild"]);
            offs[4] = AllocI32([-1, -1]);
            offs[5] = AllocI32([0, 0]);
            offs[6] = AllocI32([0, 0]);
            offs[7] = AllocU32([1, 1]);
            offs[8] = AllocU32([1, 1]);
            offs[9] = AllocI32([-1, 0]);

            // Deformers (offs 10..18)
            offs[10] = 0;
            offs[11] = AllocIds(["RotDef", "WarpDef"]);
            offs[12] = AllocI32([0, -1]);
            offs[13] = AllocU32([1, 1]);
            offs[14] = AllocU32([1, 1]);
            offs[15] = AllocI32([0, 1]);
            offs[16] = AllocI32([-1, -1]);
            offs[17] = AllocU32([1, 0]); // 0=Rot, 1=Warp
            offs[18] = AllocI32([0, 0]);

            // WarpDeformers (offs 19..24)
            offs[19] = AllocI32([-1]);
            offs[20] = AllocI32([0]);
            offs[21] = AllocI32([1]);
            offs[22] = AllocI32([4]);
            offs[23] = AllocU32([1]);
            offs[24] = AllocU32([1]);

            // RotationDeformers (offs 25..28)
            offs[25] = AllocI32([0]);
            offs[26] = AllocI32([0]);
            offs[27] = AllocI32([2]);
            offs[28] = AllocF32([90f]);

            // ArtMeshes (offs 29..48)
            offs[29] = offs[30] = offs[31] = offs[32] = 0;
            offs[33] = AllocIds(["MeshRot", "MeshWarp"]);
            offs[34] = AllocI32([-1, -1]);
            offs[35] = AllocI32([0, 1]);
            offs[36] = AllocI32([1, 1]);
            offs[37] = AllocU32([1, 1]);
            offs[38] = AllocU32([1, 1]);
            offs[39] = AllocI32([0, 1]);
            offs[40] = AllocI32([0, 1]);
            offs[41] = AllocU32([0, 0]);
            offs[42] = AllocU8([(byte)(1 | 4), 0]); // MeshRot: Additive + DoubleSided; MeshWarp: Normal + SingleSided
            offs[43] = AllocI32([3, 3]);
            offs[44] = AllocI32([0, 6]);
            offs[45] = AllocI32([0, 3]);
            offs[46] = AllocI32([3, 3]);
            offs[47] = AllocI32([0, 0]);
            offs[48] = AllocI32([0, 0]);

            // Parameters (offs 49..57)
            offs[49] = 0;
            offs[50] = AllocIds(["ParamX"]);
            offs[51] = AllocF32([2f]);
            offs[52] = AllocF32([-1f]);
            offs[53] = AllocF32([0f]);
            offs[54] = AllocU32([0]);
            offs[55] = AllocU32([1]);
            offs[56] = AllocI32([0]);
            offs[57] = AllocI32([1]);

            // PartKeyforms (off 58) - empty
            // WarpKeyforms (offs 59..60)
            offs[59] = AllocF32([1f]);
            offs[60] = AllocI32([0]);

            // RotationKeyforms (offs 61..67)
            offs[61] = AllocF32([1f, 1f]);
            offs[62] = AllocF32([0f, 0f]);
            offs[63] = AllocF32([0f, 0.5f]);
            offs[64] = AllocF32([0f, 0f]);
            offs[65] = AllocF32([1f, 1f]);
            offs[66] = AllocU32([0, 0]);
            offs[67] = AllocU32([0, 0]);

            // ArtMeshKeyforms (offs 68..70)
            offs[68] = AllocF32([1f, 1f]);
            offs[69] = AllocF32([100f, 200f]);
            offs[70] = AllocI32([8, 14]);

            // Flat arrays (offs 71..79)
            offs[71] = AllocF32(kfPos);
            offs[72] = AllocI32([0]);
            offs[73] = AllocI32([0]);
            offs[74] = AllocI32([1]);
            offs[75] = AllocI32([0]);
            offs[76] = AllocI32([2]);
            offs[77] = AllocF32([0f, 1f]);
            offs[78] = AllocF32(uvs);
            offs[79] = AllocI16(posIndices);

            // Empty PartKeyforms offset points to EOF (FIXUP)
            offs[58] = (uint)buf.Count;

            byte[] arr = buf.ToArray();
            for (int i = 0; i < 80; i++)
            {
                if (bigEndian) BinaryPrimitives.WriteUInt32BigEndian(arr.AsSpan(0x40 + i * 4), offs[i]);
                else BinaryPrimitives.WriteUInt32LittleEndian(arr.AsSpan(0x40 + i * 4), offs[i]);
            }
            return arr;
        }

        private static void WriteU32(List<byte> buf, uint v, bool be)
        {
            Span<byte> b = stackalloc byte[4];
            if (be) BinaryPrimitives.WriteUInt32BigEndian(b, v); else BinaryPrimitives.WriteUInt32LittleEndian(b, v);
            buf.AddRange(b);
        }

        private static void WriteI32(List<byte> buf, int v, bool be)
        {
            Span<byte> b = stackalloc byte[4];
            if (be) BinaryPrimitives.WriteInt32BigEndian(b, v); else BinaryPrimitives.WriteInt32LittleEndian(b, v);
            buf.AddRange(b);
        }

        private static void WriteI16(List<byte> buf, short v, bool be)
        {
            Span<byte> b = stackalloc byte[2];
            if (be) BinaryPrimitives.WriteInt16BigEndian(b, v); else BinaryPrimitives.WriteInt16LittleEndian(b, v);
            buf.AddRange(b);
        }

        private static void WriteF32(List<byte> buf, float v, bool be)
        {
            Span<byte> b = stackalloc byte[4];
            if (be) BinaryPrimitives.WriteSingleBigEndian(b, v); else BinaryPrimitives.WriteSingleLittleEndian(b, v);
            buf.AddRange(b);
        }
    }
}
