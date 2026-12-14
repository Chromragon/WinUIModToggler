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

    private static readonly Func<string, string?> ValidateOptionalAuthor = Validators.Optional(
        Validators.NoLeadingOrTrailingSpaces("Author cannot start or end with spaces."),
        Validators.ValidFolderNamePart("Author contains characters that cannot be used in folder names."));

    private static readonly Func<string, string?> ValidateOptionalVersion = Validators.Optional(
        Validators.Version("Use digits separated by dots, like 1.2."),
        Validators.ValidFileName("Version must end with a digit."));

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
    private readonly Func<ModTargetChange, string, string?, string?, Task> _save;
    private readonly ILookup<string, string> _inferredTargets;
    private bool _specifyTarget;

    public bool IsResolving { get; }
    public string Title => IsResolving ? "Resolve mod folder" : "Change mod target";
    public string ConfirmLabel => IsResolving ? "Resolve folder" : "Save";
    public string FolderName => _original.Mod.FolderName;

    public Selection<StringSelectionOption> NamespaceSelection { get; }
    public Selection<StringSelectionOption> SectionSelection { get; }
    public Selection<StringSelectionOption> TargetSelection { get; }
    public IReadOnlyList<string> InferredNamespaceNames { get; }
    public FormGroup<ModTargetEditorFields, bool> Form { get; }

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
                Form.Fields.TargetName.Validate();
                EvaluateDraft();
            }
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    public partial ModTargetChange? Change { get; private set; }

    public bool CanSave => Change is not null && Form.CanSubmit;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasValidationMessage))]
    public partial string? ValidationMessage { get; private set; }

    public bool HasValidationMessage => ValidationMessage is not null;

    public ModTargetEditorViewModel(
        GameProfile profile, ResolvedMod original, IEnumerable<string> knownNamespaces, Func<ModTargetChange, Task> save)
        : this(profile, original, knownNamespaces, (change, _, _, _) => save(change), isResolving: false)
    {
    }

    public ModTargetEditorViewModel(
        GameProfile profile, ResolvedMod original, IEnumerable<string> knownNamespaces,
        Func<ModTargetChange, string, string?, string?, Task> save, bool isResolving,
        IEnumerable<ParsedMod>? knownInferredMods = null)
    {
        IsResolving = isResolving;

        _profile = profile;
        _original = original;
        _save = save;
        _specifyTarget = !IsResolving && !string.IsNullOrWhiteSpace(original.Mod.Target);

        NamespaceSelection = new(_ => RefreshSections());
        SectionSelection = new(_ => RefreshTargets());
        TargetSelection = new(_ => EvaluateDraft());

        foreach (var ns in profile.Namespaces)
            NamespaceSelection.Options.Add(new StringSelectionOption(ns.RoutingKeyword, ns.RoutingKeyword));

        var inferredMods = (knownInferredMods ?? []).ToArray();
        _inferredTargets = inferredMods
            .Where(mod => !string.IsNullOrWhiteSpace(mod.Target))
            .ToLookup(mod => mod.NamespaceRoutingKeyword, mod => mod.Target, NameComparer);

        InferredNamespaceNames = knownNamespaces.Concat(inferredMods.Select(mod => mod.NamespaceRoutingKeyword))
            .Where(name => !string.IsNullOrWhiteSpace(name)
                && !profile.Namespaces.Any(ns => NameComparer.Equals(ns.RoutingKeyword, name)))
            .Distinct(NameComparer)
            .Order(NameComparer)
            .ToArray();

        var requireModName = Validators.Required("Mod name cannot be blank.");
        var fields = new ModTargetEditorFields
        {
            ModName = new FormField<string>(IsResolving ? string.Empty : original.Mod.ModName,
                value => IsResolving ? requireModName(value) : null),
            Author = new FormField<string>(IsResolving ? string.Empty : original.Mod.Author ?? string.Empty,
                value => IsResolving ? ValidateOptionalAuthor(value) : null),
            Version = new FormField<string>(IsResolving ? string.Empty : original.Mod.Version ?? string.Empty,
                value => IsResolving ? ValidateOptionalVersion(value) : null),
            NamespaceName = new FormField<string>(
                original.IsNamespaceManaged ? string.Empty : original.NamespaceRoutingKeyword,
                value => IsInferred ? ValidateNamespaceName(value) : null,
                value => IsInferred && _profile.Namespaces.Any(ns => NameComparer.Equals(ns.RoutingKeyword, value.Trim()))
                    ? "Namespace name matches a managed namespace. Select it under Managed."
                    : null),
            TargetName = new FormField<string>(
                IsResolving ? string.Empty : original.Mod.Target,
                value => IsInferred && SpecifyTarget ? ValidateTargetName(value) : null)
        };

        Form = FormGroup.Create(fields)
            .OnSubmit(async values =>
            {
                if (Change is not { } change)
                    return false;

                await _save(change, values.ModName.Value, values.Author.Value, values.Version.Value);
                return true;
            })
            .Build();

        Form.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(Form.CanSubmit))
                OnPropertyChanged(nameof(CanSave));
        };
        fields.NamespaceName.PropertyChanged += OnInferredFieldChanged;
        fields.TargetName.PropertyChanged += OnInferredFieldChanged;
        ModeIndex = original.IsNamespaceManaged || (IsResolving && !HasNoManagedNamespaces) ? 0 : 1;

        NamespaceSelection.SetSelectedOption(FindOption(NamespaceSelection, original.NamespaceDefinition?.RoutingKeyword)
            ?? (IsResolving ? FindOption(NamespaceSelection, _profile.Settings.PrimaryNamespaceRoutingKeyword) : null));
        RefreshSections(original.SectionDefinition?.Key, original.TargetDefinition?.Id);
    }

    public IEnumerable<string> GetInferredTargetNames(string namespaceName) =>
        _inferredTargets[namespaceName.Trim()].Distinct(NameComparer).Order(NameComparer);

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

    partial void OnModeIndexChanged(int value)
    {
        Form.Fields.NamespaceName.Validate();
        Form.Fields.TargetName.Validate();
        EvaluateDraft();
    }

    private void OnInferredFieldChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(FormField<string>.Value))
            EvaluateDraft();
    }

    public async Task<bool> SaveAsync() => CanSave && await Form.SubmitAsync();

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
        var fields = Form.Fields;
        if (!fields.NamespaceName.IsValid || !fields.TargetName.IsValid)
            return null;

        var change = new ModTargetChange.Inferred(
            fields.NamespaceName.Value.Trim(),
            SpecifyTarget ? fields.TargetName.Value.Trim() : null);
        if (!IsResolving && !_original.IsNamespaceManaged
            && NameComparer.Equals(_original.NamespaceRoutingKeyword, change.NamespaceKeyword)
            && NameComparer.Equals(_original.Mod.Target, change.Target ?? string.Empty))
        {
            return null;
        }

        return change;
    }
}

public sealed class ModTargetEditorFields
{
    public required FormField<string> ModName { get; init; }
    public required FormField<string> Author { get; init; }
    public required FormField<string> Version { get; init; }
    public required FormField<string> NamespaceName { get; init; }
    public required FormField<string> TargetName { get; init; }
}
