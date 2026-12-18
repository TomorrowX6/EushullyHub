using System.Buffers.Binary;
using System.Text;

namespace Ome.Engine.Moc;

/// <summary>A <c>.MOC</c> the reader refuses, with the byte offset where it stopped, or -1 for a model whose stream read
/// but whose objects do not fit together.</summary>
public sealed class MocFormatException(string message, long offset)
    : FormatException(offset < 0 ? message : $"{message} (at byte 0x{offset:x})")
{
    public long Offset { get; } = offset;
}

/// <summary>
/// The reader for Live2D Cubism 2 model files (<c>.MOC</c>), as AGE 4.60B's linked runtime reads them
/// (live2d_moc_load@0x4bd560, live2d_BReader_readObject@0x4c7220 and each class's readV2; docs/engine-re.md, "4.60B's
/// Live2D").
/// </summary>
/// <remarks>
/// <para>A file is <c>moc</c>, a version byte (at most 10), one object stream holding the model and, from version 8,
/// the int <c>0x88888888</c>. Numbers are big-endian. Each object starts with its type, a number of up to four bytes of
/// seven bits each, most significant first. Every object but a back reference (type <c>0x21</c>, an index into the
/// objects read so far) is added to that table once read, its contents first; a null is added too.</para>
/// <para>Types 2 to 9, <c>0x12</c> to <c>0x14</c>, <c>0x18</c>, <c>0x1c</c> and an unknown type below <c>0x30</c>
/// are refused, as native throws on them. <c>Arrays2D</c> (<c>0x17</c>), whose layout was not read, and a model class
/// the runtime does not make, are refused too; neither is in any model of the format's games the project has.</para>
/// </remarks>
public static class MocReader
{
    /// <summary>The highest format version the runtime reads (live2d_moc_load@0x4bd560).</summary>
    public const int MaxVersion = 10;

    private const uint EndMarker = 0x88888888;

    /// <summary>Read <paramref name="bytes"/> as a model; <paramref name="name"/> names it in a refusal.</summary>
    public static MocModel Read(ReadOnlySpan<byte> bytes, string name = "model") => Read(bytes, name, out _);

    /// <summary>Read <paramref name="bytes"/> as a model, with <paramref name="consumed"/> the bytes read, the end
    /// marker's included. Native's load reads nothing after the marker and does not look at what follows, so a reader
    /// that runs stops there too; the installed-game gate checks that a model ends with it.</summary>
    public static MocModel Read(ReadOnlySpan<byte> bytes, string name, out int consumed)
    {
        if (bytes.Length < 4 || bytes[0] != (byte)'m' || bytes[1] != (byte)'o' || bytes[2] != (byte)'c')
            throw new MocFormatException($"{name} is not a .MOC: it does not start with \"moc\"", 0);
        int version = bytes[3];
        if (version > MaxVersion)
            throw new MocFormatException($"{name} has format version {version}; the runtime reads up to {MaxVersion}", 3);
        var stream = new Stream(bytes.ToArray(), version, name) { Position = 4 };
        if (stream.ReadObject() is not RawModel raw)
            throw new MocFormatException($"{name}'s stream does not hold a model", 4);
        if (version >= 8 && stream.ReadUInt() != EndMarker)
            throw new MocFormatException($"{name} lacks the end marker 0x88888888", stream.Position - 4);
        consumed = stream.Position;
        return raw.Build(version, name);
    }

    // ---- The object stream (live2d_BReader_*) ----

    private sealed record Id(int Kind, string Value);

    private sealed class Stream(byte[] data, int version, string name)
    {
        private const int MaxDepth = 64;
        private readonly List<object?> _table = new();
        private int _bitPosition, _bitByte;
        private int _depth;

        public int Position;
        public int Version { get; } = version;
        public string Name { get; } = name;

        public MocFormatException Error(string message) => new($"{Name}: {message}", Position);

        private void Need(int count)
        {
            if (count < 0 || Position > data.Length - count) throw Error("the file ends inside an object");
        }

        private byte Byte()
        {
            Need(1);
            return data[Position++];
        }

        // live2d_BReader_readNum@0x4c1000: up to four bytes, seven bits each, most significant first.
        public int ReadNum()
        {
            int value = 0;
            for (int i = 0; i < 4; i++)
            {
                byte b = Byte();
                if (b < 0x80) return (value << 7) | b;
                value = (value << 7) | (b & 0x7f);
            }
            throw Error("a number runs past four bytes");
        }

        public int ReadInt()
        {
            _bitPosition = 0;
            Need(4);
            int value = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(Position));
            Position += 4;
            return value;
        }

        public uint ReadUInt() => unchecked((uint)ReadInt());

        public float ReadFloat()
        {
            _bitPosition = 0;
            Need(4);
            float value = BinaryPrimitives.ReadSingleBigEndian(data.AsSpan(Position));
            Position += 4;
            return value;
        }

        private double ReadDouble()
        {
            _bitPosition = 0;
            Need(8);
            double value = BinaryPrimitives.ReadDoubleBigEndian(data.AsSpan(Position));
            Position += 8;
            return value;
        }

        public bool ReadBoolean()
        {
            _bitPosition = 0;
            return Byte() != 0;
        }

        // live2d_BReader_readBit@0x4c6e30: the bits of one byte, most significant first; any other read starts a new
        // byte for the next bit.
        public bool ReadBit()
        {
            if (_bitPosition == 0 || _bitPosition == 8)
            {
                _bitByte = Byte();
                _bitPosition = 0;
            }
            bool bit = ((_bitByte >> (7 - _bitPosition)) & 1) != 0;
            _bitPosition++;
            return bit;
        }

        private string ReadString()
        {
            _bitPosition = 0;
            int length = ReadNum();
            Need(length);
            // Native interns ids by their bytes; one character a byte keeps them apart as it does.
            string value = Encoding.Latin1.GetString(data, Position, length);
            Position += length;
            return value;
        }

        private int[] ReadInts(int count)
        {
            if (count < 0) throw Error($"an array of {count} entries");
            if (count > (data.Length - Position) / 4) throw Error("the file ends inside an object");
            var values = new int[count];
            for (int i = 0; i < count; i++) values[i] = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(Position + i * 4));
            Position += count * 4;
            return values;
        }

        private float[] ReadFloats(int count)
        {
            if (count < 0) throw Error($"an array of {count} entries");
            if (count > (data.Length - Position) / 4) throw Error("the file ends inside an object");
            var values = new float[count];
            for (int i = 0; i < count; i++) values[i] = BinaryPrimitives.ReadSingleBigEndian(data.AsSpan(Position + i * 4));
            Position += count * 4;
            return values;
        }

        // live2d_BReader_readIntArray@0x4c14e0 and live2d_BReader_readFloatArray@0x4c1660: a count, then the values.
        public int[] ReadIntArray()
        {
            _bitPosition = 0;
            return ReadInts(ReadNum());
        }

        public float[] ReadFloatArray()
        {
            _bitPosition = 0;
            return ReadFloats(ReadNum());
        }

        // live2d_BReader_readObject@0x4c7220.
        public object? ReadObject()
        {
            if (_depth >= MaxDepth)
                throw Error($"object nesting exceeds maximum depth {MaxDepth}");
            _depth++;
            try
            {
                _bitPosition = 0;
                int start = Position;
                int type = ReadNum();
                if (type == 0x21)
                {
                    int index = ReadInt();
                    if (index < 0 || index >= _table.Count) throw Error($"a back reference to object {index} of {_table.Count}");
                    return _table[index];
                }
                object? value = type switch
                {
                    0 or 0x10 => null,
                    1 => ReadString(),
                    10 => new RawColor(ReadInt()),
                    0xb => new RawDoubles([ReadDouble(), ReadDouble(), ReadDouble(), ReadDouble()]),
                    0xc => new RawFloats([ReadFloat(), ReadFloat(), ReadFloat(), ReadFloat()]),
                    0xd => new RawDoubles([ReadDouble(), ReadDouble()]),
                    0xe => new RawFloats([ReadFloat(), ReadFloat()]),
                    0xf => ReadArray(),
                    0x11 => new RawDoubles([ReadDouble(), ReadDouble(), ReadDouble(), ReadDouble(), ReadDouble(),
                                            ReadDouble()]),
                    0x15 => new RawInts(ReadInts(4)),
                    0x16 => new RawInts(ReadInts(2)),
                    0x19 => ReadInts(ReadNum()),
                    0x1a => ReadDoubleArray(),
                    0x1b => ReadFloats(ReadNum()),
                    0x32 or 0x33 or 0x3c or 0x86 => new Id(type, ReadString()),
                    >= 0x30 => ReadClass(type, start),
                    0x17 => throw new MocFormatException($"{Name}: an Arrays2D (type 0x17), which the runtime does not read",
                                                         start),
                    _ => throw new MocFormatException($"{Name}: object type 0x{type:x}, which native refuses", start),
                };
                _table.Add(value);
                return value;
            }
            finally
            {
                _depth--;
            }
        }

        private object?[] ReadArray()
        {
            int count = ReadNum();
            if (count < 0) throw Error($"an array of {count} entries");
            Need(count);
            var items = new object?[count];
            for (int i = 0; i < count; i++) items[i] = ReadObject();
            return items;
        }

        private double[] ReadDoubleArray()
        {
            int count = ReadNum();
            if (count < 0) throw Error($"an array of {count} entries");
            if (count > (data.Length - Position) / 8) throw Error("the file ends inside an object");
            var values = new double[count];
            for (int i = 0; i < count; i++) values[i] = ReadDouble();
            return values;
        }

        // live2d_breader_create_serializable@0x4ca280, then the class's readV2.
        private object ReadClass(int type, int start) => type switch
        {
            0x41 => RawWarp.Read(this),
            0x42 => new RawPivotManager(ReadObject()),
            0x43 => new RawParamPivots(ReadObject(), ReadInt(), ReadObject()),
            0x44 => RawRotation.Read(this),
            0x45 => RawAffine.Read(this),
            0x46 => RawMesh.Read(this),
            0x83 => new RawParamDef(ReadFloat(), ReadFloat(), ReadFloat(), ReadObject()),
            0x85 => RawPart.Read(this),
            0x88 => new RawModel(ReadObject(), ReadObject(), ReadInt(), ReadInt()),
            0x89 => new RawParamDefSet(ReadObject()),
            _ => throw new MocFormatException($"{Name}: model class 0x{type:x}, which the runtime does not make", start),
        };
    }

    // ---- What the stream holds, before the model is built from it ----

    private sealed record RawColor(int Argb);
    private sealed record RawDoubles(double[] Values);
    private sealed record RawFloats(float[] Values);
    private sealed record RawInts(int[] Values);
    private sealed record RawPivotManager(object? Parameters);
    private sealed record RawParamPivots(object? Parameter, int Count, object? Values);
    private sealed record RawParamDef(float Minimum, float Maximum, float Default, object? Id);
    private sealed record RawParamDefSet(object? Parameters);

    // live2d_AffineEnt_readV2@0x4cc960.
    private sealed record RawAffine(MocAffine Value)
    {
        public static RawAffine Read(Stream s)
        {
            float originX = s.ReadFloat(), originY = s.ReadFloat(), scaleX = s.ReadFloat(), scaleY = s.ReadFloat();
            float rotation = s.ReadFloat();
            bool reflectX = false, reflectY = false;
            if (s.Version >= 10)
            {
                reflectX = s.ReadBoolean();
                reflectY = s.ReadBoolean();
            }
            return new(new MocAffine(originX, originY, scaleX, scaleY, rotation, reflectX, reflectY));
        }
    }

    // live2d_BDAffine_readV2@0x4ccb10: IBaseData (live2d_IBaseData_readV2@0x4cf010), the pivots, the affine keys and,
    // from version 10, each pivot's opacity (live2d_IBaseData_readPivotOpacity@0x4cf0c0).
    private sealed record RawRotation(object? Id, object? Target, object? Pivots, object? Affines, float[]? Opacity)
    {
        public static RawRotation Read(Stream s)
        {
            object? id = s.ReadObject(), target = s.ReadObject(), pivots = s.ReadObject(), affines = s.ReadObject();
            return new(id, target, pivots, affines, s.Version >= 10 ? s.ReadFloatArray() : null);
        }
    }

    // live2d_BDBoxGrid_readV2@0x4cedf0: IBaseData, the rows (+0x18, the y divisions) and columns (+0x14, the x
    // divisions), the pivots, each pivot's grid points and, from version 10, each pivot's opacity.
    private sealed record RawWarp(object? Id, object? Target, int Columns, int Rows, object? Pivots, object? Points,
                                  float[]? Opacity)
    {
        public static RawWarp Read(Stream s)
        {
            object? id = s.ReadObject(), target = s.ReadObject();
            int rows = s.ReadInt(), columns = s.ReadInt();
            object? pivots = s.ReadObject(), points = s.ReadObject();
            return new(id, target, columns, rows, pivots, points, s.Version >= 10 ? s.ReadFloatArray() : null);
        }
    }

    // live2d_DDTexture_readV2@0x4c8a60 after live2d_IDrawData_readV2@0x4c9e20.
    private sealed record RawMesh(object? Id, object? Target, object? Pivots, int AverageDrawOrder, int[] DrawOrder,
                                  float[] Opacity, int Texture, int Points, int Polygons, object? Indices,
                                  object? PivotPoints, object? Uvs, int Option, int OptionValue)
    {
        public static RawMesh Read(Stream s)
        {
            object? id = s.ReadObject(), target = s.ReadObject(), pivots = s.ReadObject();
            int average = s.ReadInt();
            int[] drawOrder = s.ReadIntArray();
            float[] opacity = s.ReadFloatArray();
            int texture = s.ReadInt(), points = s.ReadInt(), polygons = s.ReadInt();
            object? indices = s.ReadObject(), pivotPoints = s.ReadObject(), uvs = s.ReadObject();
            int option = 0, optionValue = 0;
            if (s.Version >= 8)
            {
                option = s.ReadInt();
                if ((option & 1) != 0) optionValue = s.ReadInt();
            }
            return new(id, target, pivots, average, drawOrder, opacity, texture, points, polygons, indices, pivotPoints,
                       uvs, option, optionValue);
        }
    }

    // live2d_PartsData_readV2@0x4c9ef0: two bits, the id, the deformers and the meshes.
    private sealed record RawPart(bool FirstBit, bool SecondBit, object? Id, object? Deformers, object? Meshes)
    {
        public static RawPart Read(Stream s)
        {
            bool first = s.ReadBit(), second = s.ReadBit();
            return new(first, second, s.ReadObject(), s.ReadObject(), s.ReadObject());
        }
    }

    // live2d_ModelImpl_readV2@0x4c6080.
    private sealed record RawModel(object? ParamDefSet, object? Parts, int CanvasWidth, int CanvasHeight)
    {
        public MocModel Build(int version, string name)
        {
            var b = new Builder(name);
            MocParameter[] parameters = b.Array(b.As<RawParamDefSet>(ParamDefSet, "the parameter set").Parameters,
                                                "the parameters", b.Parameter);
            MocPart[] parts = b.Array(Parts, "the parts", b.Part);
            return new MocModel(version, parameters, parts, CanvasWidth, CanvasHeight);
        }
    }

    // Turns the raw objects into the model's types, refusing a field of the wrong type.
    private sealed class Builder(string name)
    {
        private MocFormatException Error(string message) => new($"{name}: {message}", -1);

        public T As<T>(object? value, string what) where T : class
            => value as T ?? throw Error($"{what} is {Describe(value)}, not a {typeof(T).Name}");

        private static string Describe(object? value) => value is null ? "null" : value.GetType().Name;

        public TOut[] Array<TOut>(object? value, string what, Func<object?, string, TOut> item)
        {
            if (value is null) return [];
            object?[] items = As<object?[]>(value, what);
            var result = new TOut[items.Length];
            for (int i = 0; i < items.Length; i++) result[i] = item(items[i], $"{what}[{i}]");
            return result;
        }

        private string IdOf(object? value, string what) => As<Id>(value, what).Value;

        private float[] FloatsOf(object? value, string what) => As<float[]>(value, what);

        public MocParameter Parameter(object? value, string what)
        {
            RawParamDef def = As<RawParamDef>(value, what);
            return new MocParameter(IdOf(def.Id, what + "'s id"), def.Minimum, def.Maximum, def.Default);
        }

        private MocPivots Pivots(object? value, string what)
        {
            RawPivotManager manager = As<RawPivotManager>(value, what);
            return new MocPivots(Array(manager.Parameters, what, (item, itemWhat) =>
            {
                RawParamPivots pivots = As<RawParamPivots>(item, itemWhat);
                float[] values = FloatsOf(pivots.Values, itemWhat + "'s values");
                if (pivots.Count != values.Length)
                    throw Error($"{itemWhat} counts {pivots.Count} pivots and holds {values.Length}");
                return new MocParameterPivots(IdOf(pivots.Parameter, itemWhat + "'s parameter"), values);
            }));
        }

        private void CheckPivotCount(int have, MocPivots pivots, string what)
        {
            if (have != pivots.PivotCount) throw Error($"{what} has {have} keys for {pivots.PivotCount} pivots");
        }

        public MocPart Part(object? value, string what)
        {
            RawPart part = As<RawPart>(value, what);
            return new MocPart(part.FirstBit, part.SecondBit, IdOf(part.Id, what + "'s id"),
                               Array(part.Deformers, what + "'s deformers", Deformer),
                               Array(part.Meshes, what + "'s meshes", Mesh));
        }

        private MocDeformer Deformer(object? value, string what)
        {
            switch (value)
            {
                case RawRotation r:
                {
                    MocPivots pivots = Pivots(r.Pivots, what + "'s pivots");
                    MocAffine[] affines = Array(r.Affines, what + "'s keys", (a, w) => As<RawAffine>(a, w).Value);
                    CheckPivotCount(affines.Length, pivots, what);
                    if (r.Opacity is { } o) CheckPivotCount(o.Length, pivots, what + "'s opacity");
                    return new MocRotationDeformer(IdOf(r.Id, what + "'s id"), IdOf(r.Target, what + "'s target"), pivots,
                                                   affines, r.Opacity);
                }
                case RawWarp w:
                {
                    MocPivots pivots = Pivots(w.Pivots, what + "'s pivots");
                    float[][] points = Array(w.Points, what + "'s points", FloatsOf);
                    CheckPivotCount(points.Length, pivots, what);
                    if (w.Columns < 1 || w.Rows < 1)
                        throw Error($"{what}'s grid of {w.Columns} by {w.Rows} must be at least 1 by 1");
                    long expectedVertices = ((long)w.Columns + 1L) * ((long)w.Rows + 1L);
                    if (expectedVertices > int.MaxValue / 2)
                        throw Error($"{what}'s grid of {w.Columns} by {w.Rows} overflows Int32");
                    int expected = (int)(expectedVertices * 2L);
                    if (points.Any(p => p.Length != expected))
                        throw Error($"{what}'s grid of {w.Columns} by {w.Rows} does not have {expected} values a key");
                    if (w.Opacity is { } o) CheckPivotCount(o.Length, pivots, what + "'s opacity");
                    return new MocWarpDeformer(IdOf(w.Id, what + "'s id"), IdOf(w.Target, what + "'s target"), w.Columns,
                                               w.Rows, pivots, points, w.Opacity);
                }
                default:
                    throw Error($"{what} is {Describe(value)}, not a deformer");
            }
        }

        private MocMesh Mesh(object? value, string what)
        {
            RawMesh m = As<RawMesh>(value, what);
            if (m.Polygons < 0 || (long)m.Polygons * 3L > int.MaxValue)
                throw Error($"{what} has invalid triangle count {m.Polygons}");
            if (m.Points < 0 || (long)m.Points * 2L > int.MaxValue)
                throw Error($"{what} has invalid point count {m.Points}");
            MocPivots pivots = Pivots(m.Pivots, what + "'s pivots");
            CheckPivotCount(m.DrawOrder.Length, pivots, what + "'s draw order");
            CheckPivotCount(m.Opacity.Length, pivots, what + "'s opacity");
            int[] indices = As<int[]>(m.Indices, what + "'s indices");
            int expectedIndices = m.Polygons * 3;
            if (indices.Length != expectedIndices)
                throw Error($"{what} has {indices.Length} indices for {m.Polygons} triangles");
            // Native keeps the indices as 16-bit values (live2d_BReader_readObject's flag bit 0).
            for (int i = 0; i < indices.Length; i++)
            {
                indices[i] = (ushort)indices[i];
                if (indices[i] >= m.Points) throw Error($"{what}'s index {indices[i]} is past its {m.Points} points");
            }
            float[][] points = Array(m.PivotPoints, what + "'s points", FloatsOf);
            CheckPivotCount(points.Length, pivots, what + "'s points");
            int expectedCoords = m.Points * 2;
            if (points.Any(p => p.Length != expectedCoords)) throw Error($"{what}'s keys do not hold {m.Points} points");
            float[] uvs = FloatsOf(m.Uvs, what + "'s texture coordinates");
            if (uvs.Length != expectedCoords) throw Error($"{what} has {uvs.Length / 2} texture coordinates for {m.Points} points");
            return new MocMesh(IdOf(m.Id, what + "'s id"), IdOf(m.Target, what + "'s target"), pivots, m.AverageDrawOrder,
                               m.DrawOrder, m.Opacity, m.Texture, m.Points, indices, points, uvs, m.Option, m.OptionValue);
        }
    }
}
