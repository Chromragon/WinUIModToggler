using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardThemeEditor.Sections;

public sealed record VisibilityConditionOption(CardVisibilityCondition Condition, string Label);

public sealed partial class VisibilitySectionViewModel : ObservableObject
{
    private static readonly VisibilityConditionOption[] Options =
    [
        new(CardVisibilityCondition.NoCardPreview, "No card preview"),
        new(CardVisibilityCondition.NoFullyVisibleCardPreview, "No fully visible card preview"),
        new(CardVisibilityCondition.HasCardPreview, "Has card preview"),
        new(CardVisibilityCondition.HasTarget, "Has target"),
        new(CardVisibilityCondition.NoTarget, "No target"),
        new(CardVisibilityCondition.HasAuthor, "Has author"),
        new(CardVisibilityCondition.NoAuthor, "No author"),
        new(CardVisibilityCondition.HasVersion, "Has version"),
        new(CardVisibilityCondition.NoVersion, "No version"),
        new(CardVisibilityCondition.IsEnabled, "Is enabled"),
        new(CardVisibilityCondition.IsDisabled, "Is disabled"),
        new(CardVisibilityCondition.InBrowsePage, "In Browse"),
        new(CardVisibilityCondition.NotInBrowsePage, "Outside Browse")
    ];

    private readonly CardElementDefinition _model;
    private readonly Action _onChanged;

    public string Title { get; }
    public ObservableCollection<VisibilityConditionOption> ActiveConditions { get; }
    public bool HasConditions => ActiveConditions.Count > 0;
    public bool CanAddCondition => GetAvailableConditions().Any();

    public VisibilitySectionViewModel(
        CardElementDefinition model,
        Action onChanged,
        string title = "Visibility")
    {
        _model = model;
        _onChanged = onChanged;
        Title = title?.ToUpperInvariant() ?? string.Empty;
        ActiveConditions = new(model.VisibilityConditions
            .Where(condition => condition != CardVisibilityCondition.AlwaysShow)
            .Distinct()
            .Select(condition => Options.FirstOrDefault(option => option.Condition == condition)
                ?? new VisibilityConditionOption(condition, "Unknown condition")));
    }

    public IEnumerable<VisibilityConditionOption> GetAvailableConditions() =>
        Options.Where(option => !_model.VisibilityConditions.Contains(option.Condition));

    public void AddCondition(VisibilityConditionOption option)
    {
        if (!GetAvailableConditions().Contains(option))
            return;

        _model.VisibilityConditions.Add(option.Condition);
        ActiveConditions.Add(option);
        NotifyConditionsChanged();
    }

    public void RemoveCondition(VisibilityConditionOption option)
    {
        if (!ActiveConditions.Remove(option))
            return;

        _model.VisibilityConditions.RemoveAll(condition => condition == option.Condition);
        NotifyConditionsChanged();
    }

    private void NotifyConditionsChanged()
    {
        OnPropertyChanged(nameof(HasConditions));
        OnPropertyChanged(nameof(CanAddCondition));
        _onChanged();
    }
}
