using System.Globalization;
using System.Text.Json;
using Ome.Engine.Moc;
using Ome.Engine.Sys4;

/// <summary>
/// <c>live2d-pose</c> (live2d design §5): reads one of the selected install's Live2D models, sets the parameters given
/// (<c>--param ID=VALUE</c>, repeatable; the rest stay at their defaults), evaluates it once and prints each mesh it
/// draws, in draw order: its id, texture, opacity, blend, culling and the box its points span in canvas units.
/// <c>--json FILE</c> writes every point too, the port's side of the vertex check against native
/// (<c>tools/live2d_check.py</c>). <c>--motion NAME.MTN --at MS</c> first plays that motion as amayui's op 0x34e sites
/// load it (looping, no fade-in) to MS milliseconds into its loop, blending over the parameters given, as native blends
/// over the previous draw's. <c>--all</c> reads every model of the install instead and prints, for each, what it uses
/// of the runtime: its deformers, its meshes, and the most parameters one keyed object interpolates over (a
/// deformer's or a mesh's). Exit 0, or 2 when it could not run (with <c>--all</c>, when a model did not read).
/// </summary>
internal static class Live2DPoseCommand
{
    public static int Run(string[] args, Sys4AssetCatalog catalog, Sys4AssetStore store)
    {
        if (args.Contains("--all")) return RunAll(catalog, store);
        string? name = Value(args, "--model");
        if (name == null)
        {
            Console.Error.WriteLine("live2d-pose: --model NAME.MOC is required");
            return 2;
        }
        PackedAssetEntry? packed = catalog.EnumerateAssets()
            .FirstOrDefault(entry => string.Equals(entry.Asset.Name, name, StringComparison.OrdinalIgnoreCase));
        if (packed == null)
        {
            Console.Error.WriteLine($"live2d-pose: the catalog has no {name}; its models include " + string.Join(", ",
                catalog.EnumerateAssets().Select(entry => entry.Asset.Name)
                    .Where(n => n.EndsWith(".MOC", StringComparison.OrdinalIgnoreCase)).Take(12)));
            return 2;
        }
        MocModel model;
        try { model = MocReader.Read(store.ReadAll(packed.Asset), packed.Asset.Name); }
        catch (Exception exception) when (exception is FormatException or IOException)
        {
            Console.Error.WriteLine($"live2d-pose: {exception.Message}");
            return 2;
        }
        var pose = new MocPose(model);
        for (int i = 0; i + 1 < args.Length; i++)
        {
            if (args[i] != "--param") continue;
            string[] pair = args[i + 1].Split('=', 2);
            if (pair.Length != 2 || !float.TryParse(pair[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
            {
                Console.Error.WriteLine($"live2d-pose: --param {args[i + 1]} is not ID=VALUE");
                return 2;
            }
            pose.Parameters.Set(pose.Parameters.IndexOf(pair[0]), value);
        }
        if (Value(args, "--motion") is { } motionName)
        {
            // A looping motion A with no fade-in, as amayui's op 0x34e sites load it. Its first update, at 0, starts
            // it on scratch parameters; a second runs --at milliseconds into its loop over the pose's, so that each
            // value blends over the one --param gave, as native's blends over the previous draw's.
            PackedAssetEntry? motionEntry = catalog.EnumerateAssets()
                .FirstOrDefault(entry => string.Equals(entry.Asset.Name, motionName, StringComparison.OrdinalIgnoreCase));
            if (motionEntry == null ||
                !long.TryParse(Value(args, "--at") ?? "0", NumberStyles.Integer, CultureInfo.InvariantCulture, out long at))
            {
                Console.Error.WriteLine($"live2d-pose: no motion {motionName}, or --at is not milliseconds");
                return 2;
            }
            var motion = new MocMotion(MtnReader.Read(store.ReadAll(motionEntry.Asset))) { FadeInMs = 0, Loop = true };
            var queue = new MocMotionQueue();
            queue.Start(motion, 0);
            queue.Update(new MocPose(model).Parameters, 0);
            queue.Update(pose.Parameters, at);
        }
        pose.Update();

        Console.WriteLine($"live2d-pose: {packed.Asset.Name} version={model.Version} canvas={model.CanvasWidth}x{model.CanvasHeight} " +
                          $"parameters={model.Parameters.Count} parts={model.Parts.Count} " +
                          $"visible-parts={model.Parts.Count(part => part.SecondBit)} " +
                          $"rotations={model.Parts.Sum(part => part.Deformers.Count(d => d is MocRotationDeformer))} " +
                          $"warps={model.Parts.Sum(part => part.Deformers.Count(d => d is MocWarpDeformer))} " +
                          $"meshes={model.Parts.Sum(part => part.Meshes.Count)} drawn={pose.Draws.Count}");
        foreach (MocMeshDraw draw in pose.Draws)
        {
            float[] p = draw.Points;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i + 1 < p.Length; i += 2)
            {
                minX = Math.Min(minX, p[i]);
                maxX = Math.Max(maxX, p[i]);
                minY = Math.Min(minY, p[i + 1]);
                maxY = Math.Max(maxY, p[i + 1]);
            }
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"  {draw.Mesh.Id} texture={draw.Texture} opacity={draw.Opacity:0.###} blend={draw.Mesh.Blend} " +
                $"culling={draw.Culling} points={p.Length / 2} box=({minX:0.#},{minY:0.#})-({maxX:0.#},{maxY:0.#})"));
        }
        if (Value(args, "--json") is { } output)
        {
            var report = new
            {
                model = packed.Asset.Name,
                canvas = new[] { model.CanvasWidth, model.CanvasHeight },
                // In the model's order; two parameters may share an id (a motion's track adds one the model lacks).
                parameters = Enumerable.Range(0, pose.Parameters.Count)
                    .Select(index => new { id = pose.Parameters.Id(index), value = pose.Parameters[index] }),
                meshes = pose.Draws.Select(draw => new
                {
                    id = draw.Mesh.Id, texture = draw.Texture, opacity = draw.Opacity, blend = draw.Mesh.Blend.ToString(),
                    points = draw.Points,
                }),
            };
            File.WriteAllText(output, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        }
        return 0;
    }

    // Every model's use of the runtime, one line each, then a total.
    private static int RunAll(Sys4AssetCatalog catalog, Sys4AssetStore store)
    {
        int models = 0, failed = 0, withWarps = 0, maxKeys = 0;
        foreach (PackedAssetEntry entry in catalog.EnumerateAssets()
                     .Where(e => e.Asset.Name.EndsWith(".MOC", StringComparison.OrdinalIgnoreCase))
                     .OrderBy(e => e.Asset.Name, StringComparer.OrdinalIgnoreCase))
        {
            MocModel model;
            try { model = MocReader.Read(store.ReadAll(entry.Asset), entry.Asset.Name); }
            catch (Exception exception) when (exception is FormatException or IOException)
            {
                Console.WriteLine($"{entry.Asset.Name}: does not read: {exception.Message}");
                failed++;
                continue;
            }
            models++;
            var deformers = model.Parts.SelectMany(part => part.Deformers).ToList();
            var meshes = model.Parts.SelectMany(part => part.Meshes).ToList();
            int warps = deformers.Count(d => d is MocWarpDeformer);
            int keys = deformers.Select(d => d.Pivots.Parameters.Count)
                .Concat(meshes.Select(m => m.Pivots.Parameters.Count)).DefaultIfEmpty(0).Max();
            if (warps > 0) withWarps++;
            maxKeys = Math.Max(maxKeys, keys);
            Console.WriteLine($"{entry.Asset.Name}: version={model.Version} rotations={deformers.Count - warps} " +
                              $"warps={warps} meshes={meshes.Count} most-keys={keys}");
        }
        Console.WriteLine($"live2d-pose --all: {models} models read, {failed} not; {withWarps} with warps; " +
                          $"the most parameters one keyed object has: {maxKeys}");
        return failed == 0 ? 0 : 2;
    }

    private static string? Value(string[] args, string option)
    {
        int at = Array.IndexOf(args, option);
        return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
    }
}
