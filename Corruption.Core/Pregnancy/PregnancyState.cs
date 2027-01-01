namespace Corruption.Core;

// Keep the original save values independent of the order in the settings menu.
public enum MilkConsent { Nobody = 0, Partners = 1, Anyone = 2, FatherOnly = 3, FatherAndBonds = 4 }

/// A birth, kept for the Profile's family record.
public sealed class BirthRecord
{
    public DateTime BornUtc { get; set; }
    public DateTime ConceivedUtc { get; set; }

    /// The father as `Name@World`.
    public string FatherKey { get; set; } = "";

    /// The children born, one or two. Empty for a birth from before children were kept, which was one child.
    public List<ChildRecord> Children { get; set; } = [];

    [System.Text.Json.Serialization.JsonIgnore]
    public int ChildCount => Math.Max(1, Children.Count);

    public BirthOutcome Outcome { get; set; }
    public double Nurture { get; set; }

    /// Labour: pushes counted, contractions that closed with no push, whether the last push ended it rather than time,
    /// and who was close (<see cref="Labour.Alone"/>, Someone or Close).
    public int Pushes { get; set; }
    public int Missed { get; set; }
    public bool PushedOut { get; set; }
    public int Companion { get; set; }
}

/// One character's opt-in pregnancy: roles, cycle and any pregnancy, all as timestamps so offline time counts.
/// Stored in the save.
public sealed class PregnancyState
{
    public bool LactationEnabled { get; set; } = true;
    public bool GropeOnMilk { get; set; } = true;
    public bool ShowMilk { get; set; } = true;
    public bool MilkComingTold { get; set; }

    /// Lactation: the birth it started from, when it ends, and when the milk was last emptied, which the level counts
    /// from. All default when not lactating.
    public DateTime LactationStartUtc { get; set; }
    public DateTime LactatingUntilUtc { get; set; }
    public DateTime MilkEmptiedUtc { get; set; }

    /// The reset day lactation was last looked at, and the last day with a milking in it.
    public string MilkDay { get; set; } = "";
    public string LastMilkedDay { get; set; } = "";

    /// A day ended full and unmilked: arousal builds slower until the next milking.
    public bool Aching { get; set; }

    public MilkConsent MilkedBy { get; set; } = MilkConsent.FatherAndBonds;
    public string? LactationFatherKey { get; set; }
    public int MilkingsGiven { get; set; }
    public int Milkings { get; set; }
    public string? LastMilkedBy { get; set; }

    /// Whether a birth comes with labour. Off, the baby is simply born when it's due, as before labour existed.
    public bool LabourEnabled { get; set; } = true;

    public bool ShowPush { get; set; } = true;

    /// Labour. Seconds left is null when not in labour, and counts only time logged in.
    public double? LabourSecondsLeft { get; set; }
    public double LabourSeconds { get; set; }
    public int LabourPushes { get; set; }
    public int LabourMissed { get; set; }
    public int LabourContraction { get; set; }
    public int LabourPushedContraction { get; set; } = -1;
    public int LabourCompanion { get; set; }
    public bool LabourPushedOut { get; set; }

    public bool Enabled { get; set; }
    public bool CanCarry { get; set; }
    public bool CanBreed { get; set; }
    public bool AllowUntaggedBreeders { get; set; }
    public bool AnalCanConceive { get; set; }

    /// The player's own conception chance multiplier from Settings, 0.1 to 5. 1 is the normal chance.
    public double ChanceFactor { get; set; } = 1;

    /// Day 1 of the current cycle.
    public DateTime CycleStartUtc { get; set; }

    /// Set while pregnant.
    public DateTime? ConceivedUtc { get; set; }
    public DateTime? DueUtc { get; set; }

    /// The father as `Name@World`, while pregnant.
    public string? FatherKey { get; set; }

    /// When the pregnancy was confirmed, by a test or by showing. Null while it's still secret.
    public DateTime? ConfirmedUtc { get; set; }

    /// What started the pregnancy: "scene" or the name of the plugin whose Breed did.
    public string? ConceivedSource { get; set; }

    /// The save format, for one-time migrations. 0 is a save from before pregnancies could be secret.
    public int Version { get; set; }

    /// After a birth, until this time. Default when not recovering.
    public DateTime RecoveryUntilUtc { get; set; }

    public int Conceptions { get; set; }
    public int Births { get; set; }

    /// Every birth, oldest first.
    public List<BirthRecord> BirthLog { get; set; } = [];
    public List<ChildRecord>? Expecting { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public int ChildrenBorn => BirthLog.Sum(b => b.ChildCount);

    /// Children fathered, including both twins once the family tag arrives.
    public int Fathered { get; set; }

    public double Nurture { get; set; }
    public string NurtureDay { get; set; } = "";
    public int SceneNurtureToday { get; set; }
    public double CloseSceneSecondsToday { get; set; }
    public double OtherSceneSecondsToday { get; set; }
    public MilkConsent RubbedBy { get; set; } = MilkConsent.FatherAndBonds;
    public HashSet<string> CheckUps { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public string SettledDay { get; set; } = "";
    public string SelfRubDay { get; set; } = "";
    public int RubsToday { get; set; }
    public HashSet<string> RubbedByToday { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public int KicksToday { get; set; }
    public int Kicks { get; set; }
    public DateTime LastKickUtc { get; set; }
    public int KicksTotal { get; set; }
    public int KicksFelt { get; set; }
    public int RubsReceived { get; set; }
    public int RubsGiven { get; set; }

    /// Today's craving while pregnant.
    public string CravingDay { get; set; } = "";
    public CravingKind? Craving { get; set; }
    public bool CravingMet { get; set; }
    public bool Unsatisfied { get; set; }

    /// Scene time toward a "ten minutes" craving today.
    public double CravingSeconds { get; set; }

    /// Carriers this player has been told they fathered, while those carriers stay pregnant.
    public HashSet<string> ToldFather { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, int> ToldChildren { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// The chosen look per trimester, keyed First, Second and Third.
    public Dictionary<string, TierVisual> BellyProfiles { get; set; } = [];
    public Guid? AppliedBellyProfile { get; set; }

    public Dictionary<string, TierVisual> Visuals { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
