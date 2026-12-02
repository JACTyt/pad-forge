using PadForge.Core.Profiles;

namespace PadForge.Core.Mapping;

/// <summary>"Target ← source" assignment for one control of the virtual pad. Source <see cref="ControlRef.None"/> = disabled.</summary>
public sealed record TargetBinding(ControlRef Target, ControlRef Source, float? Threshold = null, bool Invert = false)
{
    public bool IsIdentity => Source == Target && Threshold is null && !Invert;
}

/// <summary>
/// Editor model: every target control has exactly one source. Converts to/from profile rules so that the
/// mapping engine (rules consume their sources, unmapped controls pass through) produces exactly that table.
/// Rules the table cannot express (half-axis or macro targets, several sources per target) are kept as extra rules.
/// </summary>
public static class MappingTable
{
    /// <summary>Controls the virtual pad of <paramref name="kind"/> exposes, in display order.</summary>
    public static IReadOnlyList<ControlRef> TargetsFor(VirtualPadKind kind)
    {
        var buttons = new List<PadButton>
        {
            PadButton.South, PadButton.East, PadButton.West, PadButton.North,
            PadButton.LeftShoulder, PadButton.RightShoulder,
            PadButton.Back, PadButton.Start, PadButton.Guide,
            PadButton.LeftStick, PadButton.RightStick,
            PadButton.DpadUp, PadButton.DpadDown, PadButton.DpadLeft, PadButton.DpadRight,
        };
        switch (kind)
        {
            case VirtualPadKind.DualShock4:
                buttons.Add(PadButton.Touchpad);
                break;
            case VirtualPadKind.DualSense:
                buttons.Add(PadButton.Touchpad);
                buttons.Add(PadButton.Misc);
                break;
            // Xbox Series X|S is emulated over the Xbox 360 protocol, which has no Share button.
            case VirtualPadKind.Switch2Pro:
                buttons.Add(PadButton.Misc);    // Capture
                buttons.Add(PadButton.Paddle1); // GL
                buttons.Add(PadButton.Paddle2); // GR
                break;
        }

        var targets = buttons.Select(ControlRef.Button).ToList();
        targets.Add(ControlRef.Trigger(PadTrigger.Left));
        targets.Add(ControlRef.Trigger(PadTrigger.Right));
        targets.Add(ControlRef.Axis(PadAxis.LeftX));
        targets.Add(ControlRef.Axis(PadAxis.LeftY));
        targets.Add(ControlRef.Axis(PadAxis.RightX));
        targets.Add(ControlRef.Axis(PadAxis.RightY));
        return targets;
    }

    public sealed record Table(IReadOnlyList<TargetBinding> Bindings, IReadOnlyList<MapRule> ExtraRules);

    public static Table FromRules(IEnumerable<MapRule> rules, IReadOnlyList<ControlRef> targets)
    {
        var bindings = targets.ToDictionary(t => t, t => new TargetBinding(t, t));
        var extra = new List<MapRule>();
        var assigned = new HashSet<ControlRef>();

        foreach (var rule in rules)
        {
            if (!ControlRef.TryParse(rule.From, out var from) || !ControlRef.TryParse(rule.To, out var to)
                || from.Kind is ControlKind.None or ControlKind.Macro)
            {
                extra.Add(rule);
                continue;
            }

            if (to.Kind == ControlKind.None)
            {
                // "X → none": X is disabled as a source; its own target loses identity only if not reassigned.
                if (bindings.TryGetValue(from, out var self) && !assigned.Contains(from) && self.Source == from)
                    bindings[from] = self with { Source = ControlRef.None };
                continue;
            }

            if (bindings.ContainsKey(to) && assigned.Add(to))
            {
                bindings[to] = new TargetBinding(to, from, rule.Threshold, rule.Invert);
                continue;
            }
            extra.Add(rule);
        }

        return new Table(targets.Select(t => bindings[t]).ToList(), extra);
    }

    public static List<MapRule> ToRules(IEnumerable<TargetBinding> bindings, IEnumerable<MapRule>? extraRules = null)
    {
        var list = bindings.ToList();

        // Controls whose physical value must not pass through untouched:
        // sources routed elsewhere, and targets fed by something other than themselves.
        var consumed = new HashSet<ControlRef>();
        foreach (var b in list)
        {
            if (b.Source != b.Target && b.Source.Kind != ControlKind.None) consumed.Add(b.Source);
            if (!b.IsIdentity) consumed.Add(b.Target);
        }

        var rules = new List<MapRule>();
        var froms = new HashSet<ControlRef>();
        foreach (var b in list)
        {
            if (b.Source.Kind == ControlKind.None) continue;
            if (b.IsIdentity && !consumed.Contains(b.Source)) continue;
            rules.Add(new MapRule { From = b.Source.ToName(), To = b.Target.ToName(), Threshold = b.Threshold, Invert = b.Invert });
            froms.Add(b.Source);
        }

        foreach (var c in consumed.Where(c => !froms.Contains(c)))
            rules.Add(new MapRule { From = c.ToName(), To = "none" });

        if (extraRules is not null) rules.AddRange(extraRules);
        return rules;
    }
}
