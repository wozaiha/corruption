using Corruption.Core;

namespace Corruption.Tests;

public class DetectedAnatomyTests
{
    [Fact]
    public void UntilSomethingIsSeenTheChoiceStands()
    {
        var r = new EngineRig();
        r.Save.Anatomy = Anatomy.Vagina;
        r.Engine.NoteDetectedAnatomy(null);
        Assert.Equal(Anatomy.Vagina, r.Save.OwnAnatomy);
    }

    [Fact]
    public void ManualChoiceTakesPriorityUntilAutomaticIsSelected()
    {
        var r = new EngineRig();
        r.Save.Anatomy = Anatomy.Vagina;
        r.Engine.NoteDetectedAnatomy(Anatomy.Both);
        Assert.Equal(Anatomy.Vagina, r.Engine.OwnBodyAt(r.Now).Anatomy);
        Assert.Equal(Anatomy.Vagina, r.Save.Anatomy);
        r.Engine.SetAnatomy(Anatomy.NotSet);
        Assert.Equal(Anatomy.Both, r.Engine.OwnBodyAt(r.Now).Anatomy);
    }

    [Fact]
    public void SeeingNothingLaterKeepsWhatWasSeen()
    {
        var r = new EngineRig();
        r.Engine.NoteDetectedAnatomy(Anatomy.Penis);
        // In clothes nothing shows either way.
        r.Engine.NoteDetectedAnatomy(null);
        Assert.Equal(Anatomy.Penis, r.Save.OwnAnatomy);
    }

    [Fact]
    public void ABodyThatChangesIsSeenAgain()
    {
        var r = new EngineRig();
        r.Engine.NoteDetectedAnatomy(Anatomy.Both);
        r.Engine.NoteDetectedAnatomy(Anatomy.Vagina);
        Assert.Equal(Anatomy.Vagina, r.Save.OwnAnatomy);
    }

    [Fact]
    public void AutoCacheSurvivesReloadWithoutChangingTheChoice()
    {
        var r = new EngineRig();
        r.Engine.NoteDetectedAnatomy(Anatomy.Vagina);
        r.Engine.NoteDetectedAnatomy(Anatomy.NotSet);
        var saved = JsonStore.Deserialize<CharacterSave>(JsonStore.Serialize(r.Save))!;
        Assert.Equal(Anatomy.NotSet, saved.Anatomy);
        Assert.Equal(Anatomy.Vagina, saved.OwnAnatomy);
    }

    [Fact]
    public void ModelNamesAreDistinctAndMustBeComplete()
    {
        var model = AnatomyDetection.Scan("iv_other\0iv_funyachin_a\0iv_kuritto\0iv_kuritto\0iv_omanko_b"u8);
        Assert.Equal(Anatomy.Both, Anatomies.Of(model.Flags));
        Assert.Equal(new[] { "iv_funyachin_a", "iv_kuritto" }, model.Bones);
        Assert.Equal(BodyFlags.Penis, AnatomyDetection.Scan("iv_ochinko_a\0"u8).Flags);
        Assert.Equal(BodyFlags.Vagina, AnatomyDetection.Scan("iv_omanko\0"u8).Flags);
        Assert.Equal(BodyFlags.None, AnatomyDetection.Scan("iv_other\0"u8).Flags);
    }
}
