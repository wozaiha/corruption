using Corruption.Core;
using Corruption.Bridges;
using System.Numerics;

namespace GrabbySlappy;

// Stand-ins for the internal pose event and snapshot layout, not live Slappy objects.
internal class KeptPiece { public nint Shooter; }
internal record struct Anchor(Vector3 Rest, Vector3 Normal, bool OwnSkin);
internal class KeptBlob : KeptPiece { public Anchor Anchor = new(Vector3.Zero, Vector3.UnitZ, true); }
internal class Point : KeptBlob { public int State = 2; }
internal class KeptStrand : KeptPiece { public Point[] P = [new(), new(), new() { State = 4 }]; }

internal static class KeptSyncBytes
{
    internal static bool KeptSyncRead(byte[] data, string[] looks, List<KeptBlob> blobs, List<KeptStrand> strands,
        List<string>? keys, List<string>? other)
    {
        blobs.Add(new());
        strands.Add(new());
        return data.Length == 1;
    }
}

internal static class SkinLibrary
{
    internal class Vertex
    {
        internal Vector3 WireRest => Vector3.Zero;
        public Vector3 RestNormal = Vector3.UnitZ;
        public bool OwnSkin = true;
        public int[] Bones = [0, 1];
        public float[] Weights = [.1f, .9f];
    }
    internal class Cloud
    {
        public bool[] GenitalBone = [];
        public int Read = 1;
        public List<Vertex> Vertices = [new()];
        public List<string> BoneNames = ["j_ude_a_l", "j_f_hoho_l"];
    }
    internal static Cloud Skin(nint actor) => new();
}

internal static class KeptAnchors
{
    internal static int KeptPlace(SkinLibrary.Cloud cloud, Anchor anchor, out bool covered)
    {
        covered = false;
        return 0;
    }
}

public class SlappySurfaceTests
{
    private class Snapshot
    {
        public string[] Pages = ["AQ=="];
        public string[][] Looks = [["default"]];
    }

    [Fact]
    public void RestoredPagesCountEachStrandOnlyOnce()
    {
        var regions = new SlappyRegions();
        var skin = regions.Read(new Snapshot(), 1, new(1, 1));
        Assert.Equal(5, skin.Face);
        Assert.Equal(SkinRegion.Face, skin.Regions);
        Assert.Null(regions.Read(new Snapshot { Pages = ["?"] }, 1, new(1, 1)).Regions);
        Assert.Equal(SkinRegion.None, SlappyRegions.Region("j_kao", true, -1));
        Assert.Equal(SkinRegion.None, SlappyRegions.Region("j_f_hoho", false, 1));
        Assert.Equal(SkinRegion.LeftArm, SlappyRegions.Region("j_ude_b_l", true, 0));
        Assert.Equal(SkinRegion.RightLeg, SlappyRegions.Region("j_asi_a_r", true, 0));
    }

    [Fact]
    public void OnlyLocalOwnerAndOtherShooterSurviveAndReloadDetaches()
    {
        var fluid = new KeptFluid();
        var reader = new SlappyLandings();
        Assert.Empty(reader.Sample(fluid, 9, 10, 1)!);
        fluid.Fire(9, new KeptBlob { Shooter = 10 });
        fluid.Fire(8, new KeptBlob { Shooter = 12 });
        fluid.Fire(9, new KeptBlob { Shooter = 12 });
        fluid.Fire(9, new KeptStrand { Shooter = 12 });
        Assert.Equal(5, Assert.Single(reader.Sample(fluid, 9, 10, 1)!).Value);
        Assert.Empty(reader.Sample(fluid, 9, 10, 1)!);
        fluid.Fire(9, new KeptBlob { Shooter = 12 });
        Assert.Empty(reader.Sample(fluid, 9, 10, 2)!);
        var replacement = new KeptFluid();
        Assert.Empty(reader.Sample(replacement, 9, 10, 2)!);
        Assert.False(fluid.Listening);
        Assert.True(replacement.Listening);
        reader.Dispose();
        Assert.False(replacement.Listening);
    }
}
