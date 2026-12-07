namespace Ome.Engine.Moc;

// A Live2D Cubism 2 model file (.MOC) as AGE 4.60B's linked runtime reads it (docs/engine-re.md, "4.60B's Live2D";
// docs/superpowers/specs/2026-11-29-live2d-design.md §3.1). The types hold what the file says and nothing evaluated:
// MocPose evaluates a model at its parameters.

/// <summary>A parameter (<c>ParamDefFloat</c>, type <c>0x83</c>): its id, its range and its default value.</summary>
public sealed record MocParameter(string Id, float Minimum, float Maximum, float Default);

/// <summary>One parameter's pivots (<c>ParamPivots</c>, type <c>0x43</c>): the values at which a deformer or mesh has
/// a key, in the file's order.</summary>
public sealed record MocParameterPivots(string ParameterId, float[] Values);

/// <summary>The keys of a deformer or mesh (<c>PivotManager</c>, type <c>0x42</c>): one entry for each parameter it
/// follows. It has a pivot for each combination of their values, <see cref="PivotCount"/> in all.</summary>
public sealed class MocPivots(MocParameterPivots[] parameters)
{
    public IReadOnlyList<MocParameterPivots> Parameters { get; } = parameters;

    /// <summary>The product of the parameters' pivot counts: 1 with no parameter.</summary>
    public int PivotCount { get; } = parameters.Aggregate(1, (n, p) => n * p.Values.Length);
}

/// <summary>A rotation deformer's key (<c>AffineEnt</c>, type <c>0x45</c>): its origin, scale, rotation in degrees and,
/// from format version 10, its two reflect flags.</summary>
public readonly record struct MocAffine(float OriginX, float OriginY, float ScaleX, float ScaleY, float RotationDegrees,
                                        bool ReflectX, bool ReflectY);

/// <summary>A deformer (<c>IBaseData</c>): its id, the id of the deformer it sits in (<c>DST_BASE</c> for the canvas),
/// its keys and, from format version 10, its opacity at each pivot (null before).</summary>
public abstract class MocDeformer(string id, string targetId, MocPivots pivots, float[]? pivotOpacity)
{
    public string Id { get; } = id;
    public string TargetId { get; } = targetId;
    public MocPivots Pivots { get; } = pivots;
    public IReadOnlyList<float>? PivotOpacity { get; } = pivotOpacity;
}

/// <summary>A rotation deformer (<c>BDAffine</c>, type <c>0x44</c>): an affine key for each pivot.</summary>
public sealed class MocRotationDeformer(string id, string targetId, MocPivots pivots, MocAffine[] affines,
                                        float[]? pivotOpacity) : MocDeformer(id, targetId, pivots, pivotOpacity)
{
    public IReadOnlyList<MocAffine> Affines { get; } = affines;
}

/// <summary>A warp deformer (<c>BDBoxGrid</c>, type <c>0x41</c>): a grid of <see cref="Columns"/> by
/// <see cref="Rows"/> cells, so (columns + 1) × (rows + 1) points, x then y, for each pivot, row by row: point
/// (column, row) is at <c>row × (columns + 1) + column</c>. The file gives the rows first.</summary>
public sealed class MocWarpDeformer(string id, string targetId, int columns, int rows, MocPivots pivots,
                                    float[][] pivotPoints, float[]? pivotOpacity)
    : MocDeformer(id, targetId, pivots, pivotOpacity)
{
    public int Columns { get; } = columns;
    public int Rows { get; } = rows;
    public IReadOnlyList<float[]> PivotPoints { get; } = pivotPoints;
}

/// <summary>How a mesh lands on the frame: option bits 1 to 4 of a <c>DDTexture</c>.</summary>
public enum MocBlend { Normal = 0, Additive = 1, Multiply = 2 }

/// <summary>An art mesh (<c>DDTexture</c>, type <c>0x46</c>): its id and its deformer's, its keys, its draw order
/// (the average and each pivot's), its opacity at each pivot, its texture number, its triangles (three point indices
/// each), its points at each pivot (x then y), its texture coordinates (u then v) and its option flags.</summary>
public sealed class MocMesh(string id, string targetId, MocPivots pivots, int averageDrawOrder, int[] pivotDrawOrder,
                            float[] pivotOpacity, int texture, int pointCount, int[] indices, float[][] pivotPoints,
                            float[] uvs, int option, int optionValue)
{
    public string Id { get; } = id;
    public string TargetId { get; } = targetId;
    public MocPivots Pivots { get; } = pivots;
    public int AverageDrawOrder { get; } = averageDrawOrder;
    public IReadOnlyList<int> PivotDrawOrder { get; } = pivotDrawOrder;
    public IReadOnlyList<float> PivotOpacity { get; } = pivotOpacity;
    public int Texture { get; } = texture;
    public int PointCount { get; } = pointCount;
    /// <summary>Three point indices a triangle.</summary>
    public IReadOnlyList<int> Indices { get; } = indices;
    public IReadOnlyList<float[]> PivotPoints { get; } = pivotPoints;
    public IReadOnlyList<float> Uvs { get; } = uvs;
    /// <summary>The option flags (format version 8 and later; 0 before).</summary>
    public int Option { get; } = option;
    /// <summary>The int that follows the flags when their bit 0 is set, else 0.</summary>
    public int OptionValue { get; } = optionValue;
    public MocBlend Blend => (MocBlend)((Option >> 1) & 0xf);
}

/// <summary>A part (<c>PartsData</c>, type <c>0x85</c>): its two leading bits, its id, its deformers, its meshes,
/// and its parent part index (-1 for root parts and all Cubism 2 models).</summary>
public sealed class MocPart(bool firstBit, bool secondBit, string id, MocDeformer[] deformers, MocMesh[] meshes,
                            int parentPartIndex = -1)
{
    /// <summary>The part's first bit, which the port does not read.</summary>
    public bool FirstBit { get; } = firstBit;
    /// <summary>The part's second bit, its visible bit: its opacity starts at 1 when set, else at 0
    /// (<c>live2d_PartsData_init@0x4c9f50</c>).</summary>
    public bool SecondBit { get; } = secondBit;
    public string Id { get; } = id;
    public IReadOnlyList<MocDeformer> Deformers { get; } = deformers;
    public IReadOnlyList<MocMesh> Meshes { get; } = meshes;
    /// <summary>The index of the parent part in <see cref="MocModel.Parts"/>, or -1 for root / Cubism 2.</summary>
    public int ParentPartIndex { get; } = parentPartIndex;
}

/// <summary>A model (<c>ModelImpl</c>, type <c>0x88</c> for Cubism 2, or <c>.MOC3</c> for Cubism 3/4): its format
/// version, parameters, parts, canvas size, and optional Cubism 3/4 canvas-transform parameters.</summary>
public sealed class MocModel(int version, MocParameter[] parameters, MocPart[] parts, int canvasWidth, int canvasHeight,
                             bool isCubism3 = false, float pixelsPerUnit = 1f, float originX = 0f, float originY = 0f,
                             bool reverseYCoordinate = false)
{
    public int Version { get; } = version;
    public IReadOnlyList<MocParameter> Parameters { get; } = parameters;
    public IReadOnlyList<MocPart> Parts { get; } = parts;
    public int CanvasWidth { get; } = canvasWidth;
    public int CanvasHeight { get; } = canvasHeight;
    public bool IsCubism3 { get; } = isCubism3;
    public float PixelsPerUnit { get; } = pixelsPerUnit;
    public float OriginX { get; } = originX;
    public float OriginY { get; } = originY;
    public bool ReverseYCoordinate { get; } = reverseYCoordinate;
}
