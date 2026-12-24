namespace Corruption.Core;

/// Ranks bought with Sins, each adding a little scene XP, at a cost that climbs with every rank. Prestige starts them over.
public static class Indulgences
{
    public const int BaseCost = 300;
    public const double CostGrowth = 1.35;
    public const double XpPerRank = 0.02;

    /// The base cost of the rank after <paramref name="rank"/>: 300 × 1.35^rank, to the nearest 5.
    public static long Cost(int rank)
    {
        var raw = BaseCost * Math.Pow(CostGrowth, Math.Max(0, rank));
        return (long)Math.Min(1e15, Math.Round(raw / 5, MidpointRounding.AwayFromZero) * 5);
    }

    /// What the next rank costs this character. Only Fallen Angel's discount applies, rounded up.
    public static long PriceFor(CharacterSave save)
        => (long)Math.Ceiling(Cost(save.IndulgenceRank) * ModifierBook.For(save).IndulgencePrice - 1e-9);

    /// The tick XP factor for a rank.
    public static double Factor(int rank) => 1 + XpPerRank * Math.Max(0, rank);

    /// Null when bought, otherwise why not.
    public static string? Buy(CharacterSave save)
    {
        if (save.Setup is null) return "请先完成个人资料设置。";
        var price = PriceFor(save);
        if (!Sins.TrySpend(save.Wallet, price)) return $"升级放纵还差 {price - save.Wallet.Sins} 枚罪币。";
        save.IndulgenceRank++;
        return null;
    }
}
