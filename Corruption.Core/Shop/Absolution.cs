namespace Corruption.Core;

/// Sins spent to hold fading off: the decay grace counts from when Absolution ends, so it's bought before a break.
public static class Absolution
{
    public const int Price = 200;
    public static readonly TimeSpan Adds = TimeSpan.FromDays(3);
    public static readonly TimeSpan Cap = TimeSpan.FromDays(14);

    /// Only while decay is on: with it off there's nothing to hold off.
    public static bool Offered(CharacterSave save) => save.Setup is { Decay: not DecayMode.Off };

    public static bool IsActive(CharacterSave save, DateTime now) => save.AbsolvedUntilUtc > now;

    /// When Absolution would end if bought now: 3 days on from now, or from its current end.
    public static DateTime EndIfBought(CharacterSave save, DateTime now)
        => (IsActive(save, now) ? save.AbsolvedUntilUtc : now) + Adds;

    /// Why it can't be bought now, or null when it can.
    public static string? Refusal(CharacterSave save, DateTime now)
        => save.Setup is null ? "请先完成个人资料设置。"
            : !Offered(save) ? "你已关闭衰减，无需赦免。"
            : EndIfBought(save, now) > now + Cap ? $"赦免时长不能超过 {Cap.TotalDays:0} 天。"
            : save.Wallet.Sins < Price ? $"购买赦免还差 {Price - save.Wallet.Sins} 枚罪币。"
            : null;

    /// Null when bought, otherwise why not, with nothing taken. Apply fading owed up to now first.
    public static string? Buy(CharacterSave save, DateTime now)
    {
        if (Refusal(save, now) is { } refusal) return refusal;
        if (!Sins.TrySpend(save.Wallet, Price)) return $"购买赦免还差 {Price - save.Wallet.Sins} 枚罪币。";
        save.AbsolvedUntilUtc = EndIfBought(save, now);
        return null;
    }
}
