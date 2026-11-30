using System.Buffers.Binary;
using System.Text;

namespace Ome.Engine.Tests;

/// <summary>Writes Live2D Cubism 2 <c>.MOC</c> object streams for the tests (live2d design §5): the game's models cannot
/// enter the repository, so each test builds its own. It writes the layout <c>MocReader</c> reads, which is native's
/// (docs/engine-re.md, "4.60B's Live2D").</summary>
internal sealed class MocTestWriter(int version = 10)
{
    private readonly List<byte> _bytes = new();

    public int Version { get; } = version;

    /// <summary>The whole file: <c>moc</c>, the version, the stream and, from version 8, the end marker.</summary>
    public byte[] File(Action<MocTestWriter> model, bool endMarker = true)
    {
        _bytes.Clear();
        _bytes.AddRange("moc"u8.ToArray());
        _bytes.Add((byte)Version);
        model(this);
        if (Version >= 8 && endMarker) Int(unchecked((int)0x88888888));
        return _bytes.ToArray();
    }

    public void Byte(byte value) => _bytes.Add(value);

    public void Num(int value)
    {
        if (value < 0x80) { _bytes.Add((byte)value); return; }
        if (value < 0x4000) { _bytes.Add((byte)(0x80 | (value >> 7))); _bytes.Add((byte)(value & 0x7f)); return; }
        _bytes.Add((byte)(0x80 | (value >> 14)));
        _bytes.Add((byte)(0x80 | ((value >> 7) & 0x7f)));
        _bytes.Add((byte)(value & 0x7f));
    }

    public void Int(int value)
    {
        Span<byte> b = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(b, value);
        _bytes.AddRange(b.ToArray());
    }

    public void Float(float value)
    {
        Span<byte> b = stackalloc byte[4];
        BinaryPrimitives.WriteSingleBigEndian(b, value);
        _bytes.AddRange(b.ToArray());
    }

    public void Double(double value)
    {
        Span<byte> b = stackalloc byte[8];
        BinaryPrimitives.WriteDoubleBigEndian(b, value);
        _bytes.AddRange(b.ToArray());
    }

    public void Bool(bool value) => _bytes.Add(value ? (byte)1 : (byte)0);

    // ---- Objects ----

    public void Null() => Num(0);

    public void Ref(int index)
    {
        Num(0x21);
        Int(index);
    }

    public void String(string value)
    {
        Num(1);
        byte[] bytes = Encoding.Latin1.GetBytes(value);
        Num(bytes.Length);
        _bytes.AddRange(bytes);
    }

    /// <summary>A typed id: <c>0x32</c> DrawDataID, <c>0x33</c> BaseDataID, <c>0x3c</c> ParamID, <c>0x86</c>
    /// PartsDataID.</summary>
    public void Id(int kind, string value)
    {
        Num(kind);
        byte[] bytes = Encoding.Latin1.GetBytes(value);
        Num(bytes.Length);
        _bytes.AddRange(bytes);
    }

    public void BaseId(string value) => Id(0x33, value);
    public void DrawId(string value) => Id(0x32, value);
    public void ParamId(string value) => Id(0x3c, value);
    public void PartsId(string value) => Id(0x86, value);

    public void Array(params Action[] items)
    {
        Num(0xf);
        Num(items.Length);
        foreach (Action item in items) item();
    }

    public void IntArrayObject(params int[] values)
    {
        Num(0x19);
        Num(values.Length);
        foreach (int value in values) Int(value);
    }

    public void FloatArrayObject(params float[] values)
    {
        Num(0x1b);
        Num(values.Length);
        foreach (float value in values) Float(value);
    }

    /// <summary>A bare float array (readFloatArray: a count, then the values, no type).</summary>
    public void FloatArray(params float[] values)
    {
        Num(values.Length);
        foreach (float value in values) Float(value);
    }

    public void IntArray(params int[] values)
    {
        Num(values.Length);
        foreach (int value in values) Int(value);
    }

    // ---- Classes ----

    public void Model(Action parameters, Action parts, int canvasWidth, int canvasHeight)
    {
        Num(0x88);
        Num(0x89);
        parameters();
        parts();
        Int(canvasWidth);
        Int(canvasHeight);
    }

    public void ParamDef(string id, float minimum, float maximum, float defaultValue)
    {
        Num(0x83);
        Float(minimum);
        Float(maximum);
        Float(defaultValue);
        ParamId(id);
    }

    /// <summary>A pivot manager of the parameters and their pivot values.</summary>
    public void Pivots(params (string Parameter, float[] Values)[] parameters)
    {
        Num(0x42);
        Array(parameters.Select(p => (Action)(() =>
        {
            Num(0x43);
            ParamId(p.Parameter);
            Int(p.Values.Length);
            FloatArrayObject(p.Values);
        })).ToArray());
    }

    public void Affine(float originX, float originY, float scaleX, float scaleY, float rotation, bool reflectX = false,
                       bool reflectY = false)
    {
        Num(0x45);
        Float(originX);
        Float(originY);
        Float(scaleX);
        Float(scaleY);
        Float(rotation);
        if (Version >= 10)
        {
            Bool(reflectX);
            Bool(reflectY);
        }
    }

    public void Rotation(string id, string target, Action pivots, Action[] affines, float[]? opacity = null)
    {
        Num(0x44);
        BaseId(id);
        BaseId(target);
        pivots();
        Array(affines);
        if (Version >= 10) FloatArray(opacity ?? Enumerable.Repeat(1f, affines.Length).ToArray());
    }

    public void Warp(string id, string target, int columns, int rows, Action pivots, float[][] points,
                     float[]? opacity = null)
    {
        Num(0x41);
        BaseId(id);
        BaseId(target);
        Int(rows);
        Int(columns);
        pivots();
        Array(points.Select(p => (Action)(() => FloatArrayObject(p))).ToArray());
        if (Version >= 10) FloatArray(opacity ?? Enumerable.Repeat(1f, points.Length).ToArray());
    }

    public void Mesh(string id, string target, Action pivots, int averageDrawOrder, int[] drawOrder, float[] opacity,
                     int texture, int pointCount, int[] indices, float[][] points, float[] uvs, int option = 0x20,
                     int optionValue = 0)
    {
        Num(0x46);
        DrawId(id);
        BaseId(target);
        pivots();
        Int(averageDrawOrder);
        IntArray(drawOrder);
        FloatArray(opacity);
        Int(texture);
        Int(pointCount);
        Int(indices.Length / 3);
        IntArrayObject(indices);
        Array(points.Select(p => (Action)(() => FloatArrayObject(p))).ToArray());
        FloatArrayObject(uvs);
        if (Version >= 8)
        {
            Int(option);
            if ((option & 1) != 0) Int(optionValue);
        }
    }

    /// <summary>A part: its two leading bits (one byte, most significant first), its id, its deformers and meshes.
    /// </summary>
    public void Part(string id, bool firstBit, bool secondBit, Action deformers, Action meshes)
    {
        Num(0x85);
        Byte((byte)((firstBit ? 0x80 : 0) | (secondBit ? 0x40 : 0)));
        PartsId(id);
        deformers();
        meshes();
    }
}
