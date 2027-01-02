using System.Numerics;
using System.Text.RegularExpressions;

namespace Corruption.Core;

// Based on GrabbySlappy's BellyBone.BulgeBoneWorn and SkinReading (GPL-3.0, upstream 5db6cf6).
public readonly record struct BellyCoverage(int Following, int Covered, int Split)
{
    public bool ClothingRisk => Following >= 8 && Covered * 4 >= Following;
    public bool Compatible => Following >= 8 && !ClothingRisk && Split < 3;
    public string Reason => Following < 8 ? "跟随腹骨的区域不足" : ClothingRisk ? "衣物不跟随"
        : Split >= 3 ? "皮肤接缝可能撕裂" : "可用腹部骨骼";
}

public sealed partial class BellyGrid
{
    [GeneratedRegex(@"mt_c\d{4}[bf]\d{4}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Skin();
    public static bool IsSkin(string material) => Skin().IsMatch(material);

    [Flags]
    private enum Cell { Follows = 1, SkinFollows = 2, StiffCloth = 4, StiffSkin = 8 }
    private readonly Dictionary<(int, int, int), Cell> cells = [];
    private readonly Dictionary<(int, int, int), float> mesh = [];

    public void Add(Vector3 rest, float weight)
    {
        if (!float.IsFinite(rest.LengthSquared()) || !float.IsFinite(weight)) return;
        static int Axis(float x) => (int)MathF.Floor(x / .025f);
        var key = (Axis(rest.X), Axis(rest.Y), Axis(rest.Z));
        mesh[key] = Math.Max(weight, mesh.GetValueOrDefault(key));
    }

    // Decide once per mesh and cube, so a single low-weight vertex doesn't flag its own garment.
    public void FinishMesh(bool skin)
    {
        foreach (var (key, weight) in mesh)
        {
            var flag = weight >= .1f ? (skin ? Cell.SkinFollows | Cell.Follows : Cell.Follows)
                : weight < .02f ? (skin ? Cell.StiffSkin : Cell.StiffCloth) : 0;
            if (flag != 0) cells[key] = cells.GetValueOrDefault(key) | flag;
        }
        mesh.Clear();
    }

    public BellyCoverage Measure()
    {
        int count = 0, covered = 0, split = 0;
        foreach (var cell in cells.Values)
        {
            if (!cell.HasFlag(Cell.Follows)) continue;
            count++;
            if (cell.HasFlag(Cell.StiffCloth)) covered++;
            if (cell.HasFlag(Cell.SkinFollows | Cell.StiffSkin)) split++;
        }
        return new(count, covered, split);
    }
}
