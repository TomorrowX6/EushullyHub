namespace Ome.Engine.Model;

/// <summary>Exact 2D projection of AGE's row-vector retained-object matrix. Native call order is anchored
/// one-shot scale/axis-angle rotation/translation, then separately anchored cyclic scale, cyclic rotation,
/// and cyclic translation.
/// The adjacent anchor translations cancel, yielding T(-a)*S*R1*T*Scycle*Rcycle*Tcycle*T(+a).
/// Z is projected away only afterward.</summary>
public static class Transform2DMath
{
    public static Affine2D Build(TransformState t, RotationCycleState cycle = default,
                                 ScaleCycleState scaleCycle = default,
                                 TranslationCycleState translationCycle = default)
    {
        bool hasRot1 = System.Math.Abs(t.RotationAngleDegrees) >= 1e-12;
        bool hasRot2 = cycle.Enabled && System.Math.Abs(cycle.AngleDegrees) >= 1e-12;

        // Fast path 1: non-rotated transforms (covers static sprites/UI, scale cycles, and translation cycles).
        // Exact algebra for T(-a) * S(sx,sy) * T(tx,ty) * [Scycle] * [Tcycle] * T(+a).
        if (!hasRot1 && !hasRot2)
        {
            if (!scaleCycle.Enabled && !translationCycle.Enabled && t.ScaleX == 1.0 && t.ScaleY == 1.0)
                return new(1.0, 0.0, 0.0, 1.0, t.TranslateX, t.TranslateY);
            double xx = t.ScaleX;
            double yy = t.ScaleY;
            double tx = (0.0 + (-t.AnchorX * t.ScaleX)) + t.TranslateX;
            double ty = (0.0 + (-t.AnchorY * t.ScaleY)) + t.TranslateY;
            if (scaleCycle.Enabled)
            {
                xx *= scaleCycle.ScaleX;
                yy *= scaleCycle.ScaleY;
                tx *= scaleCycle.ScaleX;
                ty *= scaleCycle.ScaleY;
            }
            if (translationCycle.Enabled)
            {
                tx += translationCycle.TranslateX;
                ty += translationCycle.TranslateY;
            }
            return new(xx, 0.0, 0.0, yy, tx + t.AnchorX, ty + t.AnchorY);
        }

        // Fast path 2: pure Z-axis 2D rotations (Z never couples into X/Y when active axes are (0, 0, +-z)).
        if ((!hasRot1 || (t.RotationAxisX == 0.0 && t.RotationAxisY == 0.0))
            && (!hasRot2 || (cycle.AxisX == 0.0 && cycle.AxisY == 0.0)))
        {
            double m11 = t.ScaleX, m12 = 0.0;
            double m21 = 0.0, m22 = t.ScaleY;
            double tx = 0.0 + (-t.AnchorX * t.ScaleX);
            double ty = 0.0 + (-t.AnchorY * t.ScaleY);
            if (hasRot1 && System.Math.Abs(t.RotationAxisZ) >= 1e-12)
            {
                double r1 = t.RotationAngleDegrees * System.Math.PI / 180.0;
                double c1 = System.Math.Cos(r1);
                double s1 = t.RotationAxisZ > 0.0 ? System.Math.Sin(r1) : -System.Math.Sin(r1);
                m11 = t.ScaleX * c1;
                m12 = t.ScaleX * s1;
                m21 = t.ScaleY * (-s1);
                m22 = t.ScaleY * c1;
                double ntx = (0.0 + tx * c1) + ty * (-s1);
                double nty = (0.0 + tx * s1) + ty * c1;
                tx = ntx;
                ty = nty;
            }
            tx += t.TranslateX;
            ty += t.TranslateY;
            if (scaleCycle.Enabled)
            {
                m11 *= scaleCycle.ScaleX;
                m12 *= scaleCycle.ScaleY;
                m21 *= scaleCycle.ScaleX;
                m22 *= scaleCycle.ScaleY;
                tx *= scaleCycle.ScaleX;
                ty *= scaleCycle.ScaleY;
            }
            if (hasRot2 && System.Math.Abs(cycle.AxisZ) >= 1e-12)
            {
                double r2 = cycle.AngleDegrees * System.Math.PI / 180.0;
                double c2 = System.Math.Cos(r2);
                double s2 = cycle.AxisZ > 0.0 ? System.Math.Sin(r2) : -System.Math.Sin(r2);
                double nm11 = (0.0 + m11 * c2) + m12 * (-s2);
                double nm12 = (0.0 + m11 * s2) + m12 * c2;
                double nm21 = (0.0 + m21 * c2) + m22 * (-s2);
                double nm22 = (0.0 + m21 * s2) + m22 * c2;
                double ntx = (0.0 + tx * c2) + ty * (-s2);
                double nty = (0.0 + tx * s2) + ty * c2;
                m11 = nm11; m12 = nm12;
                m21 = nm21; m22 = nm22;
                tx = ntx; ty = nty;
            }
            if (translationCycle.Enabled)
            {
                tx += translationCycle.TranslateX;
                ty += translationCycle.TranslateY;
            }
            return new(m11, m12, m21, m22, tx + t.AnchorX, ty + t.AnchorY);
        }

        Matrix3D m = Identity();
        m = Mul(in m, Translation(-t.AnchorX, -t.AnchorY, -t.AnchorZ));
        m = Mul(in m, Scale(t.ScaleX, t.ScaleY, t.ScaleZ));
        m = Mul(in m, AxisAngle(t.RotationAxisX, t.RotationAxisY, t.RotationAxisZ, t.RotationAngleDegrees));
        m = Mul(in m, Translation(t.TranslateX, t.TranslateY, t.TranslateZ));
        if (scaleCycle.Enabled) m = Mul(in m, Scale(scaleCycle.ScaleX, scaleCycle.ScaleY, scaleCycle.ScaleZ));
        if (cycle.Enabled) m = Mul(in m, AxisAngle(cycle.AxisX, cycle.AxisY, cycle.AxisZ, cycle.AngleDegrees));
        if (translationCycle.Enabled)
            m = Mul(in m, Translation(translationCycle.TranslateX, translationCycle.TranslateY,
                                      translationCycle.TranslateZ));
        m = Mul(in m, Translation(t.AnchorX, t.AnchorY, t.AnchorZ));
        return new(m.M11, m.M12, m.M21, m.M22, m.TX, m.TY);
    }

    public static (double X, double Y) Apply(double x, double y, TransformState transform,
                                             RotationCycleState cycle = default,
                                             ScaleCycleState scaleCycle = default,
                                             TranslationCycleState translationCycle = default)
        => Build(transform, cycle, scaleCycle, translationCycle).Apply(x, y);

    // AGE composes affine 4x4 row-vector matrices, whose last column is always (0,0,0,1). Carry only
    // the 3x3 linear part and translation row as a value type: the old double[16] implementation allocated
    // about eleven arrays per rendered object, or roughly 2.2 MB on every DEBUGMAP composition.
    private readonly record struct Matrix3D(
        double M11, double M12, double M13,
        double M21, double M22, double M23,
        double M31, double M32, double M33,
        double TX, double TY, double TZ);

    private static Matrix3D Identity() => new(
        1,0,0, 0,1,0, 0,0,1, 0,0,0);

    private static Matrix3D Scale(double x, double y, double z) => new(
        x,0,0, 0,y,0, 0,0,z, 0,0,0);

    private static Matrix3D Translation(double x, double y, double z) => new(
        1,0,0, 0,1,0, 0,0,1, x,y,z);

    private static Matrix3D AxisAngle(double x, double y, double z, double degrees)
    {
        double len = System.Math.Sqrt(x*x + y*y + z*z);
        if (len < 1e-12 || System.Math.Abs(degrees) < 1e-12) return Identity();
        x /= len; y /= len; z /= len;
        double r = degrees * System.Math.PI / 180.0, c = System.Math.Cos(r), s = System.Math.Sin(r), q = 1-c;
        return new(
            x*x*q+c,   x*y*q+z*s, x*z*q-y*s,
            x*y*q-z*s, y*y*q+c,   y*z*q+x*s,
            x*z*q+y*s, y*z*q-x*s, z*z*q+c,
            0,0,0);
    }

    private static Matrix3D Mul(in Matrix3D a, Matrix3D b) => new(
        ((0.0 + a.M11 * b.M11) + a.M12 * b.M21) + a.M13 * b.M31,
        ((0.0 + a.M11 * b.M12) + a.M12 * b.M22) + a.M13 * b.M32,
        ((0.0 + a.M11 * b.M13) + a.M12 * b.M23) + a.M13 * b.M33,
        ((0.0 + a.M21 * b.M11) + a.M22 * b.M21) + a.M23 * b.M31,
        ((0.0 + a.M21 * b.M12) + a.M22 * b.M22) + a.M23 * b.M32,
        ((0.0 + a.M21 * b.M13) + a.M22 * b.M23) + a.M23 * b.M33,
        ((0.0 + a.M31 * b.M11) + a.M32 * b.M21) + a.M33 * b.M31,
        ((0.0 + a.M31 * b.M12) + a.M32 * b.M22) + a.M33 * b.M32,
        ((0.0 + a.M31 * b.M13) + a.M32 * b.M23) + a.M33 * b.M33,
        (((0.0 + a.TX * b.M11) + a.TY * b.M21) + a.TZ * b.M31) + b.TX,
        (((0.0 + a.TX * b.M12) + a.TY * b.M22) + a.TZ * b.M32) + b.TY,
        (((0.0 + a.TX * b.M13) + a.TY * b.M23) + a.TZ * b.M33) + b.TZ);
}
