using System;
using System.Globalization;

/// <summary>
/// The world grid of the Vara Basin (WORLD_ARCHITECTURE.md "Coordinates and grids", approved 2026-12-12): 128 m
/// generation cells, 256 m streaming tiles, 1,024 m storage regions, all counted from the basin's south-west corner at
/// (-12544, -12544) in basin metres (x east, z north). Names match the M4 planning tools exactly
/// (<c>Tools/worldmap/wm_common.py</c> <c>Grid</c>): <c>C_062_104</c>, <c>T_031_052</c>, <c>R_07_13</c>; the G1 check
/// compares them on 510 shared vectors (<c>WorldPlan/fixtures/g1_vectors.json</c>).
///
/// Pure arithmetic with no Unity types, so generation workers can call it from any thread.
/// </summary>
public static class WorldGrid
{
    public const double OriginM = -12544.0;
    public const double ExtentM = 25088.0;
    public const int CellM = 128;
    public const int TileM = 256;
    public const int RegionM = 1024;

    /// <summary>Cells per side (196), tiles per side (98).</summary>
    public const int CellsPerSide = 196;
    public const int TilesPerSide = 98;

    /// <summary>The index along one axis of the square of the given size that holds <paramref name="v"/> (floor, as Python's math.floor).</summary>
    public static int Index(double v, int size) => (int)Math.Floor((v - OriginM) / size);

    public static string CellName(double x, double z) => CellName(Index(x, CellM), Index(z, CellM));
    public static string TileName(double x, double z) => TileName(Index(x, TileM), Index(z, TileM));
    public static string RegionName(double x, double z) => RegionName(Index(x, RegionM), Index(z, RegionM));

    public static string CellName(int i, int j) => "C_" + Pad(i, 3) + "_" + Pad(j, 3);
    public static string TileName(int i, int j) => "T_" + Pad(i, 3) + "_" + Pad(j, 3);
    public static string RegionName(int i, int j) => "R_" + Pad(i, 2) + "_" + Pad(j, 2);

    /// <summary>The tile holding cell (i, j): two cells per tile side.</summary>
    public static (int, int) TileOfCell(int i, int j) => (FloorDiv(i, TileM / CellM), FloorDiv(j, TileM / CellM));

    /// <summary>The storage region holding cell (i, j): eight cells per region side.</summary>
    public static (int, int) RegionOfCell(int i, int j) => (FloorDiv(i, RegionM / CellM), FloorDiv(j, RegionM / CellM));

    /// <summary>A cell's south-west corner in basin metres.</summary>
    public static (double, double) CellMin(int i, int j) => (OriginM + (double)i * CellM, OriginM + (double)j * CellM);

    /// <summary>Parses a cell name back to its indices (C_062_104 -> 62, 104).</summary>
    public static (int, int) ParseCell(string name)
    {
        var p = name.Split('_');
        return (int.Parse(p[1], CultureInfo.InvariantCulture), int.Parse(p[2], CultureInfo.InvariantCulture));
    }

    static int FloorDiv(int a, int b) => (int)Math.Floor((double)a / b);

    /// <summary>Python's f"{n:0Wd}": zero padded to W characters including a leading minus sign.</summary>
    static string Pad(int n, int width)
    {
        if (n >= 0) return n.ToString(CultureInfo.InvariantCulture).PadLeft(width, '0');
        return "-" + (-(long)n).ToString(CultureInfo.InvariantCulture).PadLeft(width - 1, '0');
    }
}
