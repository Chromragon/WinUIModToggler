using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using System.Reactive;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UIPrimitives.Forms;

namespace WinUIModToggler.ViewModels.GameProfiles;

public sealed partial class ModKeybindsViewModel(
    AppRuntimeContext runtime,
    SemaphoreSlim editLock,
    Func<(string ProfileId, string FolderPath)> getModLocation) : ObservableObject
{
    public ObservableCollection<ModKeybindActionViewModel> Actions { get; } = [];

    [ObservableProperty]
    public partial bool HasActions { get; private set; }

    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        await editLock.WaitAsync(cancellationToken);
        try
        {
            Actions.Clear();
            HasActions = false;

            var actions = await runtime.ReadModKeybindsAsync(getModLocation().FolderPath, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var action in actions)
                Actions.Add(new ModKeybindActionViewModel(action, SaveAsync));

            HasActions = Actions.Count > 0;
        }
        finally
        {
            editLock.Release();
        }
    }

    private async Task SaveAsync(ModKeybindActionViewModel action, int? index, ModShortcutKind kind, string value)
    {
        await editLock.WaitAsync();
        try
        {
            if (!Actions.Contains(action))
                throw new InvalidOperationException("This keybind is no longer open.");

            var (profileId, folderPath) = getModLocation();
            var updated = await runtime.SaveModShortcutAsync(profileId, folderPath, action.Source, index, kind, value);
            // Editing one action changes the revision for every action in the same file.
            foreach (var saved in updated)
            {
                Actions.FirstOrDefault(candidate =>
                    candidate.Source.RelativePath == saved.RelativePath && candidate.Source.SectionIndex == saved.SectionIndex)
                    ?.Apply(saved);
            }
        }
        finally
        {
            editLock.Release();
        }
    }
}

public sealed class ModKeybindActionViewModel
{
    private readonly Func<ModKeybindActionViewModel, int?, ModShortcutKind, string, Task> _save;

    internal ModKeybind Source { get; private set; }

    public string Title { get; }
    public string? Condition => Source.Condition;
    public bool IsCycle => string.Equals(Source.Type, "cycle", StringComparison.OrdinalIgnoreCase);
    public ObservableCollection<ModShortcutViewModel> Shortcuts { get; } = [];

    internal ModKeybindActionViewModel(
        ModKeybind source, Func<ModKeybindActionViewModel, int?, ModShortcutKind, string, Task> save)
    {
        Source = source;
        _save = save;
        string actionName = source.SectionName[3..].TrimStart(' ', '_', '.', '-', ':');
        Title = actionName.Length == 0 ? source.SectionName : actionName;

        foreach (var shortcut in source.Shortcuts)
            Shortcuts.Add(new ModShortcutViewModel(shortcut, IsCycle));
    }

    public ModShortcutEditorViewModel CreateEditor(ModShortcutViewModel? shortcut)
    {
        int? index = shortcut is null ? null : Shortcuts.IndexOf(shortcut);
        return new ModShortcutEditorViewModel(this, shortcut, (kind, value) => _save(this, index, kind, value));
    }

    internal void Apply(ModKeybind source)
    {
        Source = source;
        for (int index = 0; index < source.Shortcuts.Count; index++)
        {
            var shortcut = source.Shortcuts[index];
            if (index < Shortcuts.Count)
                Shortcuts[index].Value = shortcut.Value;
            else
                Shortcuts.Add(new ModShortcutViewModel(shortcut, IsCycle));
        }
    }
}

public sealed partial class ModShortcutViewModel : ObservableObject
{
    internal ModShortcutKind Kind { get; }
    public string? Direction { get; }

    [ObservableProperty]
    public partial string Value { get; internal set; }

    internal ModShortcutViewModel(ModShortcut shortcut, bool isCycle)
    {
        Kind = shortcut.Kind;
        Value = shortcut.Value;
        Direction = Kind == ModShortcutKind.Back ? "Previous" : isCycle ? "Next" : null;
    }
}

public sealed class ModShortcutEditorViewModel
{
    public string Title { get; }
    public bool CanChooseDirection { get; }
    public int SelectedDirection { get; set; }
    public ModShortcutBindingDraft Binding { get; }
    public FormGroup<ModShortcutFields, Unit> Form { get; }

    internal ModShortcutEditorViewModel(
        ModKeybindActionViewModel action, ModShortcutViewModel? shortcut, Func<ModShortcutKind, string, Task> save)
    {
        Title = shortcut is null ? "Add Shortcut" : "Edit Shortcut";
        CanChooseDirection = shortcut is null && action.IsCycle;
        Binding = new ModShortcutBindingDraft(shortcut?.Value ?? string.Empty);
        var fields = new ModShortcutFields
        {
            Shortcut = new FormField<string>(
                Binding.ToBinding(),
                AppRuntimeContext.GetModShortcutError,
                _ => Binding.GetModifierError())
        };
        Binding.Changed += (_, _) => fields.Shortcut.Value = Binding.ToBinding();

        Form = FormGroup.Create(fields)
            .OnSubmit(fields => save(
                shortcut?.Kind ?? (CanChooseDirection && SelectedDirection == 1 ? ModShortcutKind.Back : ModShortcutKind.Key),
                fields.Shortcut.Value))
            .Build();
    }
}

public sealed class ModShortcutFields
{
    public required FormField<string> Shortcut { get; init; }
}
