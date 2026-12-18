namespace Ome.Engine.Moc;

/// <summary>A mesh as one update leaves it to be drawn: its points (x, y in canvas units, y down), its opacity (the
/// deformers' times its part's times its own), the texture it samples and whether its counter-clockwise triangles are
/// culled.</summary>
public readonly record struct MocMeshDraw(MocMesh Mesh, float[] Points, float Opacity, int Texture, bool Culling);

/// <summary>
/// One model's state as it is drawn (native's <c>ALive2DModel</c> and its <c>ModelContext</c>;
/// docs/superpowers/specs/2026-11-29-live2d-design.md §2.3, §3.1): its parameters, which motions write and keep from
/// draw to draw (AGE saves and restores none), its parts' opacities, and the evaluation of the model at them.
/// </summary>
/// <remarks>Native skips a keyed object whose parameters did not change since the last update and keeps what it
/// computed; the port evaluates every object at each update, which gives the same values, and keeps each buffer from
/// update to update where native leaves one unwritten.</remarks>
public sealed partial class MocPose
{
    private const string BaseTarget = "DST_BASE";

    private readonly Deformer[] _deformers;
    private readonly Mesh[] _meshes;
    private readonly float[] _partOpacity;
    private readonly float[] _effectivePartOpacity;
    private readonly Dictionary<string, int> _partIndices;
    private readonly bool _hasPartHierarchy;
    private readonly int[] _order;
    private readonly MeshOrderComparer _orderComparer;
    private readonly List<MocMeshDraw> _draws = new();
    private float[] _lastParameters = [];
    private long[] _paramGen = [];
    private bool _dirty = true;
    private bool _initialized;
    private long _poseGeneration;

    /// <summary><c>live2d_ModelContext_init@0x4c5050</c>: the parts in file order, their deformers sorted so each comes
    /// after the one it sits in (one whose target is in no part is dropped: never updated and no one's parent), each
    /// part's meshes, and the model's parameters at their defaults.</summary>
    public MocPose(MocModel model)
    {
        Model = model;
        Parameters = new MocParameters(model.Parameters);
        _partOpacity = model.Parts.Select(part => part.SecondBit ? 1f : 0f).ToArray();
        _effectivePartOpacity = new float[model.Parts.Count];
        _partIndices = new Dictionary<string, int>(model.Parts.Count, StringComparer.Ordinal);
        for (int part = 0; part < model.Parts.Count; part++)
            _partIndices[model.Parts[part].Id] = part;
        _hasPartHierarchy = model.Parts.Any(part => part.ParentPartIndex >= 0);

        var pending = new List<MocDeformer?>();
        var meshes = new List<(MocMesh Mesh, int Part)>();
        for (int part = 0; part < model.Parts.Count; part++)
        {
            pending.AddRange(model.Parts[part].Deformers);
            foreach (MocMesh mesh in model.Parts[part].Meshes) meshes.Add((mesh, part));
        }
        var sorted = new List<MocDeformer>();
        for (bool added = true; added;)
        {
            added = false;
            for (int i = 0; i < pending.Count; i++)
            {
                if (pending[i] is not { } deformer) continue;
                if (!IsBase(deformer.TargetId) && sorted.FindLastIndex(d => d.Id == deformer.TargetId) < 0) continue;
                sorted.Add(deformer);
                pending[i] = null;
                added = true;
            }
        }
        // The keyed objects resolve their parameters in the order of native's first update.
        _deformers = new Deformer[sorted.Count];
        for (int i = 0; i < sorted.Count; i++)
        {
            int parent = IsBase(sorted[i].TargetId) ? -1 : sorted.FindLastIndex(d => d.Id == sorted[i].TargetId);
            _deformers[i] = sorted[i] switch
            {
                MocRotationDeformer rotation => new Rotation(rotation, new Keys(rotation.Pivots, Parameters), parent),
                MocWarpDeformer warp => new Warp(warp, new Keys(warp.Pivots, Parameters), parent),
                _ => throw new InvalidOperationException($"unknown deformer {sorted[i].GetType().Name}"),
            };
        }
        _meshes = meshes.Select(m => new Mesh(m.Mesh, m.Part, new Keys(m.Mesh.Pivots, Parameters),
                                              IsBase(m.Mesh.TargetId) ? -1 : sorted.FindLastIndex(d => d.Id == m.Mesh.TargetId),
                                              !IsBase(m.Mesh.TargetId), model.Version, model.IsCubism3)).ToArray();
        _order = new int[_meshes.Length];
        _orderComparer = new MeshOrderComparer(_meshes);
    }

    public MocModel Model { get; }

    public MocParameters Parameters { get; }

    /// <summary>The meshes the last <see cref="Update"/> left to draw, in draw order.</summary>
    public IReadOnlyList<MocMeshDraw> Draws => _draws;

    /// <summary>Monotonically incremented whenever <see cref="Update"/> actually recomputes the pose.</summary>
    public long PoseGeneration => _poseGeneration;

    internal int DeformerInterpolateCount { get; private set; }
    internal int DeformerTransformCount { get; private set; }
    internal int MeshInterpolateCount { get; private set; }
    internal int MeshTransformCount { get; private set; }

    internal bool TryGetPartIndex(string id, out int index) => _partIndices.TryGetValue(id, out index);

    internal float GetPartOpacityByIndex(int index) => _partOpacity[index];

    internal void SetPartOpacityByIndex(int index, float opacity)
    {
        if (System.BitConverter.SingleToInt32Bits(_partOpacity[index]) != System.BitConverter.SingleToInt32Bits(opacity))
        {
            _partOpacity[index] = opacity;
            _dirty = true;
        }
    }

    /// <summary>Current opacity of the part of that id, or 1 when unknown (last matching part wins).</summary>
    public float GetPartOpacity(string id)
        => _partIndices.TryGetValue(id, out int part) ? _partOpacity[part] : 1f;

    /// <summary>A part's opacity: 1 for a part the file marks visible, else 0 (<c>live2d_PartsData_init@0x4c9f50</c>);
    /// op 0x351 writes it, unclamped (<c>live2d_ModelContext_setPartsOpacity@0x4c4440</c>). An unknown part does
    /// nothing; of two parts of one id the last is written.</summary>
    public void SetPartOpacity(string id, float opacity)
    {
        if (_partIndices.TryGetValue(id, out int part))
            SetPartOpacityByIndex(part, opacity);
    }

    /// <summary><c>live2d_ModelContext_update@0x4c4c40</c> and the mesh walk of <c>draw@0x4c4320</c>: each deformer in
    /// order, then each mesh, interpolated at the parameters and transformed; then the meshes to draw, sorted by their
    /// draw order, ties in part and mesh order.</summary>
    public void Update()
    {
        int paramCount = Parameters.Count;
        bool anyParamChanged = !_initialized || _lastParameters.Length != paramCount;
        if (!anyParamChanged)
        {
            for (int i = 0; i < paramCount; i++)
            {
                if (System.BitConverter.SingleToInt32Bits(Parameters[i])
                    != System.BitConverter.SingleToInt32Bits(_lastParameters[i]))
                {
                    anyParamChanged = true;
                    break;
                }
            }
            if (!anyParamChanged && !_dirty) return;
        }

        _poseGeneration++;
        long gen = _poseGeneration;
        if (!_initialized)
        {
            _lastParameters = new float[paramCount];
            _paramGen = new long[paramCount];
            for (int i = 0; i < paramCount; i++)
            {
                _lastParameters[i] = Parameters[i];
                _paramGen[i] = gen;
            }
            _initialized = true;
        }
        else
        {
            int prevCount = _lastParameters.Length;
            if (prevCount != paramCount)
            {
                System.Array.Resize(ref _lastParameters, paramCount);
                System.Array.Resize(ref _paramGen, paramCount);
                for (int i = prevCount; i < paramCount; i++)
                {
                    _lastParameters[i] = Parameters[i];
                    _paramGen[i] = gen;
                }
            }
            int sharedCount = System.Math.Min(prevCount, paramCount);
            for (int i = 0; i < sharedCount; i++)
            {
                float cur = Parameters[i];
                if (System.BitConverter.SingleToInt32Bits(cur)
                    != System.BitConverter.SingleToInt32Bits(_lastParameters[i]))
                {
                    _lastParameters[i] = cur;
                    _paramGen[i] = gen;
                }
            }
        }
        _dirty = false;

        int partCount = _partOpacity.Length;
        if (_hasPartHierarchy)
        {
            for (int p = 0; p < partCount; p++)
            {
                float op = _partOpacity[p];
                int cur = Model.Parts[p].ParentPartIndex;
                int depth = 0;
                while ((uint)cur < (uint)partCount && depth < partCount)
                {
                    op *= _partOpacity[cur];
                    cur = Model.Parts[cur].ParentPartIndex;
                    depth++;
                }
                _effectivePartOpacity[p] = op;
            }
        }
        else if (partCount > 0)
        {
            System.Array.Copy(_partOpacity, _effectivePartOpacity, partCount);
        }

        // Propagate dirty parameters down the topologically-sorted deformer hierarchy using monotonic generations.
        // Any deformer whose own parameters and ancestor deformers are clean keeps its cached interpolated & transformed state.
        long[] paramGen = _paramGen;
        for (int d = 0; d < _deformers.Length; d++)
        {
            Deformer deformer = _deformers[d];
            bool interpStale = deformer.InterpGen == 0 || ParamsNewerThan(deformer.Keys.Parameter, paramGen, deformer.InterpGen);
            if (interpStale)
            {
                deformer.SetupInterpolate(this);
                deformer.InterpGen = gen;
                DeformerInterpolateCount++;
            }
            bool transformStale = deformer.TransformGen == 0
                || deformer.InterpGen > deformer.TransformGen
                || (deformer.Parent >= 0 && _deformers[deformer.Parent].TransformGen > deformer.TransformGen);
            if (transformStale)
            {
                deformer.SetupTransform(this);
                deformer.TransformGen = gen;
                DeformerTransformCount++;
            }
        }

        int visibleCount = 0;
        for (int i = 0; i < _meshes.Length; i++)
        {
            Mesh mesh = _meshes[i];
            float partOpacity = _effectivePartOpacity[mesh.Part];
            if (partOpacity <= 0f) continue;
            Deformer? parent = mesh.InDeformer && mesh.Parent >= 0 ? _deformers[mesh.Parent] : null;
            if (parent != null && (parent.Outside || parent.TotalOpacity <= 0f)) continue;
            if (mesh.InterpGen == 0 || ParamsNewerThan(mesh.Keys.Parameter, paramGen, mesh.InterpGen))
            {
                mesh.SetupInterpolate(this);
                mesh.InterpGen = gen;
                MeshInterpolateCount++;
            }
            if (mesh.Outside || mesh.Opacity <= 0f) continue;
            bool transformStale = mesh.TransformGen == 0
                || mesh.InterpGen > mesh.TransformGen
                || (parent != null && parent.TransformGen > mesh.TransformGen);
            if (transformStale)
            {
                mesh.SetupTransform(this);
                mesh.TransformGen = gen;
                MeshTransformCount++;
            }
            if (!mesh.Available) continue;
            // live2d_DDTexture_draw@0x4c87b0: (the deformers' × the part's) × its own; skip invisible draws.
            float opacity = mesh.BaseOpacity * partOpacity * mesh.Opacity;
            if (opacity <= 0f) continue;
            if (mesh.OutputGen == 0 || mesh.TransformGen > mesh.OutputGen)
            {
                mesh.UpdateOutputPoints(this);
                mesh.OutputGen = gen;
            }
            mesh.EffectiveOpacity = opacity;
            _order[visibleCount++] = i;
        }

        // A stable sort: native files the meshes into draw-order buckets in mesh order.
        if (visibleCount > 1)
            System.Array.Sort(_order, 0, visibleCount, _orderComparer);
        _draws.Clear();
        for (int k = 0; k < visibleCount; k++)
        {
            Mesh mesh = _meshes[_order[k]];
            int texture = mesh.Data.Texture < 0 ? 1 : mesh.Data.Texture;
            _draws.Add(new MocMeshDraw(mesh.Data, mesh.PointsToDraw, mesh.EffectiveOpacity, texture, mesh.Culling));
        }
    }

    private static bool ParamsNewerThan(int[] paramIndices, long[] paramGen, long sinceGen)
    {
        for (int i = 0; i < paramIndices.Length; i++)
        {
            int idx = paramIndices[i];
            if ((uint)idx < (uint)paramGen.Length && paramGen[idx] > sinceGen)
                return true;
        }
        return false;
    }

    private sealed class MeshOrderComparer(Mesh[] meshes) : IComparer<int>
    {
        public int Compare(int a, int b)
        {
            int cmp = meshes[a].DrawOrder.CompareTo(meshes[b].DrawOrder);
            return cmp != 0 ? cmp : a.CompareTo(b);
        }
    }

    private static bool IsBase(string target) => target.Length == 0 || target == BaseTarget;

    // IBaseContext: the outside, available, total scale and opacities a deformer's update leaves.
    private abstract class Deformer(Keys keys, int parent, float[]? pivotOpacity)
    {
        public readonly Keys Keys = keys;
        /// <summary>The sorted deformer it sits in, or -1 for the canvas.</summary>
        public readonly int Parent = parent;
        public readonly float[]? PivotOpacity = pivotOpacity;
        public bool Outside, Available = true;
        public float TotalScale = 1f, InterpolatedOpacity = 1f, TotalOpacity = 1f;
        public long InterpGen, TransformGen;

        public abstract void SetupInterpolate(MocPose pose);
        public abstract void SetupTransform(MocPose pose);
        /// <summary>Points (x, y) from <paramref name="source"/> into <paramref name="destination"/>, which may be the
        /// same array.</summary>
        public abstract void Transform(float[] source, float[] destination, int count);

        // live2d_IBaseData_interpolateOpacity@0x4cf050, on the pivots Locate has just placed.
        protected void InterpolateOpacity(MocPose pose, int n)
            => InterpolatedOpacity = PivotOpacity == null ? 1f : pose.InterpolateFloat(PivotOpacity, n);
    }

    // DDTexture and its context.
    private sealed class Mesh
    {
        public readonly MocMesh Data;
        public readonly int Part;
        public readonly Keys Keys;
        /// <summary>The sorted deformer it sits in, -1 for the canvas or for a deformer that is in no part.</summary>
        public readonly int Parent;
        public readonly bool InDeformer, Culling;
        public readonly float[] Interpolated, Transformed;
        public readonly float[]? OutputPoints;
        public int DrawOrder;
        public float Opacity, BaseOpacity = 1f, EffectiveOpacity;
        public bool Outside, Available = true;
        public long InterpGen, TransformGen, OutputGen;

        public Mesh(MocMesh data, int part, Keys keys, int parent, bool inDeformer, int version, bool isCubism3)
        {
            Data = data;
            Part = part;
            Keys = keys;
            Parent = parent;
            InDeformer = inDeformer;
            // +0x44: 1 from the constructor, 0 when option bit 5 is set (options exist from version 8).
            Culling = version < 8 || (data.Option & 0x20) == 0;
            Interpolated = new float[2 * data.PointCount];
            Transformed = inDeformer ? new float[2 * data.PointCount] : Interpolated;
            OutputPoints = isCubism3 ? new float[2 * data.PointCount] : null;
        }

        public float[] PointsToDraw => OutputPoints ?? Transformed;

        // live2d_DDTexture_setupInterpolate@0x4c85a0 (and IDrawData's): the draw order sets outside; an outside mesh
        // keeps its opacity and points.
        public void SetupInterpolate(MocPose pose)
        {
            bool outside = false;
            int n = pose.Locate(Keys, ref outside);
            Outside = outside;
            if (Outside) return;
            Opacity = pose.InterpolateFloat(Data.PivotOpacity, n);
            if (Opacity <= 0f) return;
            DrawOrder = pose.InterpolateInt(Data.PivotDrawOrder, n);
            pose.InterpolatePoints(Data.PivotPoints, Data.PointCount, n, Interpolated);
        }

        // live2d_DDTexture_setupTransform@0x4c8bc0: into its deformer, which hides it while that deformer is outside
        // (the deformer's own availability is not tested). A deformer that is in no part leaves it drawn from points
        // never written, as native logs each frame.
        public void SetupTransform(MocPose pose)
        {
            if (Outside || !InDeformer || Parent < 0) return;
            Deformer deformer = pose._deformers[Parent];
            if (deformer.Outside) Available = false;
            else
            {
                deformer.Transform(Interpolated, Transformed, Data.PointCount);
                Available = true;
            }
            BaseOpacity = deformer.TotalOpacity;
        }

        // Cubism 3/4 vertices are evaluated in model unit space and projected into canvas pixel space into a
        // dedicated OutputPoints buffer so Interpolated/Transformed are never mutated in place.
        public void UpdateOutputPoints(MocPose pose)
        {
            if (OutputPoints == null || Outside || !Available) return;
            MocModel model = pose.Model;
            float ppu = model.PixelsPerUnit;
            float ox = model.OriginX;
            float oy = model.OriginY;
            float[] src = Transformed;
            float[] dst = OutputPoints;
            int n = Data.PointCount;
            if (model.ReverseYCoordinate)
            {
                for (int i = 0; i < n; i++)
                {
                    int k = i << 1;
                    dst[k] = ox + src[k] * ppu;
                    dst[k + 1] = oy - src[k + 1] * ppu;
                }
            }
            else
            {
                for (int i = 0; i < n; i++)
                {
                    int k = i << 1;
                    dst[k] = ox + src[k] * ppu;
                    dst[k + 1] = oy + src[k + 1] * ppu;
                }
            }
        }
    }
}
