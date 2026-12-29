using System.Collections.Frozen;
using Ome.Engine.Model;

namespace Ome.Engine.Natives;

/// <summary>What a call of an AGERC.DLL export came to (<see cref="AgercMap.Call"/>).</summary>
public enum AgercCallStatus
{
    /// <summary>The export ran; <see cref="AgercCallResult.Value"/> is what it returned.</summary>
    Done,
    /// <summary>The export reads or writes a cell past the ones the script passed. Native hands it a heap copy of that
    /// many cells (none for a count of 0 or less), and the export runs past it.</summary>
    CellsTooShort,
    /// <summary>The export indexes past one of the DLL's tables, where native reads or writes the statics beside it.
    /// </summary>
    OutsideTable,
    /// <summary>An integer division by zero, or of -2^31 by -1, where native's <c>idiv</c> raises a divide error.</summary>
    DivideFault,
    /// <summary>One of the shell's exports (<c>_OperateMenu</c>, <c>_ShowDialog</c>, <c>_GetInstance</c>), which the port's
    /// menus and dialogs stand for; the port does not run one as a script's call.</summary>
    ShellExport,
}

/// <summary>A call's status, its return when it ran, and words for a halt when it did not.</summary>
public readonly record struct AgercCallResult(AgercCallStatus Status, int Value = 0, string Detail = "");

/// <summary>
/// The map functions of AGERC.DLL, which op 0x14d calls (docs/engine-re.md, "Comparing engine builds", Verita): one map
/// in the DLL's statics, up to 100 wall, 100 land and 100 event polygons of up to 100 points each, a move with a
/// radius, and the 17 exports that set and query them. Himegari's and Verita's DLLs have the same code for them,
/// instruction for instruction. Every table here is its native size, so an index past one is native reading or writing
/// the statics beside it, which the port refuses (<see cref="AgercCallStatus.OutsideTable"/>).
/// </summary>
/// <remarks>
/// <para>AGE loads AGERC.DLL for its menus at start, so op 0x14b's FreeLibrary never unloads it: the map lives as long as
/// the program, through op 0x9's scene reset and a numbered load, and no save keeps it. Its statics start at zero.</para>
/// <para>The arithmetic is the DLL's: integers wrap at 32 bits, divisions truncate, and <c>_FindClash</c>'s float steps
/// round as AGE's x87 does at single precision (<see cref="SinglePrecision"/>), with <c>_ftol2</c>'s truncation.</para>
/// <para>Threads: the engine thread only.</para>
/// </remarks>
public sealed class AgercMap
{
    /// <summary>The polygons each set holds.</summary>
    public const int Polygons = 100;

    /// <summary>The points of a polygon: point k of polygon p is at 100p + k in the point tables.</summary>
    public const int PointsPerPolygon = 100;

    private const int PointCells = Polygons * PointsPerPolygon;

    private delegate int Export(AgercMap map, Cells cells);

    // GetProcAddress matches a name exactly.
    private static readonly FrozenDictionary<string, Export> MapExports = new Dictionary<string, Export>(StringComparer.Ordinal)
    {
        ["_FindClash@20"] = static (map, cells) => map.FindClash(cells),
        ["_GetLand@20"] = static (map, cells) => map.GetLand(cells),
        ["_GetEv@20"] = static (map, cells) => map.GetEvent(cells),
        ["_InitRect@20"] = static (map, _) => map.InitRect(),
        ["_SetMapParams@20"] = static (map, cells) => map.SetMapParams(cells),
        ["_SetMapWallPX@20"] = static (map, cells) => Copy(cells, map._walls.X),
        ["_SetMapWallPY@20"] = static (map, cells) => Copy(cells, map._walls.Y),
        ["_SetMapWallPN@20"] = static (map, cells) => Copy(cells, map._walls.PointCounts),
        ["_SetMapWallCr@20"] = static (map, cells) => Copy(cells, map._wallCollides),
        ["_SetMapLandPX@20"] = static (map, cells) => Copy(cells, map._lands.X),
        ["_SetMapLandPY@20"] = static (map, cells) => Copy(cells, map._lands.Y),
        ["_SetMapLandPN@20"] = static (map, cells) => Copy(cells, map._lands.PointCounts),
        ["_SetMapLandIdx@20"] = static (map, cells) => Copy(cells, map._landIndices),
        ["_SetMapEvPX@20"] = static (map, cells) => Copy(cells, map._events.X),
        ["_SetMapEvPY@20"] = static (map, cells) => Copy(cells, map._events.Y),
        ["_SetMapEvPN@20"] = static (map, cells) => Copy(cells, map._events.PointCounts),
        ["_SetChParams@20"] = static (map, cells) => map.SetChParams(cells),
    }.ToFrozenDictionary(StringComparer.Ordinal);

    // AGE 4.72+ (fukan/tenmei/labyrinth) symbol-encounter & scout-AI AGERC.DLL exports.
    private static readonly FrozenDictionary<string, Export> ExtendedMapExports = new Dictionary<string, Export>(StringComparer.Ordinal)
    {
        ["_CalcSymParams@20"] = static (map, cells) => map.CalcSymParams(cells),
        ["_SetScoutSight@20"] = static (map, cells) => CopyLenient(cells, map._scoutSight),
        ["_SetScoutType@20"] = static (map, cells) => CopyLenient(cells, map._scoutType),
        ["_SetScoutOption@20"] = static (map, cells) => CopyLenient(cells, map._scoutOption),
        ["_SetScoutTrackWait@20"] = static (map, cells) => CopyLenient(cells, map._scoutTrackWait),
        ["_SetScoutMv@20"] = static (map, cells) => CopyLenient(cells, map._scoutMv),
        ["_SetScoutMvType@20"] = static (map, cells) => CopyLenient(cells, map._scoutMvType),
        ["_SetScoutMvWait@20"] = static (map, cells) => CopyLenient(cells, map._scoutMvWait),
        ["_SetScoutWallThrough@20"] = static (map, cells) => CopyLenient(cells, map._scoutWallThrough),
        ["_SetLandEnMvLimit@20"] = static (map, cells) => CopyLenient(cells, map._landEnMvLimit),
        ["_SetMapWallThrough@20"] = static (map, cells) => CopyLenient(cells, map._mapWallThrough),
        ["_SetMapHntPN@20"] = static (map, cells) => CopyLenient(cells, map._mapHntPN),
        ["_SetMapHntPX@20"] = static (map, cells) => CopyLenient(cells, map._mapHntPX),
        ["_SetMapHntPY@20"] = static (map, cells) => CopyLenient(cells, map._mapHntPY),
        ["_SetSymHnt@20"] = static (map, cells) => CopyLenient(cells, map._symHnt),
        ["_SetSymScout@20"] = static (map, cells) => CopyLenient(cells, map._symScout),
        ["_SetSymBase@20"] = static (map, cells) => CopyLenient(cells, map._symBase),
        ["_SetSymStX@20"] = static (map, cells) => CopyLenient(cells, map._symStX),
        ["_SetSymStY@20"] = static (map, cells) => CopyLenient(cells, map._symStY),
    }.ToFrozenDictionary(StringComparer.Ordinal);

    private static readonly FrozenSet<string> ShellExports =
        new[] { "_GetInstance@0", "_OperateMenu@16", "_ShowDialog@12" }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>AGE 4.60B's AGERC export that sets the full-width characters dialog 10's comment holds
    /// (<c>ShellRules.NameLengthExport</c>): it stores its first cell in the DLL's statics and returns 0. SAVE calls it
    /// with 18, the DLL's own value.</summary>
    public const string NameLengthExportName = "_SetNameLenMax@20";

    // One polygon set's statics: its points as the setters copy them, InitRect's interleaved copy of them (x, y of
    // point k of polygon p at 2(100p + k)), and its boxes (min x, min y, max x, max y).
    private sealed class PolygonSet(int polygons)
    {
        public readonly int[] X = new int[polygons * PointsPerPolygon];
        public readonly int[] Y = new int[polygons * PointsPerPolygon];
        public readonly int[] PointCounts = new int[polygons];
        public readonly int[] Points = new int[2 * polygons * PointsPerPolygon];
        public readonly int[] Boxes = new int[4 * polygons];
        public int Count;

        public bool BoxHolds(int polygon, int x, int y)
        {
            int box = 4 * polygon;
            return Boxes[box] <= x && x <= Boxes[box + 2] && Boxes[box + 1] <= y && y <= Boxes[box + 3];
        }
    }

    private bool _extendedLayout;
    private PolygonSet _walls = new(Polygons);
    private PolygonSet _lands = new(Polygons);
    private PolygonSet _events = new(Polygons);
    private int[] _wallCollides = new int[Polygons];   // _SetMapWallCr: a wall stops a move when its entry is 1
    private int[] _landIndices = new int[Polygons];    // _SetMapLandIdx: what _GetLand returns for each land
    private int _fromX, _fromY, _toX, _toY, _radius, _radiusSquared;   // _SetChParams

    // AGE 4.72+ scout / symbol-encounter tables (allocated lazily when extended layout is enabled).
    private int[] _scoutSight = [];
    private int[] _scoutType = [];
    private int[] _scoutOption = [];
    private int[] _scoutTrackWait = [];
    private int[] _scoutMv = [];
    private int[] _scoutMvType = [];
    private int[] _scoutMvWait = [];
    private int[] _scoutWallThrough = [];
    private int[] _landEnMvLimit = [];
    private int[] _mapWallThrough = [];
    private int[] _mapHntPN = [];
    private int[] _mapHntPX = [];
    private int[] _mapHntPY = [];
    private int[] _symHnt = [];
    private int[] _symScout = [];
    private int[] _symBase = [];
    private int[] _symStX = [];
    private int[] _symStY = [];
    private uint _rngSeed = 1;

    /// <summary>Switch AGERC.DLL tables to AGE 4.72+ expanded polygon capacities (1000 walls, 100 lands, 200 events)
    /// and allocate symbol-encounter/scout-AI tables.</summary>
    public void EnableExtendedLayout()
    {
        if (_extendedLayout) return;
        _extendedLayout = true;
        _walls = new PolygonSet(1000);
        _lands = new PolygonSet(100);
        _events = new PolygonSet(200);
        _wallCollides = new int[1000];
        _landIndices = new int[100];
        _scoutSight = new int[200];
        _scoutType = new int[100];
        _scoutOption = new int[100];
        _scoutTrackWait = new int[100];
        _scoutMv = new int[100];
        _scoutMvType = new int[100];
        _scoutMvWait = new int[100];
        _scoutWallThrough = new int[100];
        _landEnMvLimit = new int[200];
        _mapWallThrough = new int[1000];
        _mapHntPN = new int[100];
        _mapHntPX = new int[10_000];
        _mapHntPY = new int[10_000];
        _symHnt = new int[10];
        _symScout = new int[10];
        _symBase = new int[10];
        _symStX = new int[10];
        _symStY = new int[10];
    }

    /// <summary>What <see cref="NameLengthExportName"/> last stored: the full-width characters dialog 10's comment holds,
    /// or null while the DLL holds its own value.</summary>
    public int? NameLengthMax { get; private set; }

    /// <summary>Whether AGERC.DLL exports <paramref name="name"/>, as GetProcAddress finds it: the map functions, the
    /// shell's three and, in a DLL that has it (<paramref name="nameLengthExport"/> / <paramref name="extendedMap"/>),
    /// the newer exports.</summary>
    public static bool HasExport(string name, bool nameLengthExport = false, bool extendedMap = false)
        => MapExports.ContainsKey(name) || ShellExports.Contains(name)
           || (nameLengthExport && string.Equals(name, NameLengthExportName, StringComparison.Ordinal))
           || (extendedMap && ExtendedMapExports.ContainsKey(name));

    /// <summary>The map exports' names, as a script binds them (FIELD.BIN binds all 17).</summary>
    public static IEnumerable<string> MapExportNames => MapExports.Keys;

    /// <summary>Whether <paramref name="export"/> writes back to its input cell buffer. All setter and point-query
    /// exports only read cells, so <c>OpCallAgercExport</c> can skip diff-buffer allocation and writeback scans.</summary>
    public static bool ExportModifiesCells(string export)
        => string.Equals(export, "_FindClash@20", StringComparison.Ordinal)
           || string.Equals(export, "_CalcSymParams@20", StringComparison.Ordinal);

    /// <summary>Call an export with the script's cells, as op 0x14d does: the export reads them and may change them in
    /// place. Native also passes the owner window, the count, a cell's address and a value, which no map function reads.
    /// </summary>
    public AgercCallResult Call(string export, int[] cells)
    {
        ArgumentNullException.ThrowIfNull(cells);
        return Call(export, cells.AsSpan());
    }

    /// <summary>Span overload of <see cref="Call(string, int[])"/> avoiding per-call buffer allocations.</summary>
    public AgercCallResult Call(string export, Span<int> cells)
    {
        if (ShellExports.Contains(export))
            return new(AgercCallStatus.ShellExport, Detail: $"{export} is the shell's, which the port's menus stand for");
        if (string.Equals(export, NameLengthExportName, StringComparison.Ordinal))
        {
            if (cells.Length < 1)
                return new(AgercCallStatus.CellsTooShort, Detail: $"{export} reads cell 0 of {cells.Length}");
            NameLengthMax = cells[0];
            return new(AgercCallStatus.Done);
        }
        if (!MapExports.TryGetValue(export, out Export? run)
            && !(_extendedLayout && ExtendedMapExports.TryGetValue(export, out run)))
            throw new ArgumentException($"AGERC has no export {export}.", nameof(export));
        try
        {
            return new(AgercCallStatus.Done, run(this, new Cells(cells)));
        }
        catch (CellPastEnd past)
        {
            return new(AgercCallStatus.CellsTooShort,
                       Detail: $"{export} reads cell {past.Index}, and the script passed {cells.Length}");
        }
        catch (IndexOutOfRangeException)
        {
            return new(AgercCallStatus.OutsideTable, Detail: $"{export} indexes past one of the DLL's tables");
        }
        catch (ArithmeticException)
        {
            return new(AgercCallStatus.DivideFault, Detail: $"{export} divides by zero, or -2^31 by -1");
        }
    }

    // ---- the setters ----

    // Each copies its table's whole size from the cells, whatever count the script passed, and returns 0.
    private static int Copy(Cells cells, int[] table)
    {
        if (cells.Length < table.Length) throw new CellPastEnd(cells.Length);
        cells.Slice(0, table.Length).CopyTo(table);
        return 0;
    }

    // Extended AGE 4.72+ setters tolerate script-provided counts (e.g. _SetLandEnMvLimit / _SetMapWallThrough
    // where native DLL swapped the 1000/200 copy limits).
    private static int CopyLenient(Cells cells, int[] table)
    {
        int n = Math.Min(cells.Length, table.Length);
        cells.Slice(0, n).CopyTo(table);
        return 0;
    }

    // _SetMapParams: the wall, land and event polygon counts.
    private int SetMapParams(Cells cells)
    {
        _walls.Count = cells[0];
        _lands.Count = cells[1];
        _events.Count = cells[2];
        return 0;
    }

    // _SetChParams: the move (from x, from y, to x, to y) and the radius, whose square the DLL keeps.
    private int SetChParams(Cells cells)
    {
        _fromX = cells[0];
        _fromY = cells[1];
        _toX = cells[2];
        _toY = cells[3];
        _radius = cells[4];
        _radiusSquared = unchecked(_radius * _radius);
        return 0;
    }

    // ---- _InitRect ----

    // Every polygon's interleaved points and box, wall, land and event sets in turn. It resets each box's minimums, but
    // its maximums start from the box's last values, so a box only grows; one with no points keeps only the reset.
    private int InitRect()
    {
        InitRects(_walls, _extendedLayout);
        InitRects(_lands, _extendedLayout);
        InitRects(_events, _extendedLayout);
        return 0;
    }

    private static void InitRects(PolygonSet set, bool resetMax)
    {
        for (int p = 0; p < set.Count; p++)
        {
            int count = set.PointCounts[p];
            int box = 4 * p;
            set.Boxes[box] = int.MaxValue;
            set.Boxes[box + 1] = int.MaxValue;
            if (resetMax)
            {
                set.Boxes[box + 2] = int.MinValue;
                set.Boxes[box + 3] = int.MinValue;
            }
            if (count <= 0) continue;
            int minX = int.MaxValue, minY = int.MaxValue, maxX = set.Boxes[box + 2], maxY = set.Boxes[box + 3];
            for (int k = 0; k < count; k++)
            {
                int at = unchecked(PointsPerPolygon * p + k);
                int x = set.X[at], y = set.Y[at];
                set.Points[2 * at] = x;
                set.Points[2 * at + 1] = y;
                if (x < minX) minX = x;
                if (maxX < x) maxX = x;
                if (y < minY) minY = y;
                if (maxY < y) maxY = y;
            }
            set.Boxes[box] = minX;
            set.Boxes[box + 1] = minY;
            set.Boxes[box + 2] = maxX;
            set.Boxes[box + 3] = maxY;
        }
    }

    // ---- the queries ----

    // _GetLand (x, y): the land index of the first land polygon whose box and outline hold the point; 0 for none.
    private int GetLand(Cells cells) => GetLandPoint(cells[0], cells[1]);

    private int GetLandPoint(int x, int y)
    {
        if (_lands.Count > 0 && _lands.Count <= _lands.PointCounts.Length && _lands.Count <= _landIndices.Length
            && Hosting.NativeAcceleration.AgercPointInPolygons is { } native)
        {
            int idx = native(_lands.Points, _lands.Boxes, _lands.PointCounts, _lands.Count, x, y);
            if (idx >= 0) return _landIndices[idx];
            if (idx == -1) return 0;
        }
        for (int i = 0; i < _lands.Count; i++)
            if (_lands.BoxHolds(i, x, y) && PointInPolygon(_lands, i, x, y)) return _landIndices[i];
        return 0;
    }

    // ---- AGE 4.72+ _CalcSymParams@20 symbol-encounter / scout AI ----

    private static int GetBit(int val, int bit) => (val & (1 << bit)) != 0 ? 1 : 0;
    private static int ClearBit(int val, int bit) => val & ~(1 << bit);
    private static int SetBit(int val, int bit) => val | (1 << bit);

    private int RandMod(int n)
    {
        _rngSeed = unchecked(_rngSeed * 0x343fd + 0x269ec3);
        int r = (int)((_rngSeed >> 16) & 0x7fff);
        return r % n;
    }

    private static int DirFromDelta(float dx, float dy)
    {
        if (dx < 0f)
        {
            if (dy > 0f) return 0;
            if (dy == 0f) return 1;
            if (dy < 0f) return 2;
        }
        if (dx == 0f && dy < 0f) return 3;
        if (dx > 0f)
        {
            if (dy < 0f) return 4;
            if (dy == 0f) return 5;
            if (dy > 0f) return 6;
        }
        if (dx == 0f && dy > 0f) return 7;
        return 0;
    }

    private int CalcSymParams(Cells cells)
    {
        unchecked
        {
            int fps       = cells[0];
            int mapOffX   = cells[1];
            int mapOffY   = cells[2];
            int playerX   = cells[3];
            int playerY   = cells[4];
            int radius    = cells[5];
            int symIdx    = cells[6];
            int hntPtIdx  = cells[7];
            int flags     = cells[8];
            int origFlags = flags;
            float symX    = (float)cells[9] / 100f;
            float symY    = (float)cells[10] / 100f;
            int dir       = cells[11];
            int targetX   = cells[12];
            int targetY   = cells[13];
            int waitTimer = cells[14];
            int newlySpotted = 0;

            int scoutIdx = _symScout[symIdx];
            int hntIdx   = _symHnt[symIdx];
            int spotted  = 0;

            void GetReturnTarget(out int rx, out int ry)
            {
                if (_symBase[symIdx] == 0 && _mapHntPN[hntIdx] > 1 && _scoutMvType[scoutIdx] > 0)
                {
                    int idx = 100 * hntIdx + hntPtIdx;
                    rx = _mapHntPX[idx] + mapOffX;
                    ry = _mapHntPY[idx] + mapOffY;
                }
                else
                {
                    rx = _symStX[symIdx];
                    ry = _symStY[symIdx];
                }
            }

            int CheckWallClash(int fromX, int fromY, int toX, int toY, out int hitPoly)
            {
                _fromX = fromX;
                _fromY = fromY;
                _toX = toX;
                _toY = toY;
                _radius = radius;
                _radiusSquared = radius * radius;
                Span<int> buf = stackalloc int[8];
                int res = FindClash(new Cells(buf));
                hitPoly = buf[0];
                return res;
            }

            int detectSight = _scoutSight[2 * scoutIdx];
            if (detectSight > 0 && (flags & 2) == 0)
            {
                float dx = (float)playerX - symX;
                float dy = (float)playerY - symY;
                float dist = (float)Math.Sqrt((double)(dy * dy + dx * dx));
                if ((float)detectSight > dist)
                {
                    if ((_scoutOption[scoutIdx] & 2) != 0)
                    {
                        spotted = 1;
                    }
                    else
                    {
                        spotted = dir switch
                        {
                            0 => (symX - symY) > (float)(playerX - playerY) ? 1 : 0,
                            1 => symX > (float)playerX ? 1 : 0,
                            2 => (symY + symX) > (float)(playerX + playerY) ? 1 : 0,
                            3 => symY > (float)playerY ? 1 : 0,
                            4 => (float)(playerX - playerY) > (symX - symY) ? 1 : 0,
                            5 => (float)playerX > symX ? 1 : 0,
                            6 => (float)(playerX + playerY) > (symY + symX) ? 1 : 0,
                            7 => (float)playerY > symY ? 1 : 0,
                            _ => 0,
                        };
                    }

                    int playerLand = GetLandPoint(playerX - mapOffX, playerY - mapOffY);
                    if (playerLand > 0 && playerLand < _landEnMvLimit.Length && _landEnMvLimit[playerLand] != 0)
                        spotted = 0;

                    int mv = _scoutMv[scoutIdx];
                    if (mv <= 0) mv = 4;
                    float step = (float)((60 / fps) * mv);
                    float stepX = dx, stepY = dy;
                    if (dist >= step)
                    {
                        stepY = (stepY * step) / dist;
                        stepX = (stepX * step) / dist;
                    }
                    int nextLand = GetLandPoint(
                        TruncateToInt((symX - (float)mapOffX) + stepX),
                        TruncateToInt((symY - (float)mapOffY) + stepY));
                    if (nextLand <= 0 && spotted != 0)
                    {
                        int mvType = _scoutMvType[scoutIdx];
                        flags = SetBit(flags, (mvType == 5 || mvType == 7) ? 15 : 1);
                    }
                }
            }

            int trackSight = _scoutSight[2 * scoutIdx + 1];
            if (trackSight > 0 && (flags & 2) != 0)
            {
                int scoutType = _scoutType[scoutIdx];
                int refX = scoutType == 2 ? _symStX[symIdx] : TruncateToInt(symX);
                int refY = scoutType == 2 ? _symStY[symIdx] : TruncateToInt(symY);
                float ddx = (float)(playerX - refX);
                float ddy = (float)(playerY - refY);
                float trackDist = (float)Math.Sqrt((double)(ddy * ddy + ddx * ddx));

                int lost;
                if ((float)trackSight > trackDist)
                {
                    if ((_scoutOption[scoutIdx] & 1) != 0)
                    {
                        lost = 0;
                    }
                    else
                    {
                        lost = CheckWallClash(
                            TruncateToInt(symX - (float)mapOffX),
                            TruncateToInt(symY - (float)mapOffY),
                            playerX - mapOffX,
                            playerY - mapOffY,
                            out int wallPoly);
                        if (lost > 0 && (uint)wallPoly < (uint)_mapWallThrough.Length)
                        {
                            int wt = _mapWallThrough[wallPoly];
                            if (wt != 0 && wt == _scoutWallThrough[scoutIdx])
                                lost = 0;
                        }
                    }
                }
                else
                {
                    lost = 1;
                }

                if (scoutType == 2)
                {
                    if (lost > 0)
                    {
                        flags = ClearBit(flags, 1);
                        if ((origFlags & 2) != 0)
                        {
                            GetReturnTarget(out int retX, out int retY);
                            int clashRet = CheckWallClash(
                                TruncateToInt(symX - (float)mapOffX),
                                TruncateToInt(symY - (float)mapOffY),
                                retX - mapOffX,
                                retY - mapOffY,
                                out _);
                            if (clashRet > 0)
                            {
                                flags = SetBit(flags, 3);
                                targetX = TruncateToInt(symX);
                                targetY = TruncateToInt(symY);
                            }
                            else
                            {
                                flags = SetBit(flags, 2);
                                int tw = _scoutTrackWait[scoutIdx];
                                if (tw > 0)
                                    waitTimer = tw;
                                else
                                {
                                    targetX = retX;
                                    targetY = retY;
                                }
                            }
                        }
                    }
                }
                else
                {
                    if (lost <= 0)
                    {
                        flags = SetBit(flags, 2);
                        flags = SetBit(flags, 3);
                        targetX = playerX;
                        targetY = playerY;
                    }
                    else
                    {
                        GetReturnTarget(out int retX, out int retY);
                        int fromX = TruncateToInt(symX - (float)mapOffX);
                        int fromY = TruncateToInt(symY - (float)mapOffY);
                        flags = ClearBit(flags, 1);
                        int clashRet = CheckWallClash(fromX, fromY, retX - mapOffX, retY - mapOffY, out _);
                        if (clashRet > 0)
                        {
                            flags = SetBit(flags, 2);
                            flags = SetBit(flags, 3);
                        }
                        else
                        {
                            flags = ClearBit(flags, 3);
                            int tw = _scoutTrackWait[scoutIdx];
                            if (tw > 0)
                                waitTimer = tw;
                            else
                            {
                                targetX = retX;
                                targetY = retY;
                            }
                        }
                    }
                }
            }

            if ((flags & 0x0e) == 0)
            {
                bool timerExpired = true;
                if (waitTimer >= 0)
                {
                    waitTimer += (-1000) / fps;
                    if (waitTimer >= 0)
                        timerExpired = false;
                }

                if (timerExpired)
                {
                    int hntCount = _mapHntPN[hntIdx];
                    int mvType = _scoutMvType[scoutIdx];
                    if (_symBase[symIdx] == 0 && hntCount > 1 && mvType > 0)
                    {
                        int delta;
                        if (mvType == 1)
                        {
                            delta = 1;
                        }
                        else if (mvType == 2)
                        {
                            if ((flags & 0x20) != 0)
                            {
                                if (hntPtIdx == 0) flags = ClearBit(flags, 5);
                            }
                            else
                            {
                                if (hntPtIdx == hntCount - 1) flags = SetBit(flags, 5);
                            }
                            delta = (flags & 0x20) == 0 ? 1 : -1;
                        }
                        else if (mvType == 4 || mvType == 5)
                        {
                            if (mvType == 5 && GetBit(flags, 15) == 0)
                                goto Epilogue;
                            if ((hntPtIdx + 1) % hntCount == 0)
                            {
                                hntPtIdx = 0;
                                int sx = _symStX[symIdx], sy = _symStY[symIdx];
                                targetX = sx;
                                targetY = sy;
                                symX = (float)sx;
                                symY = (float)sy;
                                goto Epilogue;
                            }
                            delta = 1;
                        }
                        else if (mvType == 6)
                        {
                            if ((hntPtIdx + 1) % hntCount == 0)
                                goto Epilogue;
                            delta = 1;
                        }
                        else if (mvType == 7)
                        {
                            if (GetBit(flags, 15) == 0)
                                goto Epilogue;
                            if ((hntPtIdx + 1) % hntCount == 0)
                                goto Epilogue;
                            delta = 1;
                        }
                        else
                        {
                            delta = RandMod(hntCount - 1) + 1;
                        }

                        hntPtIdx = (hntPtIdx + delta) % hntCount;
                        flags = SetBit(flags, 2);
                        flags = SetBit(flags, 4);
                        int idx = 100 * hntIdx + hntPtIdx;
                        targetX = _mapHntPX[idx] + mapOffX;
                        targetY = _mapHntPY[idx] + mapOffY;
                    }
                    else if ((_scoutOption[scoutIdx] & 4) != 0)
                    {
                        dir = (dir + 1 + RandMod(7)) % 8;
                        waitTimer = 3000;
                    }
                }
            }

            if ((flags & 6) != 0)
            {
                if ((origFlags & 2) == 0)
                    newlySpotted = (flags & 2) != 0 ? 1 : 0;

                int destX, destY;
                if ((flags & 2) != 0)
                {
                    if ((_scoutOption[scoutIdx] & 1) == 0)
                    {
                        int clash = CheckWallClash(
                            TruncateToInt(symX - (float)mapOffX),
                            TruncateToInt(symY - (float)mapOffY),
                            playerX - mapOffX,
                            playerY - mapOffY,
                            out int wallPoly);
                        if (clash > 0 && (uint)wallPoly < (uint)_mapWallThrough.Length)
                        {
                            int wt = _mapWallThrough[wallPoly];
                            if (wt == 0 || wt != _scoutWallThrough[scoutIdx])
                                goto Epilogue;
                        }
                    }
                    destX = playerX;
                    destY = playerY;
                }
                else
                {
                    destX = targetX;
                    destY = targetY;
                }

                float moveDx = (float)destX - symX;
                float moveDy = (float)destY - symY;
                float dist = (float)Math.Sqrt((double)(moveDy * moveDy + moveDx * moveDx));

                int mv = _scoutMv[scoutIdx];
                if (mv <= 0) mv = 4;
                float step = (float)((60 / fps) * mv);

                if (dist >= step)
                {
                    moveDy = (step * moveDy) / dist;
                    moveDx = (step * moveDx) / dist;
                    dir = DirFromDelta(moveDx, moveDy);
                }
                else
                {
                    int mvType = _scoutMvType[scoutIdx];
                    if (mvType == 5 || mvType == 7)
                        flags = ClearBit(flags, 15);
                    flags = ClearBit(flags, 2);
                    if ((flags & 0x10) != 0)
                    {
                        flags = ClearBit(flags, 4);
                        waitTimer = _scoutMvWait[scoutIdx];
                    }
                }

                int nextLand = GetLandPoint(
                    TruncateToInt((symX - (float)mapOffX) + moveDx),
                    TruncateToInt((symY - (float)mapOffY) + moveDy));
                if (nextLand > 0 && nextLand < _landEnMvLimit.Length && _landEnMvLimit[nextLand] != 0)
                {
                    flags = ClearBit(flags, 1);
                    flags = ClearBit(flags, 3);
                    int tw = _scoutTrackWait[scoutIdx];
                    if (tw > 0)
                    {
                        flags = ClearBit(flags, 2);
                        waitTimer = tw;
                    }
                    else
                    {
                        GetReturnTarget(out targetX, out targetY);
                    }
                }
                else
                {
                    symX = moveDx + symX;
                    symY = moveDy + symY;
                }
            }

        Epilogue:
            cells[7]  = hntPtIdx;
            cells[8]  = flags;
            cells[9]  = TruncateToInt(symX * 100f);
            cells[10] = TruncateToInt(symY * 100f);
            cells[11] = dir;
            cells[12] = targetX;
            cells[13] = targetY;
            cells[14] = waitTimer;
            cells[15] = newlySpotted;
            return 0;
        }
    }

    // _GetEv (x, y): the number of the first event polygon whose box and outline hold the point; 0 for none, so
    // polygon 0 cannot be told from none.
    private int GetEvent(Cells cells)
    {
        int x = cells[0], y = cells[1];
        if (_events.Count > 0 && _events.Count <= _events.PointCounts.Length
            && Hosting.NativeAcceleration.AgercPointInPolygons is { } native)
        {
            int idx = native(_events.Points, _events.Boxes, _events.PointCounts, _events.Count, x, y);
            if (idx >= 0) return idx;
            if (idx == -1) return 0;
        }
        for (int i = 0; i < _events.Count; i++)
            if (_events.BoxHolds(i, x, y) && PointInPolygon(_events, i, x, y)) return i;
        return 0;
    }

    // _FindClash (polygon, edge; out: polygon, edge, contact x, y, move end x, y, at an end): from the polygon and the
    // edge the cells name, the first wall edge the move crosses, or whose distance from the move's end is at most the
    // radius. A wall is tested when its Cr entry is 1 and the move's box, grown by the radius, reaches its box. Every
    // polygon's edges start at the cells' edge, not only the first's, and its closing edge (last point to first) is never
    // tested. A crossing moves the move's end to the contact point and writes 0 for "at an end"; a near edge writes the
    // nearest point and 1 when that is one of the edge's ends.
    private int FindClash(Cells cells)
    {
        unchecked
        {
            int startPoly = cells[0];
            int startEdge = cells[1];
            if (startPoly >= 0 && startEdge >= 0 && _walls.Count > 0
                && _walls.Count <= _wallCollides.Length && _walls.Count <= _walls.PointCounts.Length
                && Hosting.NativeAcceleration.AgercFindClash is { } native)
            {
                Span<int> hit = stackalloc int[7];
                int nativeToX = _toX, nativeToY = _toY;
                int nativeRes = native(
                    _walls.X, _walls.Y, _walls.Points, _walls.Boxes, _walls.PointCounts, _wallCollides,
                    _walls.Count, _fromX, _fromY, ref nativeToX, ref nativeToY, _radius, _radiusSquared,
                    startPoly, startEdge, hit);
                if (nativeRes == 0) return 0;
                if (nativeRes == 1)
                {
                    _toX = nativeToX;
                    _toY = nativeToY;
                    WriteClash(cells, hit[0], hit[1], hit[2], hit[3], hit[6]);
                    return 1;
                }
                if (nativeRes == -2)
                    throw new OverflowException("AGERC division fault");
            }

            // The segment test reads the move as the call found it; the arithmetic reads the statics.
            int fromX = _fromX, fromY = _fromY, toX = _toX, toY = _toY;
            for (int p = startPoly; p < _walls.Count; p++)
            {
                if (_wallCollides[p] != 1) continue;
                int box = 4 * p;
                int r = _radius;
                if (!((_fromX + r >= _walls.Boxes[box] || _toX + r >= _walls.Boxes[box])
                      && (_fromX - r <= _walls.Boxes[box + 2] || _toX - r <= _walls.Boxes[box + 2])
                      && (_fromY + r >= _walls.Boxes[box + 1] || _toY + r >= _walls.Boxes[box + 1])
                      && (_fromY - r <= _walls.Boxes[box + 3] || _toY - r <= _walls.Boxes[box + 3])))
                    continue;
                int count = _walls.PointCounts[p];
                for (int k = startEdge; k < count - 1; k++)
                {
                    int j = (k + 1) % count;
                    int first = PointsPerPolygon * p + k, second = PointsPerPolygon * p + j;
                    int x1 = _walls.X[first], y1 = _walls.Y[first], x2 = _walls.X[second], y2 = _walls.Y[second];
                    int dx = x2 - x1, dy = y2 - y1;
                    int denominator = (_toX - _fromX) * dy - (_toY - _fromY) * dx;
                    if (denominator == 0) continue;
                    if (SegmentsCross(fromX, fromY, toX, toY,
                                      _walls.Points[2 * first], _walls.Points[2 * first + 1],
                                      _walls.Points[2 * second], _walls.Points[2 * second + 1]))
                    {
                        int numerator = (_fromY - y1) * dx - (_fromX - x1) * dy;
                        int contactX = (_toX - _fromX) * numerator / denominator + _fromX;
                        int contactY = (_toY - _fromY) * numerator / denominator + _fromY;
                        _toX = contactX;
                        _toY = contactY;
                        WriteClash(cells, p, k, contactX, contactY, atEnd: 0);
                        return 1;
                    }

                    // The point of the edge nearest the move's end. The DLL keeps the squared length and the end's
                    // projection as floats, each rounded once from its integer.
                    float lengthSquared = dy * dy + dx * dx;
                    float along = (y1 - _toY) * dy + (x1 - _toX) * dx;   // minus the projection
                    float projection = -along;
                    int nearX, nearY, atEnd = 1;
                    if (projection < 0)
                    {
                        nearX = x1;
                        nearY = y1;
                    }
                    else if (lengthSquared < projection)
                    {
                        nearX = x2;
                        nearY = y2;
                    }
                    else
                    {
                        // along and lengthSquared are already exact IEEE-754 floats, so hardware float division
                        // produces the exact single-precision x87 quotient with zero double rounding.
                        // Similarly, integers in [-2^24, 2^24] are exact floats, so float multiply/subtract matches
                        // SinglePrecision bit-for-bit; fall back to SinglePrecision outside the 24-bit range.
                        float ratio = along / lengthSquared;
                        const int ExactFloatBound = 1 << 24;
                        if ((uint)(x1 + ExactFloatBound) <= (2u * ExactFloatBound)
                            && (uint)(dx + ExactFloatBound) <= (2u * ExactFloatBound))
                            nearX = TruncateToInt((float)x1 - (float)dx * ratio);
                        else
                            nearX = TruncateToInt(SinglePrecision.Subtract(x1, SinglePrecision.Multiply(dx, ratio)));
                        if ((uint)(y1 + ExactFloatBound) <= (2u * ExactFloatBound)
                            && (uint)(dy + ExactFloatBound) <= (2u * ExactFloatBound))
                            nearY = TruncateToInt((float)y1 - ratio * (float)dy);
                        else
                            nearY = TruncateToInt(SinglePrecision.Subtract(y1, SinglePrecision.Multiply(ratio, dy)));
                        atEnd = 0;
                    }
                    int offX = nearX - _toX, offY = nearY - _toY;
                    if (offX * offX + offY * offY <= _radiusSquared)
                    {
                        WriteClash(cells, p, k, nearX, nearY, atEnd);
                        return 1;
                    }
                }
            }
            return 0;
        }
    }

    private void WriteClash(Cells cells, int polygon, int edge, int x, int y, int atEnd)
    {
        cells[0] = polygon;
        cells[1] = edge;
        cells[2] = x;
        cells[3] = y;
        cells[4] = _toX;
        cells[5] = _toY;
        cells[6] = atEnd;
    }

    // ---- the geometry helpers (0x10004530, 0x10004570, 0x10004620) ----

    // Which side of the line through (x1, y1) and (x2, y2) the point (x3, y3) is on: 1 for one side, -1 for the
    // other and for the line itself. The products wrap at 32 bits.
    private static int Side(int x1, int y1, int x2, int y2, int x3, int y3)
        => unchecked((y3 - y1) * (x2 - x1) > (y2 - y1) * (x3 - x1)) ? 1 : -1;

    // Whether the segments (x1, y1)-(x2, y2) and (x3, y3)-(x4, y4) cross: neither's ends are both on one side of the
    // other's line.
    private static bool SegmentsCross(int x1, int y1, int x2, int y2, int x3, int y3, int x4, int y4)
        => Side(x1, y1, x2, y2, x3, y3) * Side(x1, y1, x2, y2, x4, y4) < 1
           && Side(x3, y3, x4, y4, x1, y1) * Side(x3, y3, x4, y4, x2, y2) < 1;

    // Whether the polygon's outline holds the point: the segment from the point to (-1, -1) crosses an odd number of
    // its edges, the closing one included. The point count is read as 16 bits.
    private static bool PointInPolygon(PolygonSet set, int polygon, int x, int y)
    {
        int count = unchecked((ushort)set.PointCounts[polygon]);
        int start = 2 * PointsPerPolygon * polygon;
        int at = start;
        int crossings = 0;
        for (int edge = 0; edge < count - 1; edge++, at += 2)
            if (SegmentsCross(x, y, -1, -1, set.Points[at], set.Points[at + 1], set.Points[at + 2], set.Points[at + 3]))
                crossings++;
        if (SegmentsCross(x, y, -1, -1, set.Points[at], set.Points[at + 1], set.Points[start], set.Points[start + 1]))
            crossings++;
        return (crossings & 1) != 0;
    }

    // _ftol2 on an SSE2 processor: cvttsd2si, which truncates, and gives -2^31 for a value outside the int range.
    private static int TruncateToInt(float value)
    {
        double truncated = Math.Truncate(value);
        return truncated >= int.MinValue && truncated <= int.MaxValue ? (int)truncated : int.MinValue;
    }

    // ---- the cells ----

    // The script's cells as the export sees them: a read or write past them is native's export running past its copy.
    private readonly ref struct Cells(Span<int> values)
    {
        private readonly Span<int> _values = values;

        public int Length => _values.Length;

        public Span<int> Slice(int start, int length) => _values.Slice(start, length);

        public int this[int index]
        {
            get => index < _values.Length ? _values[index] : throw new CellPastEnd(index);
            set
            {
                if (index >= _values.Length) throw new CellPastEnd(index);
                _values[index] = value;
            }
        }
    }

    private sealed class CellPastEnd(int index) : Exception
    {
        public int Index { get; } = index;
    }
}
