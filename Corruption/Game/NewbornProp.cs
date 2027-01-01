using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Corruption.Core;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using CharacterStruct = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;
using GameObjectStruct = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;
using ObjectKind = FFXIVClientStructs.FFXIV.Client.Game.Object.ObjectKind;

namespace Corruption.Game;

/// The newborn that slides out during labour: one character made on this client only, drawn as a minion's model the
/// game already has, and put in place each frame by BellyRenderer. Nobody else sees it, and nothing is saved or sent.
///
/// The way a character is made, stripped and taken away again is Slappy & Grabby's (GPL-3.0), which makes its leash
/// and toys like this. All of it runs on the framework thread.
internal sealed unsafe class NewbornProp : IDisposable
{
    /// The game makes its own GPose characters in the first slots, so ours never goes there.
    private const int FirstSlot = 10;
    private const int LastSlot = 240;

    /// Hidden for this long before it's deleted: deleted at once, something of it could still be being drawn.
    private const double GoneAfterSeconds = 0.4;

    /// What the choice with no minion named is called.
    public const string SwaddledName = "襁褓中的新生儿";

    /// The swaddled newborn's own model, which Penumbra puts on the object.
    public NewbornLook Look { get; } = new();

    private readonly BirthDisplay display = new();
    private enum Stage { Idle, Created, Assigned, Drawn, Retiring }
    private Stage stage;
    private uint entityId;
    private ushort objectIndex;
    private ObjectKind kind;
    private long deleteAt, retryAt;
    private Vector3 position;
    private Quaternion rotation;
    private float scale;
    private uint lastTerritory;
    private bool blockedUntilIdle;
    internal float? Preview;
    internal bool CanPreview => !display.Active && !blockedUntilIdle;
#if DEBUG
    internal bool StopRequested;
    internal string Diagnostics => $"对象 {stage switch { Stage.Created => "已创建", Stage.Assigned => "已分配", Stage.Drawn => "显示中", Stage.Retiring => "等待回收", _ => "无" }}" +
        (IsOut ? $" · 槽位 {index} · 模型 {madeModel}" : "") +
        $" · 进度 {shown:P0} · 临时合集 {(Look.HasCollection ? "已创建" : "无")}";
#endif
    private List<(string Name, uint Model)>? minions;
    private string? selected;
    private (string Name, uint Model) selection;

    private ushort index;
    private nint address;
    private uint madeModel;
    private bool madeSwaddled;
    private int assignTries;
    private int collectionGeneration;
    private float shown;
    private long lastTick;

    /// Why there's no newborn to show, or null.
    public string? Problem { get; private set; }

    internal bool IsOut => stage != Stage.Idle;
    internal bool Drawn => stage == Stage.Drawn;
    internal bool NeedsUpdate => Preview != null ||
#if DEBUG
        StopRequested ||
#endif
        IsOut || display.Active || blockedUntilIdle;

    /// Every minion by its local name, with the model it's drawn as. Read once.
    public IReadOnlyList<(string Name, uint Model)> Minions
    {
        get
        {
            if (minions is not null) return minions;
            var list = new List<(string, uint)>();
            try
            {
                foreach (var row in Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Companion>())
                {
                    var name = row.Singular.ExtractText();
                    if (name.Length == 0 || row.Model.RowId == 0) continue;
                    list.Add((name, row.Model.RowId));
                }
            }
            catch (Exception e)
            {
                Plugin.Log.Warning(e, "Newborn: the minion list couldn't be read.");
            }
            return minions = [.. list.OrderBy(m => m.Item1, StringComparer.OrdinalIgnoreCase)];
        }
    }

    /// The model for the chosen minion, or with none chosen the one the swaddled newborn is hung on. 0: none.
    public (string Name, uint Model) ModelFor(string chosen)
    {
        if (string.IsNullOrEmpty(chosen)) return (SwaddledName, Look.Model);
        if (chosen == selected) return selection;
        selected = chosen;
        foreach (var minion in Minions)
            if (string.Equals(minion.Name, chosen, StringComparison.OrdinalIgnoreCase)) return selection = minion;
        return selection = ("", 0);
    }

    internal void Reset()
    {
        display.Reset();
        blockedUntilIdle = false;
        Problem = null;
        retryAt = 0;
        Preview = null;
#if DEBUG
        StopRequested = false;
#endif
    }

    internal void Update(SceneEngine? engine, Settings settings, bool blocked, bool lying, Mods.PenumbraIpc penumbra)
    {
        var now = Environment.TickCount64;
        var here = Plugin.ClientState.TerritoryType;
        if (here == 0 || (lastTerritory != 0 && here != lastTerritory && (IsOut || display.Active)))
        {
            Reset();
            blocked = true;
        }
        lastTerritory = here;
#if DEBUG
        if (StopRequested)
        {
            Reset();
            blockedUntilIdle = engine?.InLabour == true;
        }
#endif
        if (blocked || !settings.ShowNewborn || engine?.InLabour == true) Preview = null;
        var preview = Preview;
        if (engine?.InLabour != true) blockedUntilIdle = false;
        if (!IsOut && !display.Active && preview == null && engine?.InLabour != true) return;
        try
        {
            if (IsOut && !StillThere()) Forget();
            if (stage == Stage.Retiring)
            {
                if (now >= deleteAt) Delete();
                if (IsOut) return;
            }
            if (blocked || engine == null || Plugin.ObjectTable.LocalPlayer is not { } me ||
                !settings.ShowNewborn || (preview == null && (!settings.LieInLabour || blockedUntilIdle)))
            {
                display.Reset();
                Retire(now);
                return;
            }
            var p = engine.Save.Pregnancy;
            var target = display.Update(now, engine.InLabour, lying, p.ChildrenBorn, p.LabourPushes,
                engine.PushesNeeded, me.Position, me.Rotation);
            if (preview is { } forced) target = (forced, me.Position, me.Rotation);
            if (target is not { Amount: > 0 } t || !float.IsFinite(t.Position.LengthSquared()) || !float.IsFinite(t.Rotation))
            {
                Retire(now);
                return;
            }
            var chosen = settings.NewbornMinion ?? "";
            var swaddled = chosen.Length == 0;
            if (swaddled && !penumbra.IsAvailable)
            {
                Problem = "襁褓需要 Penumbra，也可以改选游戏宠物。";
                Retire(now);
                return;
            }
            if (now < retryAt) return;
            var model = ModelFor(chosen).Model;
            if (IsOut && (model != madeModel || madeSwaddled != swaddled ||
                (swaddled && collectionGeneration != penumbra.Generation)))
            {
                Retire(now);
                return;
            }
            if (model == 0 || (swaddled && !Look.Ready()))
            {
                Problem = swaddled ? Look.Problem ?? "正在准备襁褓模型。" : "找不到选中的宠物。";
                return;
            }
            if (!IsOut)
            {
                if (!Make(model, t.Position)) { retryAt = now + 2000; Look.Dispose(); return; }
                madeSwaddled = swaddled;
                assignTries = 0;
                collectionGeneration = penumbra.Generation;
                lastTick = now;
                return;
            }
            if (!StillThere()) { Forget(); return; }
            var obj = (GameObjectStruct*)address;
            if (stage == Stage.Created || stage == Stage.Assigned)
            {
                // A newly created object can take several frames to appear in Penumbra.
                if (swaddled && !Look.Assign(objectIndex))
                {
                    if (++assignTries < 5) return;
                    Problem = "Penumbra 未能将临时合集分配给新生儿。";
                    retryAt = now + 2000;
                    Retire(now);
                    return;
                }
                if (stage == Stage.Created) { stage = Stage.Assigned; return; }
                if (!StillThere()) { Forget(); return; }
                Dress((CharacterStruct*)address, madeModel);
                Nameless(address);
                obj->EnableDraw();
                stage = Stage.Drawn;
            }
            var seconds = Math.Clamp((now - lastTick) / 1000f, 0f, 0.1f);
            lastTick = now;
            shown = preview ?? BirthSlide.Step(shown, t.Amount, seconds);
            scale = float.IsFinite(settings.NewbornSize) ? Math.Clamp(settings.NewbornSize, .2f, 3f) : 1;
            (position, rotation) = BirthSlide.Place(SlideShape.Default, t.Position, t.Rotation, shown, scale);
            obj->SetPosition(position.X, position.Y, position.Z);
            obj->SetRotation(t.Rotation);
        }
        catch (Exception ex)
        {
            Problem = "新生儿显示失败，已停止本次显示。";
            Plugin.Log.Warning(ex, "Newborn update failed");
            blockedUntilIdle = true;
            display.Reset();
            Preview = null;
            Retire(now);
        }
    }

    // Keep the independently spawned model aligned after the game updates its transform.
    internal void Place()
    {
        if (!Drawn || !StillThere() || scale <= 0 || !float.IsFinite(position.LengthSquared())) return;
        var draw = ((GameObjectStruct*)address)->DrawObject;
        if (draw == null || draw->GetObjectType() != FFXIVClientStructs.FFXIV.Client.Graphics.Scene.ObjectType.CharacterBase) return;
        draw->Object.Position = position;
        draw->Object.Rotation = rotation;
        draw->Object.Scale = new Vector3(scale);
        var skeleton = ((CharacterBase*)draw)->Skeleton;
        if (skeleton == null) return;
        skeleton->Transform.Position = position;
        skeleton->Transform.Rotation = rotation;
        skeleton->Transform.Scale = new Vector3(scale);
    }

    private bool StillThere()
    {
        var manager = ClientObjectManager.Instance();
        if (manager == null || index >= manager->BattleCharas.Length) return false;
        var obj = manager->GetObjectByIndex(index);
        return obj != null && (nint)obj == address && obj->ObjectKind != ObjectKind.None &&
            obj->ObjectKind == kind && obj->ObjectIndex == objectIndex && obj->EntityId == entityId &&
            (stage is Stage.Created or Stage.Assigned || ((CharacterStruct*)obj)->ModelContainer.ModelCharaId == madeModel);
    }

    private bool Make(uint model, Vector3 at)
    {
        if (Plugin.ObjectTable.LocalPlayer is not { } me) return false;
        var manager = ClientObjectManager.Instance();
        if (manager == null) return false;
        try
        {
            for (var slot = FirstSlot; slot < Math.Min(LastSlot, manager->BattleCharas.Length); slot++)
            {
                if (manager->BattleCharas[slot].ObjectKind != ObjectKind.None) continue;
                var made = manager->CreateBattleCharacter((uint)slot);
                if (made >= manager->BattleCharas.Length) break;
                var chara = (CharacterStruct*)manager->GetObjectByIndex((ushort)made);
                if (chara == null) break;
                // Take ownership before setup so a failed copy can also be retired.
                index = (ushort)made;
                address = (nint)chara;
                objectIndex = chara->ObjectIndex;
                entityId = chara->EntityId;
                kind = chara->ObjectKind;
                madeModel = model;
                stage = Stage.Created;
                // Set up from you, then everything of yours taken off it again.
                chara->CharacterSetup.CopyFromCharacter((CharacterStruct*)me.Address, CharacterSetupContainer.CopyFlags.Position);
                ForgetCopiedEffects(chara);
                Dress(chara, model);
                Nameless((nint)chara);
                var obj = (GameObjectStruct*)chara;
                Unparent(obj->ObjectIndex);
                obj->SetPosition(at.X, at.Y, at.Z);
                entityId = obj->EntityId;
                kind = obj->ObjectKind;
                Problem = null;
                Plugin.Log.Information($"Newborn: made as client object {made}, model {model}.");
                return true;
            }
            Problem = "游戏没有空闲的客户端角色槽位。";
        }
        catch (Exception e)
        {
            Problem = "无法创建新生儿对象。";
            Plugin.Log.Warning(e, "Newborn: making the character failed.");
            Retire(Environment.TickCount64);
        }
        return false;
    }

    /// To Penumbra a copy of you is you. This one isn't: none of your mods or outfit on it.
    private static void Unparent(int objectIndex)
    {
        try
        {
            Plugin.PluginInterface.GetIpcSubscriber<int, int, int>("Penumbra.SetCutsceneParentIndex.V5").InvokeFunc(objectIndex, -1);
        }
        catch (Exception)
        {
            // No Penumbra: nothing to undo.
        }
    }

    // Clear only copied effect flags and statuses. VfxContainer belongs to the game.
    private static void ForgetCopiedEffects(CharacterStruct* c)
    {
        c->Effects.StatusEffects = default;
        var statuses = &((BattleChara*)c)->StatusManager;
        statuses->Status.Clear();
        statuses->NumValidStatuses = 0;
    }

    /// No name over it and no targeting it.
    private static void Nameless(nint actor)
    {
        var c = (CharacterStruct*)actor;
        c->NameId = 0;
        c->EventHandlerNameId = 0;
        c->TransformationNameId = 0;
        var obj = (GameObjectStruct*)actor;
        obj->BaseId = 0;
        obj->LayoutId = 0;
        obj->TargetableStatus &= ~ObjectTargetableFlags.IsTargetable;
        var name = obj->Name;
        if (name.Length > 0 && name[0] != 0) name.Clear();
    }

    /// Its look: the minion's model and nothing else. A real race stays in the customize data, since the game and
    /// Penumbra look the clan up for everyone and clan 0 is past their tables.
    private static void Dress(CharacterStruct* c, uint model)
    {
        c->ModelContainer.ModelCharaId = (int)model;
        c->ModelContainer.ModelSkeletonId = 0;
        c->DrawData.CustomizeData = default;
        ref var look = ref c->DrawData.CustomizeData;
        look.Race = 1;
        look.Sex = 0;
        look.BodyType = 1;
        look.Height = 50;
        look.Tribe = 1;
        for (var slot = 0; slot < 10; slot++) c->DrawData.Equipment((DrawDataContainer.EquipmentSlot)slot) = default;
        for (var slot = 0; slot < 2; slot++) c->DrawData.Weapon((DrawDataContainer.WeaponSlot)slot).ModelId = default;
    }

    private void Retire(long now)
    {
        if (!IsOut || stage == Stage.Retiring) return;
        if (!StillThere()) { Forget(); return; }
        try { ((GameObjectStruct*)address)->DisableDraw(); }
        catch (Exception e) { Plugin.Log.Warning(e, "Newborn: hiding failed"); }
        if (!StillThere()) { Forget(); return; }
        madeModel = (uint)((CharacterStruct*)address)->ModelContainer.ModelCharaId;
        stage = Stage.Retiring;
        deleteAt = now + (long)(GoneAfterSeconds * 1000);
    }

    private void Forget()
    {
        stage = Stage.Idle;
        address = 0;
        shown = scale = 0;
        Look.Dispose();
    }

    private void Delete()
    {
        try
        {
            if (StillThere()) ClientObjectManager.Instance()->DeleteObjectByIndex(index, 0);
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning(ex, "Newborn: deletion failed");
            deleteAt = Environment.TickCount64 + 1000;
            return;
        }
        Forget();
    }

    public void Dispose()
    {
        Retire(Environment.TickCount64);
        if (IsOut) Delete();
        Look.Dispose();
    }
}
