using CommunityToolkit.Mvvm.ComponentModel;
using System.ComponentModel;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Utilities;
using WinUIModToggler.UIPrimitives.Forms;
using WinUIModToggler.UIPrimitives.Models;

namespace WinUIModToggler.ViewModels.GameProfiles;

public sealed partial class ModTargetEditorViewModel : ObservableObject
{
    private static readonly StringComparer NameComparer = StringComparer.OrdinalIgnoreCase;
    private static readonly Func<string, string?> ValidateNamespaceName = CreateNameValidator("Namespace name");
    private static readonly Func<string, string?> ValidateTargetName = CreateNameValidator("Target name");

    private static Func<string, string?> CreateNameValidator(string fieldName)
    {
        var validateKeyword = Validators.ValidRoutingKeyword(
            $"{fieldName} contains characters or names that cannot be used in folder names.",
            $"{fieldName} cannot contain '[', ']', '(', ')', or '-' (reserved for mod folder naming).");

        return value => string.IsNullOrWhiteSpace(value)
            ? $"{fieldName} cannot be blank."
            : validateKeyword(value.Trim());
    }

    private readonly GameProfile _profile;
    private readonly ResolvedMod _original;
    private readonly Func<ModTargetChange, Task> _save;
    private bool _specifyTarget;

    public Selection<StringSelectionOption> NamespaceSelection { get; }
    public Selection<StringSelectionOption> SectionSelection { get; }
    public Selection<StringSelectionOption> TargetSelection { get; }
    public IReadOnlyList<string> InferredNamespaceNames { get; }
    public FormGroup<InferredModTargetFields, bool> InferredForm { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsManaged), nameof(IsInferred))]
    public partial int ModeIndex { get; set; }

    public bool IsManaged => ModeIndex == 0;
    public bool IsInferred => ModeIndex == 1;
    public bool HasNoManagedNamespaces => _profile.Namespaces.Count == 0;

    public bool SpecifyTarget
    {
        get => _specifyTarget;
        set
        {
            if (SetProperty(ref _specifyTarget, value))
            {
                InferredForm.Fields.TargetName.Validate();
                EvaluateDraft();
            }
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    public partial ModTargetChange? Change { get; private set; }

    public bool CanSave => Change is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasValidationMessage))]
    public partial string? ValidationMessage { get; private set; }

    public bool HasValidationMessage => ValidationMessage is not null;

    public ModTargetEditorViewModel(
        GameProfile profile, ResolvedMod original, IEnumerable<string> knownNamespaces, Func<ModTargetChange, Task> save)
    {
        _profile = profile;
        _original = original;
        _save = save;
        _specifyTarget = original.IsNamespaceManaged || original.Mod.Target.Length > 0;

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

        var fields = new InferredModTargetFields
        {
            NamespaceName = new FormField<string>(
                original.IsNamespaceManaged ? string.Empty : original.NamespaceRoutingKeyword,
                ValidateNamespaceName,
                value => _profile.Namespaces.Any(ns => NameComparer.Equals(ns.RoutingKeyword, value.Trim()))
                    ? "Namespace name matches a managed namespace. Select it under Managed."
                    : null),
            TargetName = new FormField<string>(
                original.Mod.Target,
                value => SpecifyTarget ? ValidateTargetName(value) : null)
        };

        InferredForm = FormGroup.Create(fields)
            .OnSubmit(async values =>
            {
                await _save(ReadInferredChange(values));
                return true;
            })
            .Build();

        fields.NamespaceName.PropertyChanged += OnInferredFieldChanged;
        fields.TargetName.PropertyChanged += OnInferredFieldChanged;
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
    private void OnInferredFieldChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(FormField<string>.Value))
            EvaluateDraft();
    }

    public async Task<bool> SaveAsync()
    {
        if (Change is not { } change)
            return false;

        if (change is ModTargetChange.Inferred)
        {
            if (await InferredForm.SubmitAsync())
                return true;

            EvaluateDraft();
            return false;
        }

        await _save(change);
        return true;
    }

    private void EvaluateDraft()
    {
        string? message = null;
        Change = ModeIndex switch
        {
            0 => GetManagedChange(out message),
            1 => GetInferredChange(),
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

    private ModTargetChange? GetInferredChange()
    {
        if (!InferredForm.IsValid)
            return null;

        var change = ReadInferredChange(InferredForm.Fields);
        if (!_original.IsNamespaceManaged
            && NameComparer.Equals(_original.NamespaceRoutingKeyword, change.NamespaceKeyword)
            && NameComparer.Equals(_original.Mod.Target, change.Target ?? string.Empty))
        {
            return null;
        }

        return change;
    }

    private ModTargetChange.Inferred ReadInferredChange(InferredModTargetFields fields) =>
        new(fields.NamespaceName.Value.Trim(), SpecifyTarget ? fields.TargetName.Value.Trim() : null);
}

public sealed class InferredModTargetFields
{
    public required FormField<string> NamespaceName { get; init; }
    public required FormField<string> TargetName { get; init; }
}
