using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardThemeEditor.Sections;

public sealed partial class VisibilitySectionViewModel : ObservableObject
{
    private readonly CardElementDefinition _model;
    private readonly Action _onChanged;
    private bool _suppressUpdates;

    public string Title { get; }

    [ObservableProperty]
    public partial int ConditionIndex { get; set; }

    public VisibilitySectionViewModel(
        CardElementDefinition model,
        Action onChanged,
        string title = "Visibility")
    {
        _model = model;
        _onChanged = onChanged;
        Title = title?.ToUpperInvariant() ?? string.Empty;

        _suppressUpdates = true;
        ConditionIndex = (int)model.VisibilityCondition;
        _suppressUpdates = false;
    }

    partial void OnConditionIndexChanged(int value)
    {
        if (_suppressUpdates || value < 0 || value > (int)CardVisibilityCondition.NotInBrowsePage)
            return;

        _model.VisibilityCondition = (CardVisibilityCondition)value;
        _onChanged();
    }
}
