namespace Corruption.Core;

public enum LabourCue { Contraction, Push, Birth }

public sealed class LabourCues
{
    private PregnancyState? tracking;
    private int opened;
    private int pushes;
    private int born;

    public LabourCue? Update(PregnancyState? state)
    {
        if (state is null || !Labour.IsOn(state))
        {
            var delivered = state != null && tracking == state && state.ChildrenBorn > born;
            tracking = null;
            return delivered ? LabourCue.Birth : null;
        }

        var elapsed = Labour.Elapsed(state);
        var window = Labour.IsOpenAt(elapsed) ? Labour.ContractionAt(elapsed) : -1;
        LabourCue? cue = null;
        // Entering midway through labour establishes a baseline without replaying old events.
        if (tracking == state)
        {
            if (state.LabourPushes > pushes) cue = LabourCue.Push;
            else if (window >= 0 && window != opened) cue = LabourCue.Contraction;
        }
        else born = state.ChildrenBorn;
        tracking = state;
        pushes = state.LabourPushes;
        opened = window;
        return cue;
    }
}
