using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using WinUIModToggler.AppRuntime.Models;
using Rule = WinUIModToggler.AppRuntime.Models.CardVisibilityCondition;

namespace WinUIModToggler.ViewModels.CardThemeEditor.Sections;

public sealed record VisibilityConditionOption(Rule Condition, string Label, bool IsNegative = false)
{
    public bool IsPositive => !IsNegative;
    public bool KeepDuringFade => Condition == Rule.NoFullyVisibleCardPreview;
}

public sealed record VisibilityChoice(string Group, string Label, string PositiveText, string NegativeText,
    VisibilityConditionOption Positive, VisibilityConditionOption Negative);

// The three segments use bits 1, 2 and 4. Each proper nonempty subset has one
// equivalent rule, so saved themes keep using AND between independent groups.
public sealed class VisibilityGroup(string title, string[] labels, VisibilityConditionOption[] combinations)
{
    public string Title => title;
    public IReadOnlyList<string> Labels => labels;
    public const int All = 7;

    public int GetMask(IReadOnlySet<Rule> rules)
    {
        int mask = All;
        for (int i = 0; i < combinations.Length; i++)
            if (rules.Contains(combinations[i].Condition))
                mask &= i + 1;
        return mask;
    }

    public void Select(HashSet<Rule> rules, int mask)
    {
        if (mask is < 1 or > All) return;
        foreach (var option in combinations)
            rules.Remove(option.Condition);
        if (mask != All)
            rules.Add(combinations[mask - 1].Condition);
    }

    public void Collect(HashSet<Rule> remaining, List<VisibilityConditionOption> summaries)
    {
        int mask = GetMask(remaining);
        if (mask == All) return;
        foreach (var option in combinations)
            remaining.Remove(option.Condition);
        summaries.Add(mask == 0
            ? new VisibilityConditionOption(combinations[0].Condition, $"Conflicting {title.ToLowerInvariant()} conditions", true)
            : combinations[mask - 1]);
    }

    public bool Contains(Rule rule) => combinations.Any(option => option.Condition == rule);
}

public sealed partial class VisibilitySectionViewModel : ObservableObject
{
    public static VisibilityGroup Pages { get; } = new("Page", ["Selection", "Browse", "Presets"],
    [
        new(Rule.InSelectionPage, "On Selection"),
        new(Rule.InBrowsePage, "On Browse"),
        new(Rule.NotInPresetsPage, "On Selection or Browse"),
        new(Rule.InPresetsPage, "On Presets"),
        new(Rule.NotInBrowsePage, "On Selection or Presets"),
        new(Rule.NotInSelectionPage, "On Browse or Presets")
    ]);

    // Keep the previous three-state mapping for saved themes. Editing Preview replaces
    // the whole group, while unrelated edits preserve any legacy combinations.
    private static VisibilityGroup Previews { get; } = new("Preview", ["Absent", "Not ready", "Visible"],
    [
        new(Rule.NoCardPreview, "No preview", true),
        new(Rule.PreviewNotReady, "Preview is not ready", true),
        new(Rule.NoFullyVisibleCardPreview, "No preview", true),
        new(Rule.HasFullyVisibleCardPreview, "Preview is fully visible"),
        new(Rule.PreviewAbsentOrVisible, "Preview is absent or fully visible"),
        new(Rule.HasCardPreview, "Has a preview")
    ]);

    public static (int Index, bool KeepDuringFade) ReadPreview(IReadOnlySet<Rule> draft) =>
        Previews.GetMask(draft) switch
        {
            1 => (2, false),
            3 => (2, true),
            2 or 4 or 6 => (1, false),
            _ => (0, false)
        };

    public static void SetPreview(HashSet<Rule> draft, int index, bool keepDuringFade)
    {
        Previews.Select(draft, VisibilityGroup.All);
        if (index == 1)
            draft.Add(Rule.HasCardPreview);
        else if (index == 2)
            draft.Add(keepDuringFade ? Rule.NoFullyVisibleCardPreview : Rule.NoCardPreview);
    }

    public static IReadOnlyList<VisibilityChoice> Choices { get; } =
    [
        new("Metadata", "Namespace", "Primary", "Other", new(Rule.IsPrimaryNamespace, "In the primary namespace"), new(Rule.IsNotPrimaryNamespace, "Outside the primary namespace", true)),
        new("Metadata", "Target", "Present", "Absent", new(Rule.HasTarget, "Has target"), new(Rule.NoTarget, "No target", true)),
        new("Metadata", "Author", "Present", "Absent", new(Rule.HasAuthor, "Has author"), new(Rule.NoAuthor, "No author", true)),
        new("Metadata", "Version", "Present", "Absent", new(Rule.HasVersion, "Has version"), new(Rule.NoVersion, "No version", true)),
        new("Activation", "Mod state", "Enabled", "Disabled", new(Rule.IsEnabled, "Mod is enabled"), new(Rule.IsDisabled, "Mod is disabled", true)),
    ];

    private readonly CardElementDefinition _model;
    private readonly Action _onChanged;
    public Action<VisibilitySectionViewModel>? Configure { get; set; }
    public ObservableCollection<VisibilityConditionOption> ActiveConditions { get; }
    public bool HasConditions => ActiveConditions.Count > 0;

    public VisibilitySectionViewModel(CardElementDefinition model, Action onChanged)
    {
        _model = model;
        _onChanged = onChanged;
        ActiveConditions = new(GetSummaries());
    }

    private IReadOnlyList<VisibilityConditionOption> GetSummaries()
    {
        var remaining = CreateDraft();
        var result = new List<VisibilityConditionOption>();
        Pages.Collect(remaining, result);
        foreach (var choice in Choices)
        {
            if (remaining.Remove(choice.Positive.Condition)) result.Add(choice.Positive);
            if (remaining.Remove(choice.Negative.Condition)) result.Add(choice.Negative);
        }
        Previews.Collect(remaining, result);
        result.AddRange(remaining.Select(rule => new VisibilityConditionOption(rule, "Unknown condition")));
        return result;
    }

    public HashSet<Rule> CreateDraft() => _model.VisibilityConditions.Where(rule => rule != Rule.AlwaysShow).ToHashSet();

    public void Apply(HashSet<Rule> draft)
    {
        if (draft.SetEquals(CreateDraft())) return;
        _model.VisibilityConditions = draft.ToList();
        var summaries = GetSummaries();
        for (int i = ActiveConditions.Count - 1; i >= 0; i--)
            if (!summaries.Contains(ActiveConditions[i]))
                ActiveConditions.RemoveAt(i);

        for (int i = 0; i < summaries.Count; i++)
            if (i == ActiveConditions.Count || ActiveConditions[i] != summaries[i])
                ActiveConditions.Insert(i, summaries[i]);

        OnPropertyChanged(nameof(HasConditions));
        _onChanged();
    }

    public void RemoveCondition(VisibilityConditionOption option)
    {
        var draft = CreateDraft();
        if (Pages.Contains(option.Condition))
            Pages.Select(draft, VisibilityGroup.All);
        else if (Previews.Contains(option.Condition))
            Previews.Select(draft, VisibilityGroup.All);
        else
            draft.Remove(option.Condition);
        Apply(draft);
    }
}
