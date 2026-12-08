namespace Ome.Engine.Moc;

// The pivot manager and the three interpolators (live2d design §2.3; docs/engine-re.md, "4.60B's Live2D"). Native's
// x87 runs at single precision, so each float operation here is one of native's, in its order, rounded to a float.
// From five interpolating parameters every interpolator sums even and odd corners apart, adds the two, then adds the
// tail it keeps for an odd count, which is 0 here and turns a -0 into +0.
public sealed partial class MocPose
{
    private const float PivotEpsilon = 1e-4f;   // 0x52f184

    // One keyed object's pivots with its parameters resolved, as native's ParamPivots caches them (+0x10). Resolving
    // adds a parameter the model lacks (getParamIndex), as native's first update does.
    private sealed class Keys(MocPivots pivots, MocParameters parameters)
    {
        public readonly MocPivots Pivots = pivots;
        public readonly int[] Parameter = pivots.Parameters.Select(p => parameters.IndexOf(p.ParameterId)).ToArray();
    }

    // The pivot manager's scratch (ModelContext +0x50, +0xd4): each parameter's lower pivot and t, the corners'
    // linear pivot indices and the interpolating parameters' t, in order.
    private int[] _lower = new int[4], _corner = new int[2];
    private float[] _parameterT = new float[4], _t = new float[1];
    private float[][] _cornerPoints = new float[64][];

    /// <summary><c>live2d_PivotManager_calcPivotValue@0x4cab10</c> and <c>calcPivotIndexies@0x4cad50</c>: where each
    /// parameter lies among its pivots, and the 2^n corners of the n parameters that lie between two. Sets
    /// <paramref name="outside"/>, never clears it, when a parameter lies outside its pivots.</summary>
    private int Locate(Keys keys, ref bool outside)
    {
        IReadOnlyList<MocParameterPivots> pivots = keys.Pivots.Parameters;
        if (_lower.Length < pivots.Count)
        {
            _lower = new int[pivots.Count];
            _parameterT = new float[pivots.Count];
        }
        int n = 0;
        for (int p = 0; p < pivots.Count; p++)
        {
            float v = Parameters[keys.Parameter[p]];
            float[] values = pivots[p].Values;
            int c = values.Length;
            int index;
            float t = 0f;
            if (c < 1) index = 0;                       // native throws on the index -1 it leaves; no file has it
            else if (c == 1)
            {
                index = 0;
                if (!Model.IsCubism3 && (v <= values[0] - PivotEpsilon || v >= values[0] + PivotEpsilon)) outside = true;
            }
            else if (v < values[0] - PivotEpsilon)
            {
                index = 0;
                if (!Model.IsCubism3) outside = true;
            }
            else if (v < values[0] + PivotEpsilon) index = 0;
            else
            {
                index = c - 1;
                bool found = false;
                for (int i = 1; i < c; i++)
                {
                    if (!(v < values[i] + PivotEpsilon)) continue;
                    if (v > values[i] - PivotEpsilon) index = i;
                    else
                    {
                        index = i - 1;
                        t = (v - values[i - 1]) / (values[i] - values[i - 1]);
                        n++;
                    }
                    found = true;
                    break;
                }
                if (!found && !Model.IsCubism3) outside = true;
            }
            _lower[p] = index;
            _parameterT[p] = t;
        }

        int corners = 1 << n;
        if (_corner.Length < corners) _corner = new int[corners];
        if (_t.Length < n) _t = new float[n];
        System.Array.Clear(_corner, 0, corners);
        int multiplier = 1, bit = 1, k = 0;
        for (int p = 0; p < pivots.Count; p++)
        {
            int index = _lower[p];
            if (_parameterT[p] == 0f)
                for (int j = 0; j < corners; j++) _corner[j] += index * multiplier;
            else
            {
                for (int j = 0; j < corners; j++) _corner[j] += ((j / bit & 1) != 0 ? index + 1 : index) * multiplier;
                _t[k++] = _parameterT[p];
                bit *= 2;
            }
            multiplier *= pivots[p].Values.Length;
        }
        return n;
    }

    /// <summary><c>live2d_interpolate_int@0x4caf40</c>, the draw order: each stage truncated.</summary>
    private int InterpolateInt(IReadOnlyList<int> values, int n)
    {
        if (n < 1) return values[_corner[0]];
        if (n <= 4)
        {
            // Pairs along t0, then the results' pairs along t1, and so on, each truncated (ftol).
            Span<int> stage = stackalloc int[16];
            for (int j = 0; j < 1 << n; j++) stage[j] = values[_corner[j]];
            for (int k = 0, count = 1 << n; k < n; k++, count >>= 1)
                for (int j = 0; j < count / 2; j++)
                {
                    int a = stage[2 * j], b = stage[2 * j + 1];
                    stage[j] = (int)((b - a) * _t[k] + a);
                }
            return stage[0];
        }
        float even = 0f, odd = 0f;
        for (int j = 0; j < 1 << n; j++)
        {
            float term = Weight(j, n) * values[_corner[j]];
            if ((j & 1) == 0) even += term;
            else odd += term;
        }
        return (int)((odd + even) + 0f);
    }

    /// <summary><c>live2d_interpolate_float@0x4cb570</c>, the opacities.</summary>
    private float InterpolateFloat(IReadOnlyList<float> values, int n)
    {
        float A(int j) => values[_corner[j]];
        float Pair(int j) => A(j) + (A(j + 1) - A(j)) * _t[0];
        switch (n)
        {
            case < 1: return A(0);
            case 1: return Pair(0);
            case 2: return (1f - _t[1]) * Pair(0) + _t[1] * Pair(2);
            case 3:
            {
                float u1 = 1f - _t[1];
                return (1f - _t[2]) * (u1 * Pair(0) + _t[1] * Pair(2)) + _t[2] * (u1 * Pair(4) + _t[1] * Pair(6));
            }
            case 4:
            {
                float u1 = 1f - _t[1], u2 = 1f - _t[2];
                float Three(int b) => u2 * (u1 * Pair(b) + _t[1] * Pair(b + 2)) + _t[2] * (u1 * Pair(b + 4) + _t[1] * Pair(b + 6));
                return (1f - _t[3]) * Three(0) + _t[3] * Three(8);
            }
            default:
            {
                float even = 0f, odd = 0f;
                for (int j = 0; j < 1 << n; j++)
                {
                    float term = Weight(j, n) * A(j);
                    if ((j & 1) == 0) even += term;
                    else odd += term;
                }
                return (odd + even) + 0f;
            }
        }
    }

    /// <summary><c>live2d_interpolate_points@0x4cba60</c>: <paramref name="count"/> points (x, y) from the pivots'
    /// arrays into <paramref name="destination"/>.</summary>
    private void InterpolatePoints(IReadOnlyList<float[]> pivotPoints, int count, int n, float[] destination)
    {
        if (n < 1)
        {
            System.Array.Copy(pivotPoints[_corner[0]], destination, 2 * count);
            return;
        }
        if (n == 1)
        {
            float[] p0 = pivotPoints[_corner[0]], p1 = pivotPoints[_corner[1]];
            float t0 = _t[0], u0 = 1f - t0;
            for (int i = 0; i < 2 * count; i++) destination[i] = p1[i] * t0 + p0[i] * u0;
            return;
        }
        if (n == 2)
        {
            float[] p0 = pivotPoints[_corner[0]], p1 = pivotPoints[_corner[1]];
            float[] p2 = pivotPoints[_corner[2]], p3 = pivotPoints[_corner[3]];
            float t0 = _t[0], t1 = _t[1];
            float w0 = (1f - t1) * (1f - t0), w1 = (1f - t1) * t0, w2 = (1f - t0) * t1, w3 = t1 * t0;
            // Native sums from the last corner down.
            for (int i = 0; i < 2 * count; i++)
                destination[i] = ((p3[i] * w3 + p2[i] * w2) + p1[i] * w1) + p0[i] * w0;
            return;
        }
        if (n == 3)
        {
            float t0 = _t[0], t1 = _t[1], t2 = _t[2], u0 = 1f - t0, u1 = 1f - t1, u2 = 1f - t2;
            // Each weight's products in native's order, and the sum from the last corner down.
            float w0 = u2 * u1 * u0, w1 = u2 * u1 * t0, w2 = u2 * u0 * t1, w3 = u2 * t1 * t0;
            float w4 = u1 * u0 * t2, w5 = u1 * t2 * t0, w6 = u0 * t2 * t1, w7 = t0 * (t1 * t2);
            float[] p0 = pivotPoints[_corner[0]], p1 = pivotPoints[_corner[1]], p2 = pivotPoints[_corner[2]];
            float[] p3 = pivotPoints[_corner[3]], p4 = pivotPoints[_corner[4]], p5 = pivotPoints[_corner[5]];
            float[] p6 = pivotPoints[_corner[6]], p7 = pivotPoints[_corner[7]];
            for (int i = 0; i < 2 * count; i++)
                destination[i] = ((((((p7[i] * w7 + p6[i] * w6) + p5[i] * w5) + p4[i] * w4) + p3[i] * w3) + p2[i] * w2)
                    + p1[i] * w1) + p0[i] * w0;
            return;
        }
        if (n == 4)
        {
            // Nested: pairs along t0, their pairs along t1, and so on.
            float t0 = _t[0], t1 = _t[1], t2 = _t[2], t3 = _t[3];
            float u0 = 1f - t0, u1 = 1f - t1, u2 = 1f - t2, u3 = 1f - t3;
            int[] c = _corner;
            float[] p0, p1, p2, p3, p4, p5, p6, p7, p8, p9, p10, p11, p12, p13, p14, p15;
            if (pivotPoints is float[][] raw)
            {
                p0 = raw[c[0]]; p1 = raw[c[1]]; p2 = raw[c[2]]; p3 = raw[c[3]];
                p4 = raw[c[4]]; p5 = raw[c[5]]; p6 = raw[c[6]]; p7 = raw[c[7]];
                p8 = raw[c[8]]; p9 = raw[c[9]]; p10 = raw[c[10]]; p11 = raw[c[11]];
                p12 = raw[c[12]]; p13 = raw[c[13]]; p14 = raw[c[14]]; p15 = raw[c[15]];
            }
            else
            {
                p0 = pivotPoints[c[0]]; p1 = pivotPoints[c[1]]; p2 = pivotPoints[c[2]]; p3 = pivotPoints[c[3]];
                p4 = pivotPoints[c[4]]; p5 = pivotPoints[c[5]]; p6 = pivotPoints[c[6]]; p7 = pivotPoints[c[7]];
                p8 = pivotPoints[c[8]]; p9 = pivotPoints[c[9]]; p10 = pivotPoints[c[10]]; p11 = pivotPoints[c[11]];
                p12 = pivotPoints[c[12]]; p13 = pivotPoints[c[13]]; p14 = pivotPoints[c[14]]; p15 = pivotPoints[c[15]];
            }
            int total = 2 * count;
            for (int i = 0; i < total; i++)
            {
                float two0 = (p0[i] * u0 + p1[i] * t0) * u1 + (p2[i] * u0 + p3[i] * t0) * t1;
                float two4 = (p4[i] * u0 + p5[i] * t0) * u1 + (p6[i] * u0 + p7[i] * t0) * t1;
                float three0 = two0 * u2 + two4 * t2;
                float two8 = (p8[i] * u0 + p9[i] * t0) * u1 + (p10[i] * u0 + p11[i] * t0) * t1;
                float two12 = (p12[i] * u0 + p13[i] * t0) * u1 + (p14[i] * u0 + p15[i] * t0) * t1;
                float three8 = two8 * u2 + two12 * t2;
                destination[i] = three0 * u3 + three8 * t3;
            }
            return;
        }
        // Five or more: each corner's weight times its points, even and odd corners summed apart, as the other
        // interpolators do.
        int corners = 1 << n;
        if (_cornerPoints.Length < corners) _cornerPoints = new float[corners][];
        float[][] cornerPts = _cornerPoints;
        int[] cornerIdx = _corner;
        if (pivotPoints is float[][] rawPts)
        {
            for (int j = 0; j < corners; j++) cornerPts[j] = rawPts[cornerIdx[j]];
        }
        else
        {
            for (int j = 0; j < corners; j++) cornerPts[j] = pivotPoints[cornerIdx[j]];
        }
        Span<float> weights = corners <= 64 ? stackalloc float[corners] : new float[corners];
        for (int j = 0; j < corners; j++) weights[j] = Weight(j, n);
        int len = 2 * count;
        for (int i = 0; i < len; i++)
        {
            float even = 0f, odd = 0f;
            for (int j = 0; j < corners; j++)
            {
                float term = cornerPts[j][i] * weights[j];
                if ((j & 1) == 0) even += term;
                else odd += term;
            }
            destination[i] = (odd + even) + 0f;
        }
    }

    // A corner's weight: the product over the interpolating parameters of t or 1 - t, stored as a float.
    private float Weight(int corner, int n)
    {
        float w = 1f;
        for (int k = 0; k < n; k++) w *= (corner >> k & 1) != 0 ? _t[k] : 1f - _t[k];
        return w;
    }
}
