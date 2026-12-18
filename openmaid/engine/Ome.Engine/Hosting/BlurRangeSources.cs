using System.Runtime.InteropServices;
using Ome.Engine.Model;

namespace Ome.Engine.Hosting;

/// <summary>
/// The objects a frame's directional and radial blurs draw. A blur draws its source range itself, so ordinary
/// z-order skips those objects. The frame lowering uses it (Natives/Graphics.Frame.cs).
/// </summary>
public sealed class BlurRangeSources
{
    private readonly List<RenderObject> _blurs = new();

    public bool HasBlurs => _blurs.Count > 0;

    public void Clear() => _blurs.Clear();

    // Rebuild for each snapshot: effect lifetime and source ranges can change between passes.
    // Span iteration avoids copying RenderObject structs and boxing List enumerators.
    public void Collect(ReadOnlySpan<RenderObject> visible)
    {
        _blurs.Clear();
        for (int i = 0; i < visible.Length; i++)
        {
            ref readonly RenderObject item = ref visible[i];
            if (item.Extras is { } extras
                && (extras.DirectionalBlurTransition != null || extras.RadialBlurTransition != null))
                _blurs.Add(item);
        }
    }

    public void Collect(IReadOnlyList<RenderObject> visible)
    {
        if (visible is List<RenderObject> list)
        {
            Collect(CollectionsMarshal.AsSpan(list));
            return;
        }
        if (visible is RenderObject[] array)
        {
            Collect(array.AsSpan());
            return;
        }
        _blurs.Clear();
        for (int i = 0; i < visible.Count; i++)
        {
            RenderObject item = visible[i];
            if (item.Extras is { } extras
                && (extras.DirectionalBlurTransition != null || extras.RadialBlurTransition != null))
                _blurs.Add(item);
        }
    }

    /// <summary>True when one of the collected blurs draws <paramref name="handle"/>.</summary>
    public bool Contains(long handle)
    {
        if (_blurs.Count == 0) return false;
        ReadOnlySpan<RenderObject> blurs = CollectionsMarshal.AsSpan(_blurs);
        for (int i = 0; i < blurs.Length; i++)
        {
            RenderObjectExtras? extras = blurs[i].Extras;
            if (extras != null
                && ((extras.DirectionalBlurTransition is { } directional && directional.Contains(handle))
                    || (extras.RadialBlurTransition is { } radial && radial.Contains(handle))))
                return true;
        }
        return false;
    }
}
