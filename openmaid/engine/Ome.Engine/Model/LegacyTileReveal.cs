using System.Collections.Generic;
using Ome.Engine.Devices;
using Ome.Engine.Hosting;

namespace Ome.Engine.Model;

/// <summary>
/// Op 0x2b's tile transition in the shipped draw mode (<c>screen_tile_transition_begin@0x445d70</c> and
/// <c>screen_tile_transition_tick@0x447810</c>, AGE 4.60B; the same code since 4.33G): the screen is cut into square
/// tiles, and each timer period the tick copies <c>step</c> more tiles of the surface, picked at random, over the frame
/// that is there (docs/engine-re.md, "The tile transition").
/// </summary>
/// <remarks>
/// <para>The tick keeps a count of tiles left per lane, a column (styles 0, 1 and 4) or a row (styles 2 and 3), and a
/// mark per tile. For a tile it draws a lane, <c>rand() % window + first</c>, and walks on to a lane with a tile
/// left, then a tile of that lane, <c>rand() % length</c>, and walks on to an unmarked one: two draws a tile. The
/// attempt after the last tile finds no lane, which is one more draw, and finishes.</para>
/// <para>Style 4 starts every lane full and draws from all of them. Styles 0 to 3 start the first lanes/8 + 1 lanes
/// full, draw from lanes/8 + 6 of them from the first one with tiles, and each time the first lane empties the window
/// moves on by one and the next lane fills: the tiles sweep from the left (0), the right (1), the top (2) or the bottom
/// (3).</para>
/// <para>The order depends on nothing but the game's generator, so the port draws the whole order when the transition
/// begins.</para>
/// </remarks>
public sealed class LegacyTileReveal
{
    private const string TileTrace = "関数：SetRandomFade エラー：ブロックサイズが不正です． 画面の幅および高さで割り切れるようにしてください．";
    private const string DivideTrace = "関数：SetRandomFade エラー：分割サイズが不正です． 画面の幅および高さで割り切れるようにしてください．";
    private const string StepTrace = "関数：SetRandomFade エラー：１ループあたりのブロック表示数が不正です． １以上にしてください．";
    private const string StyleTrace = "関数：SetRandomFade エラー：タイプが不正です．";

    /// <summary>The tick's argument when action 4 is triggered (the effect-skip click).</summary>
    public const int SkipPeriods = 0x10000000;

    private readonly FrameRect[] _tiles;

    private LegacyTileReveal(FrameRect[] tiles, int step)
    {
        _tiles = tiles;
        Step = step;
    }

    /// <summary>The tiles, in the order the tick copies them.</summary>
    public IReadOnlyList<FrameRect> Tiles => _tiles;

    /// <summary>The tiles a timer period copies (<c>+0x2048</c>).</summary>
    public int Step { get; }

    /// <summary>
    /// The tests <c>screen_tile_transition_begin</c> makes in its order, before it sizes the surface: a tile of 0, a
    /// tile that divides neither the screen's width nor its height, a step of 0, and in the shipped draw mode a style
    /// outside 0 to 12. Null when it begins; otherwise what is wrong and native's trace, after which it returns 0 and
    /// the op starts nothing.
    /// </summary>
    public static PatternTransitionRefusal? BeginRefusal(int width, int height, int tile, int step, int style)
    {
        if (tile == 0) return new("a tile of 0", TileTrace);
        if (width % tile != 0 && height % tile != 0)
            return new($"a tile of {tile} divides neither the screen's width {width} nor its height {height}",
                       DivideTrace);
        if (step == 0) return new("a step of 0 tiles", StepTrace);
        if (style is < 0 or > 12) return new($"tile style {style} is not one of 0..12", StyleTrace);
        return null;
    }

    /// <summary>
    /// The lanes the tick draws a tile's lane from: the columns for styles 0, 1 and 4 and the rows for 2 and 3. Native's
    /// tick takes the lane modulo this count, so with none (a tile larger than that side of the screen, which begin lets
    /// through when it divides the other) it divides by zero.
    /// </summary>
    public static int Lanes(int width, int height, int tile, int style)
        => style is 2 or 3 ? height / tile : width / tile;

    /// <summary>
    /// The order the tick copies the tiles in, for a transition <see cref="BeginRefusal"/> lets begin with a positive
    /// tile and step, style 0 to 4 and at least one lane: two draws from <paramref name="random"/> a tile and one for
    /// the attempt that finds none, as native's tick takes them.
    /// </summary>
    public static LegacyTileReveal Plan(int width, int height, int tile, int step, int style, CrtRandom random)
    {
        if (tile <= 0) throw new System.ArgumentOutOfRangeException(nameof(tile));
        if (step <= 0) throw new System.ArgumentOutOfRangeException(nameof(step));
        if (style is < 0 or > 4) throw new System.ArgumentOutOfRangeException(nameof(style));
        int columns = width / tile, rows = height / tile;
        bool byRows = style is 2 or 3;
        int lanes = byRows ? rows : columns;
        int length = byRows ? columns : rows;
        if (lanes <= 0) throw new System.ArgumentOutOfRangeException(nameof(tile), "the tick divides by zero lanes");
        var left = new int[lanes];
        var marked = new bool[checked(lanes * length)];
        int window;
        if (style == 4)
        {
            System.Array.Fill(left, length);
            window = lanes;
        }
        else
        {
            for (int lane = 0; lane <= lanes / 8; lane++) left[lane] = length;
            window = lanes / 8 + 6;
        }
        int first = 0;
        var tiles = new List<FrameRect>(lanes * length);
        while (true)
        {
            int start = (random.Next() % window + first) % lanes;
            int lane = start;
            while (left[lane] == 0)
            {
                lane = (lane + 1) % lanes;
                if (lane == start) return new LegacyTileReveal(tiles.ToArray(), step);
            }
            left[lane]--;
            int cell = random.Next() % length;
            while (marked[lane * length + cell]) cell = (cell + 1) % length;
            marked[lane * length + cell] = true;
            tiles.Add(TileRect(width, height, tile, style, lane, cell));
            if (style != 4 && left[first] == 0)
            {
                first++;
                int entering = lanes / 8 + first;
                if (entering < lanes) left[entering] += length;
            }
        }
    }

    // Where a tile shows: styles 1 and 3 count their lanes from the right or bottom edge.
    private static FrameRect TileRect(int width, int height, int tile, int style, int lane, int cell)
    {
        int x, y;
        switch (style)
        {
            case 1: x = width - (lane + 1) * tile; y = cell * tile; break;
            case 2: x = cell * tile; y = lane * tile; break;
            case 3: x = cell * tile; y = height - (lane + 1) * tile; break;
            default: x = lane * tile; y = cell * tile; break;
        }
        return new FrameRect(x, y, x + tile, y + tile);
    }

    /// <summary>The tiles shown once <paramref name="periods"/> timer periods have passed and an effect skip added
    /// <paramref name="skipped"/>: the tick copies <see cref="Step"/> a period.</summary>
    public int Shown(long periods, long skipped)
        => (int)System.Math.Clamp(System.Math.Max(0, periods) * Step + skipped, 0, _tiles.Length);

    /// <summary>The periods after which the tick has finished, given <paramref name="skipped"/> tiles a skip added:
    /// the first whose count reaches past the last tile.</summary>
    public long FinishPeriods(long skipped)
    {
        long left = _tiles.Length - skipped;
        return left < 0 ? 0 : left / Step + 1;
    }

    /// <summary>
    /// The tiles an effect skip's tick copies: the tick counts <see cref="Step"/> × (its argument + 1) in 32 bits, so
    /// <see cref="SkipPeriods"/> makes <c>step × 0x10000001</c>, wrapped. A step of 16 copies 16; one whose product
    /// wraps negative copies none.
    /// </summary>
    public int SkipTiles => unchecked(Step * (SkipPeriods + 1));

    /// <summary>The rectangles of the first <paramref name="count"/> tiles, into <paramref name="into"/> (cleared
    /// first).</summary>
    public void Rects(int count, List<FrameRect> into)
    {
        into.Clear();
        int shown = System.Math.Clamp(count, 0, _tiles.Length);
        for (int index = 0; index < shown; index++) into.Add(_tiles[index]);
    }
}
