namespace DmxBox.Server.Projects;

/// <summary>
/// What a project of version 13 could hold at most, and whether a project goes beyond it. Up to version 13 a
/// project had 1 to 8 universes, 128 memories, 64 effects and 64 sounds; version 14 has up to 16, 512, 512 and
/// 512. An older program refuses a number it does not know, so a project that uses one says version 14. So
/// does one with a cue at a time of the timecode from outside, which version 14 brought too.
/// </summary>
internal static partial class ProjectFormat
{
    private const int Version13Universes = 8;
    private const int Version13Memories = 128;
    private const int Version13Effects = 64;
    private const int Version13Sounds = 64;

    /// <summary>
    /// True for a project that an older program could not hold: more than 8 universes, or a memory, an
    /// effect or a sound numbered beyond 128, 64 and 64, stored, bound to a key, played by a step or a
    /// control of the console, or with a note.
    /// </summary>
    private static bool BeyondVersion13(ProjectContent project)
    {
        if (project.Universes > Version13Universes)
            return true;

        bool memories = project.Looks.Skip(Version13Memories).Any(look => look is not null)
            || project.Sequences.Skip(Version13Memories).Any(sequence => sequence is not null)
            || project.MemoryNotes.Skip(Version13Memories).Any(note => note.Length > 0)
            || project.MemoryIndependents.Any(memory => memory > Version13Memories);
        bool effects = project.Effects.Skip(Version13Effects).Any(effect => effect is not null)
            || project.EffectIndependents.Any(effect => effect > Version13Effects);
        bool sounds = project.Sounds.Skip(Version13Sounds).Any(sound => sound is not null)
            || project.SoundIndependents.Any(sound => sound > Version13Sounds);
        if (memories || effects || sounds)
            return true;

        IEnumerable<Step> steps = project.Stack.Select(entry => entry.Step)
            .Concat(project.Sequences.OfType<Sequence>().SelectMany(sequence => sequence.Steps));
        if (steps.Any(StepBeyondVersion13))
            return true;

        return project.Console is { } console
            && console.Pages.SelectMany(page => page.Controls).SelectMany(control => control.Targets).Any(TargetBeyondVersion13);
    }

    // A step of a memory, an effect or a sound numbered beyond what version 13 had, or a cue at a moment of such a
    // sound or at a time of the timecode.
    private static bool StepBeyondVersion13(Step step)
    {
        return (step.IsMemory && step.Number > Version13Memories)
            || (step.IsEffect && step.Number > Version13Effects)
            || (step.IsSound && step.Number > Version13Sounds)
            || step.At is { Sound: > Version13Sounds or SoundTime.Timecode };
    }

    private static bool TargetBeyondVersion13(ConsoleTarget target)
    {
        return target.Kind switch
        {
            ConsoleTarget.MemoryKind => target.Number > Version13Memories,
            ConsoleTarget.EffectKind => target.Number > Version13Effects,
            ConsoleTarget.SoundKind => target.Number > Version13Sounds,
            _ => false,
        };
    }
}
