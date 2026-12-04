using Ome.Engine.Hosting;

namespace Ome.Engine.Natives;

/// <summary>
/// The two draws AGE 4.38D's 3D effects make from the game's generator (<see cref="CrtRandom"/>): the leaves, the snow
/// and the rain alike. Each consumes one <c>rand()</c>, so an effect advances op 0x60's stream as native's does.
/// </summary>
internal static class Scene3DRandom
{
    /// <summary>rand_unit_percent@0x471990: (rand() % 100) / 100, 0.00 to 0.99, rounded to a float.</summary>
    public static float Unit(CrtRandom random) => (float)(random.Next() % 100 / 100.0);

    /// <summary>rand_centered@0x4719c0: the unit draw less 0.5, -0.50 to 0.49, rounded to a float.</summary>
    public static float Centered(CrtRandom random) => (float)(Unit(random) - 0.5);
}

/// <summary>
/// The C runtime's <c>qsort</c> as AGE 4.38D links it (Visual Studio 2010's, <c>_qsort@0x587920</c>): a quicksort on the
/// median of the first, middle and last, which leaves ranges of eight or fewer to a selection sort that moves the
/// greatest to the end. It is not stable, so items the comparison calls equal end in its order, which the port keeps.
/// </summary>
internal static class MsvcQsort
{
    private const int Cutoff = 8;
    private const int StackSize = 30;   // 8 * sizeof(void*) - 2

    public static void Sort<T>(T[] items, Comparison<T> compare)
    {
        if (items.Length < 2) return;
        Span<int> lowStack = stackalloc int[StackSize];
        Span<int> highStack = stackalloc int[StackSize];
        int stack = 0;
        int lo = 0, hi = items.Length - 1;
        while (true)
        {
            int size = hi - lo + 1;
            if (size <= Cutoff) ShortSort(items, lo, hi, compare);
            else
            {
                int mid = lo + size / 2;
                if (compare(items[lo], items[mid]) > 0) Swap(items, lo, mid);
                if (compare(items[lo], items[hi]) > 0) Swap(items, lo, hi);
                if (compare(items[mid], items[hi]) > 0) Swap(items, mid, hi);
                int low = lo, high = hi;
                while (true)
                {
                    if (mid > low)
                        do low++; while (low < mid && compare(items[low], items[mid]) <= 0);
                    if (mid <= low)
                        do low++; while (low <= hi && compare(items[low], items[mid]) <= 0);
                    do high--; while (high > mid && compare(items[high], items[mid]) > 0);
                    if (high < low) break;
                    Swap(items, low, high);
                    if (mid == high) mid = low;
                }
                high++;
                if (mid < high)
                    do high--; while (high > mid && compare(items[high], items[mid]) == 0);
                if (mid >= high)
                    do high--; while (high > lo && compare(items[high], items[mid]) == 0);
                if (high - lo >= hi - low)
                {
                    if (lo < high) { lowStack[stack] = lo; highStack[stack] = high; stack++; }
                    if (low < hi)
                    {
                        lo = low;
                        continue;
                    }
                }
                else
                {
                    if (low < hi) { lowStack[stack] = low; highStack[stack] = hi; stack++; }
                    if (lo < high)
                    {
                        hi = high;
                        continue;
                    }
                }
            }
            if (--stack < 0) return;
            lo = lowStack[stack];
            hi = highStack[stack];
        }
    }

    // Zero-allocation specialization for Scene3DSnowEffect.SortFarthestFirst (avoids per-frame delegate closure).
    public static void SortSnowOrder(Span<int> items, ReadOnlySpan<float> depth)
    {
        if (items.Length < 2) return;
        Span<int> lowStack = stackalloc int[StackSize];
        Span<int> highStack = stackalloc int[StackSize];
        int stack = 0;
        int lo = 0, hi = items.Length - 1;
        while (true)
        {
            int size = hi - lo + 1;
            if (size <= Cutoff) ShortSortSnow(items, lo, hi, depth);
            else
            {
                int mid = lo + size / 2;
                if (CompareSnow(items[lo], items[mid], depth) > 0) SwapSpan(items, lo, mid);
                if (CompareSnow(items[lo], items[hi], depth) > 0) SwapSpan(items, lo, hi);
                if (CompareSnow(items[mid], items[hi], depth) > 0) SwapSpan(items, mid, hi);
                int low = lo, high = hi;
                while (true)
                {
                    if (mid > low)
                        do low++; while (low < mid && CompareSnow(items[low], items[mid], depth) <= 0);
                    if (mid <= low)
                        do low++; while (low <= hi && CompareSnow(items[low], items[mid], depth) <= 0);
                    do high--; while (high > mid && CompareSnow(items[high], items[mid], depth) > 0);
                    if (high < low) break;
                    SwapSpan(items, low, high);
                    if (mid == high) mid = low;
                }
                high++;
                if (mid < high)
                    do high--; while (high > mid && CompareSnow(items[high], items[mid], depth) == 0);
                if (mid >= high)
                    do high--; while (high > lo && CompareSnow(items[high], items[mid], depth) == 0);
                if (high - lo >= hi - low)
                {
                    if (lo < high) { lowStack[stack] = lo; highStack[stack] = high; stack++; }
                    if (low < hi)
                    {
                        lo = low;
                        continue;
                    }
                }
                else
                {
                    if (low < hi) { lowStack[stack] = low; highStack[stack] = hi; stack++; }
                    if (lo < high)
                    {
                        hi = high;
                        continue;
                    }
                }
            }
            if (--stack < 0) return;
            lo = lowStack[stack];
            hi = highStack[stack];
        }
    }

    private static int CompareSnow(int a, int b, ReadOnlySpan<float> depth)
        => Scene3DSnowEffect.CompareDepth(depth[a], depth[b]);

    private static void ShortSortSnow(Span<int> items, int lo, int hi, ReadOnlySpan<float> depth)
    {
        while (hi > lo)
        {
            int max = lo;
            for (int at = lo + 1; at <= hi; at++)
                if (CompareSnow(items[at], items[max], depth) > 0) max = at;
            SwapSpan(items, max, hi);
            hi--;
        }
    }

    private static void SwapSpan(Span<int> items, int a, int b) => (items[a], items[b]) = (items[b], items[a]);

    // shortsort: the greatest of lo..hi to hi, then the same for one fewer.
    private static void ShortSort<T>(T[] items, int lo, int hi, Comparison<T> compare)
    {
        while (hi > lo)
        {
            int max = lo;
            for (int at = lo + 1; at <= hi; at++)
                if (compare(items[at], items[max]) > 0) max = at;
            Swap(items, max, hi);
            hi--;
        }
    }

    private static void Swap<T>(T[] items, int a, int b) => (items[a], items[b]) = (items[b], items[a]);
}
