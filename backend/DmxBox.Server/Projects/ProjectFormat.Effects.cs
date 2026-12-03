using System.Text.Encodings.Web;
using System.Text.Json;

namespace DmxBox.Server.Projects;

// The effects in a project file, and their keys of the independents.
internal static partial class ProjectFormat
{
    // An effect as the file has it: its lights and group by their places in the file's lists, and only
    // what differs from how an effect is unless it says otherwise. Its layers as effects without a number,
    // a name, a speed, fades, runs or times of their own.
    private static ProjectFileEffect FileEffect(Effect effect, StepPlaces places)
    {
        ProjectFileEffect file = FileLayer(effect, places);
        file.Number = effect.Number;
        file.Name = effect.Name;
        file.Speed = effect.Speed;
        file.FadeIn = effect.FadeIn == 0 ? null : effect.FadeIn;
        file.FadeOut = effect.FadeOut == 0 ? null : effect.FadeOut;
        file.Run = effect.Run == Effect.Loop ? null : effect.Run;
        file.Times = effect.Times == 0 ? null : effect.Times;
        file.Layers = effect.Layers.Length == 0 ? null : [.. effect.Layers.Select(layer => FileLayer(layer, places))];
        return file;
    }

    // What an effect and a layer both have.
    private static ProjectFileEffect FileLayer(Effect effect, StepPlaces places)
    {
        return new ProjectFileEffect
        {
            Kind = effect.Kind,
            Shape = effect.Shape,
            Group = effect.Group is int group ? places.Groups.GetValueOrDefault(group) : null,
            Lights = effect.Group is null ? [.. effect.Lights.Where(places.Lights.ContainsKey).Select(light => places.Lights[light])] : null,
            Size = effect.Size,
            Spread = effect.Spread,
            Direction = effect.Direction == Effect.Forward ? null : effect.Direction,
            Order = effect.Order == Effect.ByAddress ? null : effect.Order,
            Blocks = effect.Blocks == 1 ? null : effect.Blocks,
            Wings = effect.Wings == 1 ? null : effect.Wings,
            Duty = effect.Duty == 50 ? null : effect.Duty,
            Colors = effect.Colors.Length == 0 ? null : [.. effect.Colors],
            Center = effect.CenterPan is double pan && effect.CenterTilt is double tilt ? [pan, tilt] : null,
            Angle = effect.Angle == 0 ? null : effect.Angle,
            Point = effect.PointX is double x && effect.PointY is double y ? [x, y] : null,
            Seed = effect.Seed == 0 ? null : effect.Seed,
            Blend = effect.MixesAsUsual ? null : effect.Blend,
            Width = effect.Width == 100 ? null : effect.Width,
            Height = effect.Height == 100 ? null : effect.Height,
            Rotation = effect.Rotation == 0 ? null : effect.Rotation,
            Swings = effect.PanSwings == 3 && effect.TiltSwings == 2 ? null : [effect.PanSwings, effect.TiltSwings],
            Points = effect.Points.Length == 0 ? null : [.. effect.Points],
            Smooth = effect.Smooth ? true : null,
            Offset = effect.Offset == 0 ? null : effect.Offset,
            Attribute = effect.Attribute == EffectAttributes.Brightness ? null : effect.Attribute,
            Range = effect.Low == 0 && effect.High == 100 ? null : [effect.Low, effect.High],
            SpeedFactor = effect.SpeedFactor == 1 ? null : effect.SpeedFactor,
            Follows = effect.Follows == "" ? null : effect.Follows,
            Input = effect.Follows == "" || effect.Input == "" ? null : effect.Input,
            Changes = effect.Follows == "" || effect.Changes == "level" ? null : effect.Changes,
            Depth = effect.Follows == "" || effect.Depth == 100 ? null : effect.Depth,
            Disabled = effect.Disabled ? true : null,
        };
    }

    // One entry per effect number: the effect, or null for one the file does not list. A file from
    // before there were effects has none.
    private static Effect?[] EffectsOf(List<ProjectFileEffect?>? listed)
    {
        var effects = new Effect?[Effect.MaxEffects];
        foreach (ProjectFileEffect? entry in listed ?? [])
        {
            if (entry?.Number is not int number || number < 1 || number > Effect.MaxEffects)
                throw Bad($"The file has an effect without a number from 1 to {Effect.MaxEffects}.");
            if (effects[number - 1] is not null)
                throw Bad($"The file lists effect {number} twice.");

            try
            {
                effects[number - 1] = EffectOf(entry, number).Checked();
            }
            catch (DeskException e)
            {
                throw Bad($"Effect {number} in the file cannot be used. {e.Message}");
            }
        }

        return effects;
    }

    // An effect, or a layer of effect "number", as the file has it, not yet checked.
    private static Effect EffectOf(ProjectFileEffect entry, int number)
    {
        if (entry.Center is { Count: not 2 } || entry.Point is { Count: not 2 } || entry.Swings is { Count: not 2 } || entry.Range is { Count: not 2 })
            throw Bad($"Effect {number} in the file has a center, a point, swings or a range that are not a pair of numbers.");

        return new Effect(number, entry.Name ?? "", entry.Kind ?? "", entry.Shape ?? "")
        {
            Group = entry.Group is > 0 ? entry.Group : null,
            Lights = [.. entry.Lights ?? []],
            Speed = entry.Speed ?? 30,
            Size = entry.Size ?? 100,
            Spread = entry.Spread ?? 100,
            Direction = entry.Direction ?? Effect.Forward,
            Order = entry.Order ?? Effect.ByAddress,
            Blocks = entry.Blocks ?? 1,
            Wings = entry.Wings ?? 1,
            FadeIn = entry.FadeIn ?? 0,
            FadeOut = entry.FadeOut ?? 0,
            Duty = entry.Duty ?? 50,
            Colors = [.. (entry.Colors ?? []).Select(color => color ?? "")],
            CenterPan = entry.Center?[0],
            CenterTilt = entry.Center?[1],
            Angle = entry.Angle ?? 0,
            PointX = entry.Point?[0],
            PointY = entry.Point?[1],
            Seed = entry.Seed ?? 0,
            Blend = entry.Blend ?? Effect.UsualBlend,
            Width = entry.Width ?? 100,
            Height = entry.Height ?? 100,
            Rotation = entry.Rotation ?? 0,
            PanSwings = entry.Swings?[0] ?? 3,
            TiltSwings = entry.Swings?[1] ?? 2,
            Points = [.. entry.Points ?? []],
            Smooth = entry.Smooth ?? false,
            Run = entry.Run ?? Effect.Loop,
            Times = entry.Times ?? 0,
            Offset = entry.Offset ?? 0,
            Attribute = entry.Attribute ?? EffectAttributes.Brightness,
            Low = entry.Range?[0] ?? 0,
            High = entry.Range?[1] ?? 100,
            SpeedFactor = entry.SpeedFactor ?? 1,
            Follows = entry.Follows ?? "",
            Input = entry.Input ?? "",
            Changes = entry.Changes ?? "level",
            Depth = entry.Depth ?? 100,
            Disabled = entry.Disabled ?? false,
            Layers = [.. (entry.Layers ?? []).Select(layer => EffectOf(layer ?? throw Bad($"Effect {number} in the file has a layer that is missing."), number))],
        };
    }

    // The effect of each effect key of the independents; a file without them has them where they are on a new desk.
    private static int[] EffectIndependentsOf(List<int>? listed)
    {
        if (listed is null)
            return Desk.DefaultEffectIndependents();
        if (listed.Count != Desk.EffectIndependentCount)
            throw Bad($"The file lists {listed.Count} effect independents; there must be {Desk.EffectIndependentCount}.");

        CheckKeys(listed, "Effect independent", ("effect", "effects"), Effect.MaxEffects);
        return [.. listed];
    }
}
