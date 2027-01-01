using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Corruption.Bridges;
using Corruption.Core;
using Corruption.Game;
using Dalamud.Game.ClientState.Objects.SubKinds;

namespace Corruption.Scene;

public sealed partial class SceneService
{
    private readonly SlappyClean cleaner = new();
    private readonly Dictionary<string, long> handled = new(StringComparer.OrdinalIgnoreCase);
    private (SceneEngine.CleanWindow Window, CleanTag Tag)? sentClean;
    private CleanTag? reply;
    private (PeerRecord Peer, CleanTag Tag)? received;
    private bool? accepted;
    private DateTime executing;
    internal string? CleanStatus { get; private set; }
    internal bool CleanWaiting => sentClean.HasValue;
    internal (PeerRecord Peer, CleanTag Tag)? PendingClean => accepted == null ? received : null;
    internal void AnswerClean(CleanTag tag, bool allow)
    {
        if (received?.Tag == tag) accepted = allow;
    }

    private void ResetCleaning()
    {
        cleaner.Dispose();
        if (sentClean != null) heels.PublishClean(false, null);
        if (reply != null) heels.PublishClean(true, null);
        sentClean = null;
        reply = null;
        received = null;
        accepted = null;
        executing = default;
        CleanStatus = null;
    }

    private bool CanClean(SceneEngine engine) => !Sandbox && UseSlappy && slappy.Enabled == true
        && !Plugin.ClientState.IsGPosing && !engine.Save.Hidden && !engine.IsPaused && engine.Exclusion == Exclusion.None;

    private IPlayerCharacter? CleanPeer(PeerRecord peer, IPlayerCharacter me)
        => Nearby.Any(v => v.Player.Key == peer.Key && !v.Tag.Paused && v.Distance <= 3)
            && Find(peer, me) is { } pc && PoseReader.ExclusionOf(pc) == Exclusion.None
            && Vector3.Distance(me.Position, pc.Position) <= 3 ? pc : null;

    internal void AskClean(SceneEngine.CleanWindow window, CleanPart part)
    {
        var now = DateTime.UtcNow;
        if (sentClean != null || Engine is not { } engine || !ReferenceEquals(engine.Cleaning, window)
            || now >= window.Until || !CanClean(engine) || Plugin.ObjectTable.LocalPlayer is not { } me
            || CleanPeer(window.Partner, me) == null)
        {
            CleanStatus = "需要双方启用 Corr 和 Slappy，并靠近至 3 星码内。";
            return;
        }
        var ask = new CleanTag(BondHashes.Of(window.Partner.Key), now.Ticks, part, CleanResult.Ask);
        if (!heels.PublishClean(false, ask)) { CleanStatus = "SimpleHeels 请求发送失败。"; return; }
        sentClean = (window, ask);
        CleanStatus = null;
    }

    private void UpdateCleaning(DateTime now, SceneEngine engine, IPlayerCharacter me, CleanResult? cleaned)
    {
        if (!CanClean(engine) || engine.SelfKey is not { } key)
        {
            ResetCleaning();
            return;
        }
        if (handled.Count > 32)
            foreach (var name in handled.Where(pair => pair.Value < now.AddSeconds(-30).Ticks).Select(pair => pair.Key).ToArray())
                handled.Remove(name);
        if (reply is { } old && now >= old.Until && heels.PublishClean(true, null)) reply = null;
        var mine = BondHashes.Of(key);
        if (sentClean is { } sent)
        {
            var target = CleanPeer(sent.Window.Partner, me);
            var answer = target == null ? null : heels.ReadClean(target.ObjectIndex, true, now);
            if (!ReferenceEquals(engine.Cleaning, sent.Window) || target == null || now >= sent.Window.Until)
                CleanStatus = "搭档已离开或护理时间已结束。";
            else if (answer is { Result: not CleanResult.Ask } ack && ack.Target == mine
                && ack.Id == sent.Tag.Id && ack.Part == sent.Tag.Part)
            {
                CleanStatus = ack.Result switch
                {
                    CleanResult.Done => ack.Summary +
                        (engine.CreditCleaning(sent.Window, ack.Inside, now) ? "已结算首次奖励。" : ""),
                    CleanResult.Declined => "对方未接受此次护理。",
                    CleanResult.Empty => "这个部位没有可清理的体液。",
                    _ => "对方暂时无法执行，请稍后再试。"
                };
            }
            else if (now >= sent.Tag.Until.AddSeconds(10)) CleanStatus = "未收到回执，请确认对方已更新 Corr。";
            else CleanStatus = null;
            if (CleanStatus != null)
            {
                heels.PublishClean(false, null);
                sentClean = null;
            }
        }
        if (received == null)
        {
            foreach (var v in Nearby)
            {
                if (v.Distance > 3 || v.Tag.Paused || !engine.RecentForClean(v.Player, now)
                    || CleanPeer(v.Player, me) is not { } candidate
                    || heels.ReadClean(candidate.ObjectIndex, false, now) is not { Result: CleanResult.Ask } ask
                    || ask.Target != mine || ask.Id <= handled.GetValueOrDefault(v.Player.Key)) continue;
                handled[v.Player.Key] = ask.Id;
                received = (v.Player, ask);
                accepted = settings.AutoClean switch
                {
                    1 when engine.Bonds.IsBondedWith(v.Player.Key) => true,
                    2 when engine.IsVerified && engine.Status.Partner?.Key == v.Player.Key => true,
                    3 => true,
                    _ => null
                };
                if (accepted == null && Allowed(ask)) Notify($"{v.Player.Name} 想为你舔净{CleanTag.Name(ask.Part)}，请在主页确认。");
                break;
            }
        }
        if (received is not { } request) return;
        var (who, tag) = request;
        CleanResult result;
        if (executing != default)
        {
            if (cleaned == null && now < executing.AddSeconds(2)) return;
            result = cleaned ?? CleanResult.Unavailable;
            if (result == CleanResult.Done)
                tag = tag with { Removed = cleaner.Removed, More = cleaner.Remaining > 0 };
            cleaner.Dispose();
            executing = default;
        }
        else if (now >= tag.Until || !Allowed(tag) || accepted == false || !engine.RecentForClean(who, now)
            || CleanPeer(who, me) is not { } pc || heels.ReadClean(pc.ObjectIndex, false, now) != tag)
            result = CleanResult.Declined;
        else if (accepted != true) return;
        else
        {
            executing = now;
            cleaner.Start(Plugin.CommandManager.Commands.TryGetValue("/slappy", out var cmd) ? cmd.Handler.Target : null,
                me.EntityId, me.Address, tag, slappy.Levels is { Valid: true });
            return;
        }
        if (result == CleanResult.Done)
        {
            if (tag.Inside) engine.LickedOut(who, now); else engine.CleanedBy(who, now);
            Notify($"{who.Name} 为你护理，{tag.Summary}");
        }
        reply = tag with { Target = BondHashes.Of(who.Key), Result = result };
        heels.PublishClean(true, reply);
        received = null;
        accepted = null;
    }

    private bool Allowed(CleanTag tag) => settings.AllowCleaning && (tag.Inside ? settings.CleanInside : settings.CleanSurface);
}
