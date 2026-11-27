using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Utilities;
using WinUIModToggler.UIPrimitives.Forms;
using WinUIModToggler.UIPrimitives.Models;

namespace WinUIModToggler.ViewModels.GameProfiles;

public sealed partial class ModTargetEditorViewModel : ObservableObject
{
    private static readonly StringComparer NameComparer = StringComparer.OrdinalIgnoreCase;
    private static readonly Func<string, string?> ValidateKeyword = Validators.ValidRoutingKeyword();

    private readonly GameProfile _profile;
    private readonly ResolvedMod _original;

    public Selection<StringSelectionOption> NamespaceSelection { get; }
    public Selection<StringSelectionOption> SectionSelection { get; }
    public Selection<StringSelectionOption> TargetSelection { get; }
    public IReadOnlyList<string> InferredNamespaceNames { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsManaged), nameof(IsInferred))]
    public partial int ModeIndex { get; set; }

    public bool IsManaged => ModeIndex == 0;
    public bool IsInferred => ModeIndex == 1;
    public bool HasNoManagedNamespaces => _profile.Namespaces.Count == 0;

    [ObservableProperty]
    public partial string InferredNamespace { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string InferredTarget { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool SpecifyTarget { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSave), nameof(LosesAuthor))]
    public partial ModTargetChange? Change { get; private set; }

    public bool CanSave => Change is not null;
    public bool LosesAuthor => Change is ModTargetChange.Inferred { Target: null }
        && _original.Mod.Author is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasValidationMessage))]
    public partial string? ValidationMessage { get; private set; }

    public bool HasValidationMessage => ValidationMessage is not null;

    public ModTargetEditorViewModel(GameProfile profile, ResolvedMod original, IEnumerable<string> knownNamespaces)
    {
        _profile = profile;
        _original = original;

        NamespaceSelection = new(_ => RefreshSections());
        SectionSelection = new(_ => RefreshTargets());
        TargetSelection = new(_ => EvaluateDraft());

        foreach (var ns in profile.Namespaces)
            NamespaceSelection.Options.Add(new StringSelectionOption(ns.RoutingKeyword, ns.RoutingKeyword));

        InferredNamespaceNames = knownNamespaces
            .Where(name => !string.IsNullOrWhiteSpace(name)
                && !profile.Namespaces.Any(ns => NameComparer.Equals(ns.RoutingKeyword, name)))
            .Distinct(NameComparer)
            .Order(NameComparer)
            .ToArray();

        InferredNamespace = original.IsNamespaceManaged ? string.Empty : original.NamespaceRoutingKeyword;
        InferredTarget = original.Mod.Target;
        SpecifyTarget = original.IsNamespaceManaged || original.Mod.Target.Length > 0;
        ModeIndex = original.IsNamespaceManaged ? 0 : 1;

        NamespaceSelection.SetSelectedOption(FindOption(NamespaceSelection, original.NamespaceDefinition?.RoutingKeyword));
        RefreshSections(original.SectionDefinition?.Key, original.TargetDefinition?.Id);
    }

    private NamespaceDefinition? SelectedNamespace => _profile.Namespaces.FirstOrDefault(ns =>
        NameComparer.Equals(ns.RoutingKeyword, NamespaceSelection.SelectedOption?.Value));

    private SectionDefinition? SelectedSection(NamespaceDefinition? ns) => ns?.Sections.FirstOrDefault(section =>
        NameComparer.Equals(section.Key, SectionSelection.SelectedOption?.Value));

    private void RefreshSections(string? sectionKey = null, string? targetId = null)
    {
        SectionSelection.SetSelectedOption(null);
        SectionSelection.Options.Clear();
        if (SelectedNamespace is { } ns)
        {
            foreach (var section in ns.Sections)
                SectionSelection.Options.Add(new StringSelectionOption(section.Key, section.DisplayName));
        }

        SectionSelection.SetSelectedOption(FindOption(SectionSelection, sectionKey));
        RefreshTargets(targetId);
    }

    private void RefreshTargets(string? targetId = null)
    {
        TargetSelection.SetSelectedOption(null);
        TargetSelection.Options.Clear();
        if (SelectedSection(SelectedNamespace) is { } section)
        {
            foreach (var target in section.Targets)
                TargetSelection.Options.Add(new StringSelectionOption(target.Id, target.DisplayName));
        }

        TargetSelection.SetSelectedOption(FindOption(TargetSelection, targetId)
            ?? (TargetSelection.Options.Count == 1 ? TargetSelection.Options[0] : null));
        EvaluateDraft();
    }

    private static StringSelectionOption? FindOption(Selection<StringSelectionOption> selection, string? value) =>
        selection.Options.FirstOrDefault(option => NameComparer.Equals(option.Value, value));

    partial void OnModeIndexChanged(int value) => EvaluateDraft();
    partial void OnSpecifyTargetChanged(bool value) => EvaluateDraft();
    partial void OnInferredNamespaceChanged(string value) => EvaluateDraft();
    partial void OnInferredTargetChanged(string value) => EvaluateDraft();

    private void EvaluateDraft()
    {
        string? message = null;
        Change = ModeIndex switch
        {
            0 => GetManagedChange(out message),
            1 => GetInferredChange(out message),
            _ => null
        };
        ValidationMessage = message;
    }

    private ModTargetChange? GetManagedChange(out string? message)
    {
        message = null;
        var ns = SelectedNamespace;
        if (ns is null || SelectedSection(ns) is not { } section)
            return null;

        var target = section.Targets.FirstOrDefault(t => NameComparer.Equals(t.Id, TargetSelection.SelectedOption?.Value));
        if (target is null)
            return null;

        if (NameComparer.Equals(ns.RoutingKeyword, _original.NamespaceDefinition?.RoutingKeyword)
            && NameComparer.Equals(section.Key, _original.SectionDefinition?.Key)
            && NameComparer.Equals(target.Id, _original.TargetDefinition?.Id))
        {
            return null;
        }

        if (ModResolver.FindTargetKeyword(_profile, ns, section, target, _original.Mod.Target) is null)
        {
            message = "This target needs a unique routing keyword before it can be used.";
            return null;
        }

        return new ModTargetChange.Managed(ns.RoutingKeyword, section.Key, target.Id);
    }

    private ModTargetChange? GetInferredChange(out string? message)
    {
        string ns = InferredNamespace.Trim();
        string target = SpecifyTarget ? InferredTarget.Trim() : string.Empty;
        message = ValidateKeyword(ns) ?? ValidateKeyword(target);
        if (message is not null || ns.Length == 0)
            return null;

        if (_profile.Namespaces.Any(managed => NameComparer.Equals(managed.RoutingKeyword, ns)))
        {
            message = "This namespace is managed. Select it under Managed.";
            return null;
        }

        if (SpecifyTarget && target.Length == 0)
            return null;

        if (!_original.IsNamespaceManaged
            && NameComparer.Equals(_original.NamespaceRoutingKeyword, ns)
            && NameComparer.Equals(_original.Mod.Target, target))
        {
            return null;
        }

        return new ModTargetChange.Inferred(ns, SpecifyTarget ? target : null);
    }
}
