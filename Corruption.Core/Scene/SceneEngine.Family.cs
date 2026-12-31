namespace Corruption.Core;

public sealed partial class SceneEngine
{
    private readonly Dictionary<string, KinTag> kins = new(StringComparer.OrdinalIgnoreCase);
    private KinTag? lastKin;
    private bool refreshKin;

    public KinTag? KinOf(PeerRecord player) => kins.TryGetValue(player.Key, out var kin) ? kin : null;

    public KinTag? OwnKin()
    {
        var p = save.Pregnancy;
        if (!p.Enabled || save.Hidden || save.Setup is null || IsExcluded) return null;
        var expecting = PregnancyBook.IsConfirmed(p) ? PregnancyBook.ChildrenExpected(p) : 0;
        var born = p.ChildrenBorn;
        if (born == 0 && p.Fathered == 0 && expecting == 0) return null;
        return KinTag.Of(born, p.Fathered, 0, expecting);
    }

    private void PublishKin()
    {
        var tag = OwnKin();
        if (!refreshKin && tag == lastKin) return;
        if (!host.PublishKinTag(tag?.Format())) return;
        lastKin = tag;
        refreshKin = false;
    }
}
