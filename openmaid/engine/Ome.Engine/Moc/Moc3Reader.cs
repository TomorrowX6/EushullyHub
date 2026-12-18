using System.Buffers.Binary;
using System.Text;

namespace Ome.Engine.Moc;

/// <summary>
/// Pure-C# reader for Live2D Cubism 3 / 4 / 5 model files (<c>.MOC3</c>), matching the binary section-offset table
/// layout (V3.00 through V5.00, both little-endian and big-endian). Produces a <see cref="MocModel"/> with
/// <see cref="MocModel.IsCubism3"/> set so <see cref="MocPose"/> evaluates and projects it into canvas pixel space
/// identically to Cubism 2 models.
/// </summary>
public static class Moc3Reader
{
    private const int HeaderSize = 0x40;
    private const int SectionTableOffset = 0x40;
    private const int RequiredSectionOffsetCount = 80;
    private const int RequiredCountInfoFields = 17;
    private const int MinCanvasInfoSize = 21;
    private const int IdByteLength = 64;
    private const string BaseTarget = "DST_BASE";

    /// <summary>Read <paramref name="bytes"/> as a Cubism 3/4/5 <c>.MOC3</c> model.</summary>
    public static MocModel Read(ReadOnlySpan<byte> bytes, string name = "model")
    {
        if (bytes.Length < HeaderSize
            || bytes[0] != (byte)'M' || bytes[1] != (byte)'O' || bytes[2] != (byte)'C' || bytes[3] != (byte)'3')
            throw new MocFormatException($"{name} is not a .MOC3: it does not start with \"MOC3\"", 0);

        byte formatVersion = bytes[4];
        if (formatVersion < 1)
            throw new MocFormatException($"{name} has unsupported .MOC3 version {formatVersion}", 4);

        bool bigEndian = bytes[5] != 0;
        var reader = new BinaryReader(bytes, bigEndian, name);

        if (bytes.Length < SectionTableOffset + RequiredSectionOffsetCount * 4)
            throw new MocFormatException($"{name}: file is truncated inside the section offset table", bytes.Length);

        uint[] offs = reader.ReadU32Array(SectionTableOffset, RequiredSectionOffsetCount);

        // CountInfoTable (17 core counts used for V3.00+ geometry/bindings).
        uint countInfoOff = offs[0];
        if ((ulong)countInfoOff + RequiredCountInfoFields * 4UL > (ulong)bytes.Length)
            throw new MocFormatException($"{name}: CountInfoTable at 0x{countInfoOff:x} is out of bounds", countInfoOff);
        uint[] counts = reader.ReadU32Array(countInfoOff, RequiredCountInfoFields);

        int partCount = CheckedCount(counts[0], "parts", countInfoOff, name);
        int deformerCount = CheckedCount(counts[1], "deformers", countInfoOff + 4, name);
        int warpDeformerCount = CheckedCount(counts[2], "warpDeformers", countInfoOff + 8, name);
        int rotationDeformerCount = CheckedCount(counts[3], "rotationDeformers", countInfoOff + 12, name);
        int artMeshCount = CheckedCount(counts[4], "artMeshes", countInfoOff + 16, name);
        int parameterCount = CheckedCount(counts[5], "parameters", countInfoOff + 20, name);
        // counts[6] = partKeyforms (draw order on parts; unused by MocPose)
        int warpKeyformCount = CheckedCount(counts[7], "warpDeformerKeyforms", countInfoOff + 28, name);
        int rotationKeyformCount = CheckedCount(counts[8], "rotationDeformerKeyforms", countInfoOff + 32, name);
        int artMeshKeyformCount = CheckedCount(counts[9], "artMeshKeyforms", countInfoOff + 36, name);
        int keyformPositionCount = CheckedCount(counts[10], "keyformPositions", countInfoOff + 40, name);
        int paramBindingIndexCount = CheckedCount(counts[11], "parameterBindingIndices", countInfoOff + 44, name);
        int keyformBindingCount = CheckedCount(counts[12], "keyformBindings", countInfoOff + 48, name);
        int paramBindingCount = CheckedCount(counts[13], "parameterBindings", countInfoOff + 52, name);
        int keyCount = CheckedCount(counts[14], "keys", countInfoOff + 56, name);
        int uvCount = CheckedCount(counts[15], "uvs", countInfoOff + 60, name);
        int positionIndexCount = CheckedCount(counts[16], "positionIndices", countInfoOff + 64, name);

        // CanvasInfo (pixelsPerUnit, originX, originY, canvasWidth, canvasHeight, canvasFlags).
        uint canvasInfoOff = offs[1];
        if ((ulong)canvasInfoOff + MinCanvasInfoSize > (ulong)bytes.Length)
            throw new MocFormatException($"{name}: CanvasInfo at 0x{canvasInfoOff:x} is out of bounds", canvasInfoOff);
        float pixelsPerUnit = reader.ReadF32(canvasInfoOff);
        float originX = reader.ReadF32(canvasInfoOff + 4);
        float originY = reader.ReadF32(canvasInfoOff + 8);
        float rawCanvasWidth = reader.ReadF32(canvasInfoOff + 12);
        float rawCanvasHeight = reader.ReadF32(canvasInfoOff + 16);
        byte canvasFlags = reader.ReadU8(canvasInfoOff + 20);
        bool reverseYCoordinate = (canvasFlags & 1) != 0;

        if (!float.IsFinite(pixelsPerUnit) || pixelsPerUnit <= 0f
            || !float.IsFinite(originX) || !float.IsFinite(originY)
            || !float.IsFinite(rawCanvasWidth) || rawCanvasWidth <= 0f
            || !float.IsFinite(rawCanvasHeight) || rawCanvasHeight <= 0f)
        {
            throw new MocFormatException(
                $"{name}: invalid CanvasInfo (ppu={pixelsPerUnit}, origin=({originX},{originY}), size=({rawCanvasWidth},{rawCanvasHeight}))",
                canvasInfoOff);
        }

        int canvasWidth = Math.Max(1, (int)MathF.Round(rawCanvasWidth));
        int canvasHeight = Math.Max(1, (int)MathF.Round(rawCanvasHeight));

        // Parts (offs 2..9).
        string[] partIds = reader.ReadIds(offs[3], partCount);
        uint[] partVisible = reader.ReadU32Array(offs[7], partCount);
        uint[] partEnabled = reader.ReadU32Array(offs[8], partCount);
        int[] partParentIndices = reader.ReadI32Array(offs[9], partCount);

        // Deformers (offs 10..18).
        string[] rawDeformerIds = reader.ReadIds(offs[11], deformerCount);
        uint[] deformerVisible = reader.ReadU32Array(offs[13], deformerCount);
        uint[] deformerEnabled = reader.ReadU32Array(offs[14], deformerCount);
        int[] deformerParentParts = reader.ReadI32Array(offs[15], deformerCount);
        int[] deformerParentDeformers = reader.ReadI32Array(offs[16], deformerCount);
        uint[] deformerTypes = reader.ReadU32Array(offs[17], deformerCount);
        int[] deformerSpecificIndices = reader.ReadI32Array(offs[18], deformerCount);

        // WarpDeformers (offs 19..24).
        int[] warpKfbIndices = reader.ReadI32Array(offs[19], warpDeformerCount);
        int[] warpKfBegins = reader.ReadI32Array(offs[20], warpDeformerCount);
        int[] warpKfCounts = reader.ReadI32Array(offs[21], warpDeformerCount);
        int[] warpVertexCounts = reader.ReadI32Array(offs[22], warpDeformerCount);
        uint[] warpRows = reader.ReadU32Array(offs[23], warpDeformerCount);
        uint[] warpColumns = reader.ReadU32Array(offs[24], warpDeformerCount);

        // RotationDeformers (offs 25..28).
        int[] rotKfbIndices = reader.ReadI32Array(offs[25], rotationDeformerCount);
        int[] rotKfBegins = reader.ReadI32Array(offs[26], rotationDeformerCount);
        int[] rotKfCounts = reader.ReadI32Array(offs[27], rotationDeformerCount);
        float[] rotBaseAngles = reader.ReadF32Array(offs[28], rotationDeformerCount);

        // ArtMeshes (offs 29..48).
        string[] artMeshIds = reader.ReadIds(offs[33], artMeshCount);
        int[] artMeshKfbIndices = reader.ReadI32Array(offs[34], artMeshCount);
        int[] artMeshKfBegins = reader.ReadI32Array(offs[35], artMeshCount);
        int[] artMeshKfCounts = reader.ReadI32Array(offs[36], artMeshCount);
        uint[] artMeshVisible = reader.ReadU32Array(offs[37], artMeshCount);
        uint[] artMeshEnabled = reader.ReadU32Array(offs[38], artMeshCount);
        int[] artMeshParentParts = reader.ReadI32Array(offs[39], artMeshCount);
        int[] artMeshParentDeformers = reader.ReadI32Array(offs[40], artMeshCount);
        uint[] artMeshTextureNos = reader.ReadU32Array(offs[41], artMeshCount);
        byte[] artMeshFlags = reader.ReadU8Array(offs[42], artMeshCount);
        int[] artMeshVertexCounts = reader.ReadI32Array(offs[43], artMeshCount);
        int[] artMeshUvBegins = reader.ReadI32Array(offs[44], artMeshCount);
        int[] artMeshPosIdxBegins = reader.ReadI32Array(offs[45], artMeshCount);
        int[] artMeshPosIdxCounts = reader.ReadI32Array(offs[46], artMeshCount);

        // Parameters (offs 49..57).
        string[] paramIds = reader.ReadIds(offs[50], parameterCount);
        float[] paramMax = reader.ReadF32Array(offs[51], parameterCount);
        float[] paramMin = reader.ReadF32Array(offs[52], parameterCount);
        float[] paramDef = reader.ReadF32Array(offs[53], parameterCount);
        int[] paramBindingBegins = reader.ReadI32Array(offs[56], parameterCount);
        int[] paramBindingCounts = reader.ReadI32Array(offs[57], parameterCount);

        // Keyform tables (offs 59..70).
        float[] warpKfOpacities = reader.ReadF32Array(offs[59], warpKeyformCount);
        int[] warpKfPosBegins = reader.ReadI32Array(offs[60], warpKeyformCount);

        float[] rotKfOpacities = reader.ReadF32Array(offs[61], rotationKeyformCount);
        float[] rotKfAngles = reader.ReadF32Array(offs[62], rotationKeyformCount);
        float[] rotKfOriginX = reader.ReadF32Array(offs[63], rotationKeyformCount);
        float[] rotKfOriginY = reader.ReadF32Array(offs[64], rotationKeyformCount);
        float[] rotKfScales = reader.ReadF32Array(offs[65], rotationKeyformCount);
        uint[] rotKfReflectX = reader.ReadU32Array(offs[66], rotationKeyformCount);
        uint[] rotKfReflectY = reader.ReadU32Array(offs[67], rotationKeyformCount);

        float[] artKfOpacities = reader.ReadF32Array(offs[68], artMeshKeyformCount);
        float[] artKfDrawOrders = reader.ReadF32Array(offs[69], artMeshKeyformCount);
        int[] artKfPosBegins = reader.ReadI32Array(offs[70], artMeshKeyformCount);

        // Flat data arrays (offs 71..79).
        float[] keyformPositions = reader.ReadF32Array(offs[71], keyformPositionCount);
        int[] paramBindingIndices = reader.ReadI32Array(offs[72], paramBindingIndexCount);
        int[] kfbPbiBegins = reader.ReadI32Array(offs[73], keyformBindingCount);
        int[] kfbPbiCounts = reader.ReadI32Array(offs[74], keyformBindingCount);
        int[] pbKeysBegins = reader.ReadI32Array(offs[75], paramBindingCount);
        int[] pbKeysCounts = reader.ReadI32Array(offs[76], paramBindingCount);
        float[] keys = reader.ReadF32Array(offs[77], keyCount);
        float[] uvs = reader.ReadF32Array(offs[78], uvCount);
        short[] positionIndices = reader.ReadI16Array(offs[79], positionIndexCount);

        // Build parameters + inverse map ParameterBinding -> Parameter.
        var parameters = new MocParameter[parameterCount];
        var pbToParam = new int[paramBindingCount];
        Array.Fill(pbToParam, -1);
        for (int pi = 0; pi < parameterCount; pi++)
        {
            parameters[pi] = new MocParameter(paramIds[pi], paramMin[pi], paramMax[pi], paramDef[pi]);
            int begin = paramBindingBegins[pi];
            int cnt = paramBindingCounts[pi];
            CheckSlice(begin, cnt, paramBindingCount, $"parameters[{pi}].parameterBindings", name);
            for (int pb = begin; pb < begin + cnt; pb++)
                pbToParam[pb] = pi;
        }

        // Ensure unique non-empty deformer IDs so TargetId string lookup in MocPose is 1:1 with parentDeformerIndices.
        string[] deformerIds = EnsureUniqueDeformerIds(rawDeformerIds);

        // Prepare per-part buckets + optional root bucket for items with parentPartIndex < 0.
        var partDeformers = new List<MocDeformer>[partCount];
        var partMeshes = new List<MocMesh>[partCount];
        for (int p = 0; p < partCount; p++)
        {
            partDeformers[p] = new List<MocDeformer>();
            partMeshes[p] = new List<MocMesh>();
        }
        var orphanDeformers = new List<MocDeformer>();
        var orphanMeshes = new List<MocMesh>();

        MocPivots BuildPivots(int kfbIndex, string what)
        {
            if (kfbIndex < 0) return new MocPivots([]);
            if (kfbIndex >= keyformBindingCount)
                throw new MocFormatException($"{name}: {what} keyformBinding {kfbIndex} is outside 0..{keyformBindingCount - 1}", -1);
            int pbiBegin = kfbPbiBegins[kfbIndex];
            int pbiCnt = kfbPbiCounts[kfbIndex];
            if (pbiCnt == 0) return new MocPivots([]);
            CheckSlice(pbiBegin, pbiCnt, paramBindingIndexCount, $"{what}.parameterBindingIndices", name);
            var paramPivots = new MocParameterPivots[pbiCnt];
            int product = 1;
            for (int j = 0; j < pbiCnt; j++)
            {
                int pbIdx = paramBindingIndices[pbiBegin + j];
                if ((uint)pbIdx >= (uint)paramBindingCount)
                    throw new MocFormatException($"{name}: {what} parameterBinding {pbIdx} is outside 0..{paramBindingCount - 1}", -1);
                int paramIdx = pbToParam[pbIdx];
                if ((uint)paramIdx >= (uint)parameterCount)
                    throw new MocFormatException($"{name}: {what} parameterBinding {pbIdx} has no owning parameter", -1);
                int kBegin = pbKeysBegins[pbIdx];
                int kCnt = pbKeysCounts[pbIdx];
                if (kCnt <= 0)
                    throw new MocFormatException($"{name}: {what} parameterBinding {pbIdx} has {kCnt} keys", -1);
                CheckSlice(kBegin, kCnt, keyCount, $"{what}.keys", name);
                try { product = checked(product * kCnt); }
                catch (OverflowException)
                {
                    throw new MocFormatException($"{name}: {what} pivot product overflows Int32", -1);
                }
                var keyVals = new float[kCnt];
                Array.Copy(keys, kBegin, keyVals, 0, kCnt);
                paramPivots[j] = new MocParameterPivots(paramIds[paramIdx], keyVals);
            }
            return new MocPivots(paramPivots);
        }

        // Convert Deformers.
        for (int d = 0; d < deformerCount; d++)
        {
            int parentDef = deformerParentDeformers[d];
            if (parentDef >= deformerCount || parentDef < -1)
                throw new MocFormatException($"{name}: deformers[{d}] parentDeformer {parentDef} is out of range", -1);
            string targetId = parentDef >= 0 ? deformerIds[parentDef] : BaseTarget;
            bool visible = deformerVisible[d] != 0 && deformerEnabled[d] != 0;
            uint kind = deformerTypes[d];
            int specIdx = deformerSpecificIndices[d];

            MocDeformer built;
            if (kind == 0) // WARP
            {
                if ((uint)specIdx >= (uint)warpDeformerCount)
                    throw new MocFormatException($"{name}: deformers[{d}] warp index {specIdx} is out of range", -1);
                uint rawRows = warpRows[specIdx];
                uint rawCols = warpColumns[specIdx];
                if (rawRows > int.MaxValue || rawCols > int.MaxValue)
                    throw new MocFormatException($"{name}: warp[{specIdx}] dimensions {rawCols}x{rawRows} overflow", -1);
                int rows = (int)rawRows;
                int cols = (int)rawCols;
                int vtxCount = warpVertexCounts[specIdx];
                if (rows < 1 || cols < 1)
                    throw new MocFormatException(
                        $"{name}: warp[{specIdx}] grid dimensions {cols}x{rows} must be at least 1", -1);
                long expectedVtxLong = ((long)rows + 1L) * ((long)cols + 1L);
                if (expectedVtxLong > int.MaxValue / 2)
                    throw new MocFormatException($"{name}: warp[{specIdx}] dimensions {cols}x{rows} overflow", -1);
                int expectedVtx = (int)expectedVtxLong;
                if (vtxCount != expectedVtx)
                    throw new MocFormatException(
                        $"{name}: warp[{specIdx}] grid {cols}x{rows} expects {expectedVtx} vertices but has {vtxCount}", -1);

                MocPivots pivots = BuildPivots(warpKfbIndices[specIdx], $"warp[{specIdx}]");
                int kfBegin = warpKfBegins[specIdx];
                int kfCount = warpKfCounts[specIdx];
                if (kfCount != pivots.PivotCount)
                    throw new MocFormatException(
                        $"{name}: warp[{specIdx}] has {kfCount} keyforms for {pivots.PivotCount} pivots", -1);
                CheckSlice(kfBegin, kfCount, warpKeyformCount, $"warp[{specIdx}].keyforms", name);

                if (vtxCount < 0 || vtxCount > int.MaxValue / 2)
                    throw new MocFormatException($"{name}: warp[{specIdx}] vertex count {vtxCount} overflows Int32", -1);
                int floatsPerKey = vtxCount * 2;
                var pivotPoints = new float[kfCount][];
                var opacities = new float[kfCount];
                for (int k = 0; k < kfCount; k++)
                {
                    int kf = kfBegin + k;
                    opacities[k] = visible ? warpKfOpacities[kf] : 0f;
                    int posBegin = warpKfPosBegins[kf];
                    CheckSlice(posBegin, floatsPerKey, keyformPositionCount, $"warp[{specIdx}].keyform[{k}].positions", name);
                    var pts = new float[floatsPerKey];
                    Array.Copy(keyformPositions, posBegin, pts, 0, floatsPerKey);
                    pivotPoints[k] = pts;
                }
                built = new MocWarpDeformer(deformerIds[d], targetId, cols, rows, pivots, pivotPoints, opacities);
            }
            else if (kind == 1) // ROTATION
            {
                if ((uint)specIdx >= (uint)rotationDeformerCount)
                    throw new MocFormatException($"{name}: deformers[{d}] rotation index {specIdx} is out of range", -1);
                MocPivots pivots = BuildPivots(rotKfbIndices[specIdx], $"rotation[{specIdx}]");
                int kfBegin = rotKfBegins[specIdx];
                int kfCount = rotKfCounts[specIdx];
                if (kfCount != pivots.PivotCount)
                    throw new MocFormatException(
                        $"{name}: rotation[{specIdx}] has {kfCount} keyforms for {pivots.PivotCount} pivots", -1);
                CheckSlice(kfBegin, kfCount, rotationKeyformCount, $"rotation[{specIdx}].keyforms", name);

                float baseAngle = rotBaseAngles[specIdx];
                var affines = new MocAffine[kfCount];
                var opacities = new float[kfCount];
                for (int k = 0; k < kfCount; k++)
                {
                    int kf = kfBegin + k;
                    opacities[k] = visible ? rotKfOpacities[kf] : 0f;
                    float scale = rotKfScales[kf];
                    affines[k] = new MocAffine(
                        rotKfOriginX[kf],
                        rotKfOriginY[kf],
                        scale,
                        scale,
                        baseAngle + rotKfAngles[kf],
                        rotKfReflectX[kf] != 0,
                        rotKfReflectY[kf] != 0);
                }
                built = new MocRotationDeformer(deformerIds[d], targetId, pivots, affines, opacities);
            }
            else
            {
                throw new MocFormatException($"{name}: deformers[{d}] has unknown type {kind}", -1);
            }

            int pPart = deformerParentParts[d];
            if ((uint)pPart < (uint)partCount) partDeformers[pPart].Add(built);
            else orphanDeformers.Add(built);
        }

        // Convert ArtMeshes.
        for (int m = 0; m < artMeshCount; m++)
        {
            if (artMeshVisible[m] == 0 || artMeshEnabled[m] == 0) continue;

            int parentDef = artMeshParentDeformers[m];
            if (parentDef >= deformerCount || parentDef < -1)
                throw new MocFormatException($"{name}: artMeshes[{m}] parentDeformer {parentDef} is out of range", -1);
            string targetId = parentDef >= 0 ? deformerIds[parentDef] : BaseTarget;

            int vtxCount = artMeshVertexCounts[m];
            if (vtxCount < 0 || vtxCount > int.MaxValue / 2)
                throw new MocFormatException($"{name}: artMeshes[{m}] has invalid vertexCount {vtxCount}", -1);

            int posIdxBegin = artMeshPosIdxBegins[m];
            int posIdxCount = artMeshPosIdxCounts[m];
            CheckSlice(posIdxBegin, posIdxCount, positionIndexCount, $"artMeshes[{m}].positionIndices", name);
            var indices = new int[posIdxCount];
            for (int k = 0; k < posIdxCount; k++)
            {
                int idx = unchecked((ushort)positionIndices[posIdxBegin + k]);
                if (idx >= vtxCount)
                    throw new MocFormatException(
                        $"{name}: artMeshes[{m}] index {idx} is outside 0..{vtxCount - 1}", -1);
                indices[k] = idx;
            }

            int uvFloats = vtxCount * 2;
            float[] meshUvs;
            if (uvFloats > 0)
            {
                int uvBegin = artMeshUvBegins[m];
                CheckSlice(uvBegin, uvFloats, uvCount, $"artMeshes[{m}].uvs", name);
                meshUvs = new float[uvFloats];
                // Cubism 3/4 .MOC3 stores OpenGL-convention UVs (v = 0 at texture bottom), whereas
                // PngDecoder and the GPU/software renderers use top-down textures (v = 0 at top).
                for (int k = 0; k < uvFloats; k += 2)
                {
                    meshUvs[k] = uvs[uvBegin + k];
                    meshUvs[k + 1] = 1f - uvs[uvBegin + k + 1];
                }
            }
            else
            {
                meshUvs = [];
            }

            MocPivots pivots = BuildPivots(artMeshKfbIndices[m], $"artMeshes[{m}]");
            int kfBegin = artMeshKfBegins[m];
            int kfCount = artMeshKfCounts[m];
            if (kfCount != pivots.PivotCount)
                throw new MocFormatException(
                    $"{name}: artMeshes[{m}] has {kfCount} keyforms for {pivots.PivotCount} pivots", -1);
            CheckSlice(kfBegin, kfCount, artMeshKeyformCount, $"artMeshes[{m}].keyforms", name);

            var drawOrders = new int[kfCount];
            var opacities = new float[kfCount];
            var pivotPoints = new float[kfCount][];
            for (int k = 0; k < kfCount; k++)
            {
                int kf = kfBegin + k;
                drawOrders[k] = (int)MathF.Round(artKfDrawOrders[kf]);
                opacities[k] = artKfOpacities[kf];
                float[] pts;
                if (uvFloats > 0)
                {
                    int posBegin = artKfPosBegins[kf];
                    CheckSlice(posBegin, uvFloats, keyformPositionCount, $"artMeshes[{m}].keyform[{k}].positions", name);
                    pts = new float[uvFloats];
                    Array.Copy(keyformPositions, posBegin, pts, 0, uvFloats);
                }
                else
                {
                    pts = [];
                }
                pivotPoints[k] = pts;
            }

            byte flags = artMeshFlags[m];
            int blendMode = flags & 0x3;
            bool isDoubleSided = (flags & 0x4) != 0;
            int option = ((blendMode & 0xf) << 1) | (isDoubleSided ? 0x20 : 0);
            int averageDrawOrder = kfCount > 0 ? drawOrders[0] : 0;
            int textureNo = unchecked((int)artMeshTextureNos[m]);

            var built = new MocMesh(
                artMeshIds[m],
                targetId,
                pivots,
                averageDrawOrder,
                drawOrders,
                opacities,
                textureNo,
                vtxCount,
                indices,
                pivotPoints,
                meshUvs,
                option,
                optionValue: 0);

            int pPart = artMeshParentParts[m];
            if ((uint)pPart < (uint)partCount) partMeshes[pPart].Add(built);
            else orphanMeshes.Add(built);
        }

        // Assemble parts in file order so ParentPartIndex remains exact.
        bool hasOrphans = orphanDeformers.Count > 0 || orphanMeshes.Count > 0;
        var parts = new MocPart[partCount + (hasOrphans ? 1 : 0)];
        for (int p = 0; p < partCount; p++)
        {
            int parentPart = partParentIndices[p];
            if (parentPart >= partCount || parentPart < -1) parentPart = -1;
            bool visible = partVisible[p] != 0 && partEnabled[p] != 0;
            parts[p] = new MocPart(
                firstBit: false,
                secondBit: visible,
                id: partIds[p],
                deformers: partDeformers[p].ToArray(),
                meshes: partMeshes[p].ToArray(),
                parentPartIndex: parentPart);
        }
        if (hasOrphans)
        {
            parts[partCount] = new MocPart(
                firstBit: false,
                secondBit: true,
                id: "__MOC3_ROOT__",
                deformers: orphanDeformers.ToArray(),
                meshes: orphanMeshes.ToArray(),
                parentPartIndex: -1);
        }

        // Version 10 enables MocPose's option bit 5 (double-sided / culling) and per-deformer pivot opacity.
        return new MocModel(
            version: MocReader.MaxVersion,
            parameters: parameters,
            parts: parts,
            canvasWidth: canvasWidth,
            canvasHeight: canvasHeight,
            isCubism3: true,
            pixelsPerUnit: pixelsPerUnit,
            originX: originX,
            originY: originY,
            reverseYCoordinate: reverseYCoordinate);
    }

    private static string[] EnsureUniqueDeformerIds(string[] rawIds)
    {
        var seen = new HashSet<string>(rawIds.Length, StringComparer.Ordinal);
        bool needsDisambiguation = false;
        for (int i = 0; i < rawIds.Length; i++)
        {
            string id = rawIds[i];
            if (id.Length == 0 || id == BaseTarget || !seen.Add(id))
            {
                needsDisambiguation = true;
                break;
            }
        }
        if (!needsDisambiguation) return rawIds;

        var unique = new string[rawIds.Length];
        seen.Clear();
        for (int i = 0; i < rawIds.Length; i++)
        {
            string candidate = rawIds[i];
            if (candidate.Length == 0 || candidate == BaseTarget || !seen.Add(candidate))
            {
                candidate = $"{candidate}#{i}";
                while (!seen.Add(candidate)) candidate += "_";
            }
            unique[i] = candidate;
        }
        return unique;
    }

    private static int CheckedCount(uint raw, string field, long offset, string name)
    {
        if (raw > int.MaxValue)
            throw new MocFormatException($"{name}: count {field}={raw} overflows Int32", offset);
        return (int)raw;
    }

    private static void CheckSlice(int begin, int count, int total, string what, string name)
    {
        if (count == 0) return;
        if (begin < 0 || count < 0 || (long)begin + count > total)
            throw new MocFormatException($"{name}: {what} slice [{begin}..{(long)begin + count}) is outside 0..{total}", -1);
    }

    private readonly ref struct BinaryReader(ReadOnlySpan<byte> data, bool bigEndian, string name)
    {
        private readonly ReadOnlySpan<byte> _data = data;
        private readonly bool _bigEndian = bigEndian;
        private readonly string _name = name;

        public byte ReadU8(uint offset)
        {
            Require(offset, 1, 1);
            return _data[(int)offset];
        }

        public float ReadF32(uint offset)
        {
            Require(offset, 1, 4);
            var slice = _data.Slice((int)offset, 4);
            return _bigEndian
                ? BinaryPrimitives.ReadSingleBigEndian(slice)
                : BinaryPrimitives.ReadSingleLittleEndian(slice);
        }

        public byte[] ReadU8Array(uint offset, int count)
        {
            if (count == 0) return [];
            Require(offset, count, 1);
            return _data.Slice((int)offset, count).ToArray();
        }

        public short[] ReadI16Array(uint offset, int count)
        {
            if (count == 0) return [];
            Require(offset, count, 2);
            var result = new short[count];
            int pos = (int)offset;
            if (_bigEndian)
            {
                for (int i = 0; i < count; i++)
                    result[i] = BinaryPrimitives.ReadInt16BigEndian(_data.Slice(pos + i * 2, 2));
            }
            else
            {
                for (int i = 0; i < count; i++)
                    result[i] = BinaryPrimitives.ReadInt16LittleEndian(_data.Slice(pos + i * 2, 2));
            }
            return result;
        }

        public int[] ReadI32Array(uint offset, int count)
        {
            if (count == 0) return [];
            Require(offset, count, 4);
            var result = new int[count];
            int pos = (int)offset;
            if (_bigEndian)
            {
                for (int i = 0; i < count; i++)
                    result[i] = BinaryPrimitives.ReadInt32BigEndian(_data.Slice(pos + i * 4, 4));
            }
            else
            {
                for (int i = 0; i < count; i++)
                    result[i] = BinaryPrimitives.ReadInt32LittleEndian(_data.Slice(pos + i * 4, 4));
            }
            return result;
        }

        public uint[] ReadU32Array(uint offset, int count)
        {
            if (count == 0) return [];
            Require(offset, count, 4);
            var result = new uint[count];
            int pos = (int)offset;
            if (_bigEndian)
            {
                for (int i = 0; i < count; i++)
                    result[i] = BinaryPrimitives.ReadUInt32BigEndian(_data.Slice(pos + i * 4, 4));
            }
            else
            {
                for (int i = 0; i < count; i++)
                    result[i] = BinaryPrimitives.ReadUInt32LittleEndian(_data.Slice(pos + i * 4, 4));
            }
            return result;
        }

        public float[] ReadF32Array(uint offset, int count)
        {
            if (count == 0) return [];
            Require(offset, count, 4);
            var result = new float[count];
            int pos = (int)offset;
            if (_bigEndian)
            {
                for (int i = 0; i < count; i++)
                    result[i] = BinaryPrimitives.ReadSingleBigEndian(_data.Slice(pos + i * 4, 4));
            }
            else
            {
                for (int i = 0; i < count; i++)
                    result[i] = BinaryPrimitives.ReadSingleLittleEndian(_data.Slice(pos + i * 4, 4));
            }
            return result;
        }

        public string[] ReadIds(uint offset, int count)
        {
            if (count == 0) return [];
            Require(offset, count, IdByteLength);
            var result = new string[count];
            int pos = (int)offset;
            for (int i = 0; i < count; i++)
            {
                ReadOnlySpan<byte> slot = _data.Slice(pos + i * IdByteLength, IdByteLength);
                int nul = slot.IndexOf((byte)0);
                if (nul >= 0) slot = slot[..nul];
                result[i] = Encoding.UTF8.GetString(slot);
            }
            return result;
        }

        private void Require(uint offset, int count, int elemSize)
        {
            if (count < 0)
                throw new MocFormatException($"{_name}: negative array count {count}", offset);
            ulong bytesNeeded = (ulong)count * (ulong)elemSize;
            if ((ulong)offset > (ulong)_data.Length || bytesNeeded > (ulong)_data.Length - offset)
                throw new MocFormatException(
                    $"{_name}: array of {count} x {elemSize}B at 0x{offset:x} exceeds file size 0x{_data.Length:x}",
                    offset);
        }
    }
}
