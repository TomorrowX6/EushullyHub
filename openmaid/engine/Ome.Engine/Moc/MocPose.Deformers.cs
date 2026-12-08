namespace Ome.Engine.Moc;

// The rotation deformer (BDAffine) and the warp deformer (BDBoxGrid) (live2d design §2.3; docs/engine-re.md, "4.60B's
// Live2D"). Float operations are native's, in its order; sin, cos and atan2 stay unrounded until the next operation,
// as the x87 keeps them, which doubles stand in for.
public sealed partial class MocPose
{
    private sealed class Rotation(MocRotationDeformer data, Keys keys, int parent)
        : Deformer(keys, parent, data.PivotOpacity as float[] ?? data.PivotOpacity?.ToArray())
    {
        private const float DegreesToRadians = 0.017453292f;   // 0x52f1b0
        private const float RadiansToDegrees = 57.29578f;      // 0x52f1b4

        private MocAffine _interpolated;
        private MocAffine? _transformed;                        // +0x24: only under another deformer
        private readonly float[] _point = new float[2], _probe = new float[2];

        // live2d_BDAffine_setupInterpolate@0x4ccfb0: each field linearly between the corners' keys (the rotation in
        // degrees, unwrapped); the reflect flags are the first corner's. Fused across all 5 fields with zero delegates.
        public override void SetupInterpolate(MocPose pose)
        {
            bool outside = false;
            int n = pose.Locate(Keys, ref outside);
            Outside = outside;
            InterpolateOpacity(pose, n);
            IReadOnlyList<MocAffine> keys = data.Affines;
            int[] c = pose._corner;
            float[] t = pose._t;
            switch (n)
            {
                case 0:
                    _interpolated = keys[c[0]];
                    return;
                case 1:
                {
                    MocAffine a0 = keys[c[0]], a1 = keys[c[1]];
                    _interpolated = BlendLinear(in a0, in a1, t[0]);
                    return;
                }
                case 2:
                {
                    _interpolated = BlendTwo(keys, c, 0, t[0], t[1]);
                    return;
                }
                case 3:
                {
                    _interpolated = BlendThree(keys, c, 0, t[0], t[1], t[2]);
                    return;
                }
                case 4:
                {
                    MocAffine lo = BlendThree(keys, c, 0, t[0], t[1], t[2]);
                    MocAffine hi = BlendThree(keys, c, 8, t[0], t[1], t[2]);
                    _interpolated = BlendWeighted(in lo, in hi, t[3]);
                    return;
                }
                default:
                {
                    // As the interpolators do: even and odd corners summed apart, then the two, then native's tail
                    // for an odd count (always 0 here; it turns a -0 into +0).
                    int corners = 1 << n;
                    float evenOx = 0f, oddOx = 0f;
                    float evenOy = 0f, oddOy = 0f;
                    float evenSx = 0f, oddSx = 0f;
                    float evenSy = 0f, oddSy = 0f;
                    float evenRot = 0f, oddRot = 0f;
                    MocAffine first = keys[c[0]];
                    for (int j = 0; j < corners; j++)
                    {
                        float w = pose.Weight(j, n);
                        MocAffine a = keys[c[j]];
                        if ((j & 1) == 0)
                        {
                            evenOx += w * a.OriginX;
                            evenOy += w * a.OriginY;
                            evenSx += w * a.ScaleX;
                            evenSy += w * a.ScaleY;
                            evenRot += w * a.RotationDegrees;
                        }
                        else
                        {
                            oddOx += w * a.OriginX;
                            oddOy += w * a.OriginY;
                            oddSx += w * a.ScaleX;
                            oddSy += w * a.ScaleY;
                            oddRot += w * a.RotationDegrees;
                        }
                    }
                    _interpolated = new MocAffine(
                        (oddOx + evenOx) + 0f,
                        (oddOy + evenOy) + 0f,
                        (oddSx + evenSx) + 0f,
                        (oddSy + evenSy) + 0f,
                        (oddRot + evenRot) + 0f,
                        first.ReflectX, first.ReflectY);
                    return;
                }
            }
        }

        private static MocAffine BlendLinear(in MocAffine a, in MocAffine b, float t) => new(
            (b.OriginX - a.OriginX) * t + a.OriginX,
            (b.OriginY - a.OriginY) * t + a.OriginY,
            (b.ScaleX - a.ScaleX) * t + a.ScaleX,
            (b.ScaleY - a.ScaleY) * t + a.ScaleY,
            (b.RotationDegrees - a.RotationDegrees) * t + a.RotationDegrees,
            a.ReflectX, a.ReflectY);

        private static MocAffine BlendWeighted(in MocAffine lo, in MocAffine hi, float t)
        {
            float u = 1f - t;
            return new(
                hi.OriginX * t + lo.OriginX * u,
                hi.OriginY * t + lo.OriginY * u,
                hi.ScaleX * t + lo.ScaleX * u,
                hi.ScaleY * t + lo.ScaleY * u,
                hi.RotationDegrees * t + lo.RotationDegrees * u,
                lo.ReflectX, lo.ReflectY);
        }

        private static MocAffine BlendTwo(IReadOnlyList<MocAffine> keys, int[] c, int b, float t0, float t1)
        {
            MocAffine a0 = keys[c[b]], a1 = keys[c[b + 1]], a2 = keys[c[b + 2]], a3 = keys[c[b + 3]];
            MocAffine v01 = BlendLinear(in a0, in a1, t0);
            MocAffine v23 = BlendLinear(in a2, in a3, t0);
            return BlendLinear(in v01, in v23, t1);
        }

        private static MocAffine BlendThree(IReadOnlyList<MocAffine> keys, int[] c, int b, float t0, float t1, float t2)
        {
            MocAffine lo = BlendTwo(keys, c, b, t0, t1);
            MocAffine hi = BlendTwo(keys, c, b + 4, t0, t1);
            return BlendWeighted(in lo, in hi, t2);
        }

        // live2d_BDAffine_setupTransform@0x4cdb40: under another deformer, the origin goes through it and the
        // rotation turns by the angle that deformer gives a short probe from the origin; the scale multiplies its
        // total scale. Computed even when the parent is unavailable or outside; only the flag records it.
        public override void SetupTransform(MocPose pose)
        {
            Available = true;
            MocAffine e = _interpolated;
            if (Parent < 0)
            {
                TotalScale = e.ScaleX;
                TotalOpacity = InterpolatedOpacity;
                return;
            }
            Deformer parent = pose._deformers[Parent];
            float probe = parent is Rotation ? -10f : -0.1f;   // 0x52f0f4, 0x529294
            _point[0] = e.OriginX;
            _point[1] = e.OriginY;
            (float outX, float outY) = DirectionOnParent(parent, e.OriginX, e.OriginY, probe);
            float angle = AngleDifference(0f, probe, outX, outY);
            parent.Transform(_point, _point, 1);
            _transformed = new MocAffine(_point[0], _point[1], e.ScaleX, e.ScaleY,
                                         e.RotationDegrees - RadiansToDegrees * angle, e.ReflectX, e.ReflectY);
            TotalScale = e.ScaleX * parent.TotalScale;
            TotalOpacity = parent.TotalOpacity * InterpolatedOpacity;
            Available = parent.Available && !parent.Outside;
        }

        // live2d_BDAffine_getDirectionOnDst@0x4ccd40: the parent's image of a probe (0, s × probe) from the origin, s
        // from 1 down by tenths, either way, ten times. Native leaves the result unwritten when every probe lands on
        // the origin's image; the port takes the probe itself, no turn.
        private (float X, float Y) DirectionOnParent(Deformer parent, float x, float y, float probe)
        {
            _probe[0] = x;
            _probe[1] = y;
            parent.Transform(_probe, _probe, 1);
            float originX = _probe[0], originY = _probe[1];
            float s = 1f;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                float step = s * probe;
                _probe[0] = x + s * 0f;
                _probe[1] = y + step;
                parent.Transform(_probe, _probe, 1);
                float dx = _probe[0] - originX, dy = _probe[1] - originY;
                if (dx != 0f || dy != 0f) return (dx, dy);
                _probe[0] = x - s * 0f;
                _probe[1] = y - step;
                parent.Transform(_probe, _probe, 1);
                dx = _probe[0] - originX;
                dy = _probe[1] - originY;
                if (dx != 0f || dy != 0f) return (-dx, -dy);
                s *= 0.1f;
            }
            return (0f, probe);
        }

        // live2d_angle_diff@0x4cf190 and live2d_normalize_angle@0x4cf130: atan2(v1) - atan2(v2), one correction
        // into (-π, π], stored as a float.
        private static float AngleDifference(float x1, float y1, float x2, float y2)
        {
            float d = (float)(System.Math.Atan2(y1, x1) - System.Math.Atan2(y2, x2));
            if (d < -System.Math.PI) d = (float)(d + 2 * System.Math.PI);
            else if (d > System.Math.PI) d = (float)(d - 2 * System.Math.PI);
            return d;
        }

        // live2d_BDAffine_transformPoints@0x4ccc60: rotate by the key's rotation, scale by the total scale (the y
        // scale is never used), reflect, and move to the origin.
        public override void Transform(float[] source, float[] destination, int count)
        {
            MocAffine e = _transformed ?? _interpolated;
            float r = e.RotationDegrees * DegreesToRadians;
            double sin = System.Math.Sin(r), cos = System.Math.Cos(r);
            float scaleX = (e.ReflectX ? -1f : 1f) * TotalScale, scaleY = (e.ReflectY ? -1f : 1f) * TotalScale;
            float xx = (float)(scaleX * cos), xy = (float)(-scaleY * sin);
            float yx = (float)(scaleX * sin), yy = (float)(scaleY * cos);
            for (int i = 0; i < count; i++)
            {
                float x = source[2 * i], y = source[2 * i + 1];
                destination[2 * i] = x * xx + y * xy + e.OriginX;
                destination[2 * i + 1] = x * yx + y * yy + e.OriginY;
            }
        }
    }

    private sealed class Warp : Deformer
    {
        private readonly MocWarpDeformer _data;
        private readonly int _columns, _rows;
        private readonly float[] _interpolated;
        private readonly float[]? _transformed;                 // +0x24: only under another deformer

        public Warp(MocWarpDeformer data, Keys keys, int parent)
            : base(keys, parent, data.PivotOpacity as float[] ?? data.PivotOpacity?.ToArray())
        {
            _data = data;
            _columns = data.Columns;
            _rows = data.Rows;
            int points = (_columns + 1) * (_rows + 1);
            _interpolated = new float[2 * points];
            if (!IsBase(data.TargetId)) _transformed = new float[2 * points];
        }

        public override void SetupInterpolate(MocPose pose)
        {
            bool outside = false;
            int n = pose.Locate(Keys, ref outside);
            pose.InterpolatePoints(_data.PivotPoints, (_columns + 1) * (_rows + 1), n, _interpolated);
            Outside = outside;
            InterpolateOpacity(pose, n);
        }

        // setupTransform@0x4cee70: under an available deformer that is not outside, the grid goes through it; else
        // the warp is unavailable and keeps the grid it had.
        public override void SetupTransform(MocPose pose)
        {
            Available = true;
            if (_transformed == null)
            {
                TotalOpacity = InterpolatedOpacity;
                return;
            }
            Deformer? parent = Parent >= 0 ? pose._deformers[Parent] : null;
            if (parent is { Available: true, Outside: false })
            {
                TotalScale = parent.TotalScale;
                TotalOpacity = parent.TotalOpacity * InterpolatedOpacity;
                parent.Transform(_interpolated, _transformed, (_columns + 1) * (_rows + 1));
                Available = true;
            }
            else Available = false;
        }

        // live2d_BDBoxGrid_transform_points_impl@0x4ce040: a point in the unit square goes to its cell's two triangles;
        // one outside goes to the band between the grid and an affine fit of its corners at -2 and 3, or, beyond, to
        // the fit itself. A point in the square that misses its cell by rounding is left unwritten, as native leaves it.
        // Every sum and product is native's, in native's order (engine-re.md, "4.60B's Live2D").
        public override void Transform(float[] source, float[] destination, int count)
        {
            float[] g = _transformed ?? _interpolated;
            int w = _columns, h = _rows, stride = w + 1;
            float PX(int ix, int iy) => g[2 * (iy * stride + ix)];
            float PY(int ix, int iy) => g[2 * (iy * stride + ix) + 1];
            bool fitted = false;
            float ax = 0, ay = 0, bx = 0, by = 0, cx = 0, cy = 0;
            for (int i = 0; i < count; i++)
            {
                float x = source[2 * i], y = source[2 * i + 1];
                float xB = x * w, yA = y * h;
                if (0f <= xB && xB < w && 0f <= yA && yA < h)
                {
                    int ix = (int)xB, iy = (int)yA;
                    float tx = xB - ix, ty = yA - iy;
                    if (tx + ty < 1f)
                    {
                        float a = (1f - tx) - ty;
                        destination[2 * i] = (PX(ix, iy + 1) * ty + PX(ix + 1, iy) * tx) + PX(ix, iy) * a;
                        destination[2 * i + 1] = (PY(ix, iy + 1) * ty + PY(ix + 1, iy) * tx) + PY(ix, iy) * a;
                    }
                    else
                    {
                        float a = (tx - 1f) + ty, b = 1f - tx, c = 1f - ty;
                        destination[2 * i] = (PX(ix + 1, iy + 1) * a + PX(ix, iy + 1) * b) + PX(ix + 1, iy) * c;
                        destination[2 * i + 1] = (PY(ix + 1, iy + 1) * a + PY(ix, iy + 1) * b) + PY(ix + 1, iy) * c;
                    }
                    continue;
                }
                if (!fitted)
                {
                    float dx1 = PX(w, h) - PX(0, 0), dy1 = PY(w, h) - PY(0, 0);
                    float dx2 = PX(w, 0) - PX(0, h), dy2 = PY(w, 0) - PY(0, h);
                    ax = (dx1 + dx2) * 0.5f;
                    ay = (dy1 + dy2) * 0.5f;
                    bx = (dx1 - dx2) * 0.5f;
                    by = (dy1 - dy2) * 0.5f;
                    // Native sums the corners of x and of y in different orders.
                    cx = (((PX(w, 0) + PX(0, 0)) + PX(w, h)) + PX(0, h)) * 0.25f - (ax + bx) * 0.5f;
                    cy = (((PY(w, h) + PY(w, 0)) + PY(0, h)) + PY(0, 0)) * 0.25f - (ay + by) * 0.5f;
                    fitted = true;
                }
                if (x <= -2f || x >= 3f || y <= -2f || y >= 3f)
                {
                    destination[2 * i] = ax * x + bx * y + cx;
                    destination[2 * i + 1] = ay * x + by * y + cy;
                    continue;
                }
                if (Band(x, y, xB, yA, out float rx, out float ry))
                {
                    destination[2 * i] = rx;
                    destination[2 * i + 1] = ry;
                }
            }

            // The eight cells around the grid, each two triangles: the corner the lower triangle is taken from plus u
            // and v along its edges, or the opposite corner plus 1 - u and 1 - v. Each corner of the fit is computed in
            // its own order in native, kept here corner by corner.
            bool Band(float x, float y, float xB, float yA, out float rx, out float ry)
            {
                rx = ry = 0f;
                int xSide = x <= 0f ? -1 : x >= 1f ? 1 : 0, ySide = y <= 0f ? -1 : y >= 1f ? 1 : 0;
                if (xSide == 0 && ySide == 0) return false;
                float u, x0 = 0, x1 = 0, v, y0 = 0, y1 = 0;
                int ix = 0, iy = 0;
                if (xSide < 0) u = (x + 2f) * 0.5f;
                else if (xSide > 0) u = (x - 1f) * 0.5f;
                else
                {
                    ix = System.Math.Min((int)xB, w - 1);
                    u = xB - ix;
                    x0 = (float)ix / w;
                    x1 = (float)(ix + 1) / w;
                }
                if (ySide < 0) v = (y + 2f) * 0.5f;
                else if (ySide > 0) v = (y - 1f) * 0.5f;
                else
                {
                    iy = System.Math.Min((int)yA, h - 1);
                    v = yA - iy;
                    y0 = (float)iy / h;
                    y1 = (float)(iy + 1) / h;
                }
                (float X, float Y) P(int px, int py) => (PX(px, py), PY(px, py));
                // The fit at x = -2, c - (a + a), which native computes before it adds the y term.
                float lx = cx - (ax + ax), ly = cy - (ay + ay);
                // The cell's corners: (u, v) = (0, 0), (1, 0), (0, 1), (1, 1).
                (float X, float Y) c00, c10, c01, c11;
                switch (xSide, ySide)
                {
                    case (-1, -1):
                        c00 = (lx - (bx + bx), ly - (by + by));
                        c10 = (cx - (bx + bx), cy - (by + by));
                        c01 = (lx, ly);
                        c11 = P(0, 0);
                        break;
                    case (-1, 1):
                        c00 = (lx + bx, ly + by);
                        c10 = P(0, h);
                        c01 = (bx * 3f + lx, by * 3f + ly);
                        c11 = (bx * 3f + cx, by * 3f + cy);
                        break;
                    case (-1, 0):
                        c00 = (y0 * bx + lx, y0 * by + ly);
                        c10 = P(0, iy);
                        c01 = (y1 * bx + lx, y1 * by + ly);
                        c11 = P(0, iy + 1);
                        break;
                    case (1, -1):
                        c00 = ((ax + cx) - (bx + bx), (ay + cy) - (by + by));
                        c10 = ((ax * 3f + cx) - (bx + bx), (ay * 3f + cy) - (by + by));
                        c01 = P(w, 0);
                        c11 = (ax * 3f + cx, ay * 3f + cy);
                        break;
                    case (1, 1):
                        c00 = P(w, h);
                        c10 = ((ax * 3f + bx) + cx, (ay * 3f + by) + cy);
                        c01 = ((bx * 3f + ax) + cx, (by * 3f + ay) + cy);
                        c11 = ((ax * 3f + bx * 3f) + cx, (ay * 3f + by * 3f) + cy);
                        break;
                    case (1, 0):
                        c00 = P(w, iy);
                        c10 = ((y0 * bx + ax * 3f) + cx, (y0 * by + ay * 3f) + cy);
                        c01 = P(w, iy + 1);
                        c11 = ((y1 * bx + ax * 3f) + cx, (y1 * by + ay * 3f) + cy);
                        break;
                    case (0, -1):
                        c00 = ((x0 * ax + cx) - (bx + bx), (x0 * ay + cy) - (by + by));
                        c10 = ((x1 * ax + cx) - (bx + bx), (x1 * ay + cy) - (by + by));
                        c01 = P(ix, 0);
                        c11 = P(ix + 1, 0);
                        break;
                    default:
                        c00 = P(ix, h);
                        c10 = P(ix + 1, h);
                        c01 = ((x0 * ax + bx * 3f) + cx, (x0 * ay + by * 3f) + cy);
                        c11 = ((x1 * ax + bx * 3f) + cx, (x1 * ay + by * 3f) + cy);
                        break;
                }
                if (u + v <= 1f)
                {
                    rx = (u * (c10.X - c00.X) + v * (c01.X - c00.X)) + c00.X;
                    ry = (u * (c10.Y - c00.Y) + v * (c01.Y - c00.Y)) + c00.Y;
                }
                else
                {
                    rx = ((1f - v) * (c10.X - c11.X) + (1f - u) * (c01.X - c11.X)) + c11.X;
                    ry = ((1f - v) * (c10.Y - c11.Y) + (1f - u) * (c01.Y - c11.Y)) + c11.Y;
                }
                return true;
            }
        }
    }
}
