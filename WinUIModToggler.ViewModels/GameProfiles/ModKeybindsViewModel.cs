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
        IReadOnlyList<string> files;
        await editLock.WaitAsync(cancellationToken);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            HasActions = false;
            Actions.Clear();
            files = await runtime.FindModKeybindFilesAsync(getModLocation().FolderPath, cancellationToken);
        }
        finally
        {
            editLock.Release();
        }

        foreach (string file in files)
            await LoadFileAsync(file, cancellationToken);
    }

    private async Task LoadFileAsync(string file, CancellationToken cancellationToken)
    {
        const int batchSize = 8;
        // Keep a file's actions on the same revision until they have all been published.
        await editLock.WaitAsync(cancellationToken);
        try
        {
            var actions = await runtime.ReadModKeybindFileAsync(getModLocation().FolderPath, file, cancellationToken);
            for (int start = 0; start < actions.Count; start += batchSize)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int end = Math.Min(start + batchSize, actions.Count);
                for (int index = start; index < end; index++)
                    Actions.Add(new ModKeybindActionViewModel(actions[index], UpdateShortcutAsync));

                HasActions = true;
                if (end < actions.Count)
                    await Task.Yield();
            }
        }
        finally
        {
            editLock.Release();
        }
    }

    private async Task UpdateShortcutAsync(
        ModKeybindActionViewModel action, ModShortcutViewModel? shortcut, ModShortcutKind kind, string? value)
    {
        await editLock.WaitAsync();
        try
        {
            if (!Actions.Contains(action))
                throw new InvalidOperationException("This keybind is no longer open.");

            int? index = shortcut is null ? null : action.Shortcuts.IndexOf(shortcut);
            if (index is < 0)
                throw new InvalidOperationException("The shortcut was already removed.");

            var (profileId, folderPath) = getModLocation();
            var updated = await runtime.UpdateModShortcutAsync(profileId, folderPath, action.Source, index, kind, value);
            // Editing one action changes the revision for every action in the same file.
            foreach (var saved in updated)
            {
                var current = Actions.FirstOrDefault(candidate =>
                    candidate.Source.RelativePath == saved.RelativePath && candidate.Source.SectionIndex == saved.SectionIndex);
                var removed = value is null && ReferenceEquals(current, action) ? shortcut : null;
                current?.Apply(saved, removed);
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
    private readonly Func<ModKeybindActionViewModel, ModShortcutViewModel?, ModShortcutKind, string?, Task> _updateShortcut;

    internal ModKeybind Source { get; private set; }

    public string Title { get; }
    public string? Condition => Source.Condition;
    public bool IsCycle => string.Equals(Source.Type, "cycle", StringComparison.OrdinalIgnoreCase);
    public ObservableCollection<ModShortcutViewModel> Shortcuts { get; } = [];

    internal ModKeybindActionViewModel(
        ModKeybind source, Func<ModKeybindActionViewModel, ModShortcutViewModel?, ModShortcutKind, string?, Task> updateShortcut)
    {
        Source = source;
        _updateShortcut = updateShortcut;
        string actionName = source.SectionName[3..].TrimStart(' ', '_', '.', '-', ':');
        Title = actionName.Length == 0 ? source.SectionName : actionName;

        foreach (var shortcut in source.Shortcuts)
            Shortcuts.Add(new ModShortcutViewModel(shortcut, this));
    }

    public ModShortcutEditorViewModel CreateEditor(ModShortcutViewModel? shortcut) =>
        new(this, shortcut, (kind, value) => _updateShortcut(this, shortcut, kind, value));

    internal Task RemoveShortcutAsync(ModShortcutViewModel shortcut) =>
        _updateShortcut(this, shortcut, shortcut.Kind, null);

    internal void Apply(ModKeybind source, ModShortcutViewModel? removedShortcut)
    {
        Source = source;
        if (removedShortcut is not null)
            Shortcuts.Remove(removedShortcut);

        for (int index = 0; index < source.Shortcuts.Count; index++)
        {
            var shortcut = source.Shortcuts[index];
            if (index < Shortcuts.Count)
                Shortcuts[index].Value = shortcut.Value;
            else
                Shortcuts.Add(new ModShortcutViewModel(shortcut, this));
        }
    }
}

public sealed partial class ModShortcutViewModel : ObservableObject
{
    private readonly ModKeybindActionViewModel _action;

    internal ModShortcutKind Kind { get; }
    public string? Direction { get; }

    [ObservableProperty]
    public partial string Value { get; internal set; }

    internal ModShortcutViewModel(ModShortcut shortcut, ModKeybindActionViewModel action)
    {
        _action = action;
        Kind = shortcut.Kind;
        Value = shortcut.Value;
        Direction = Kind == ModShortcutKind.Back ? "Previous" : action.IsCycle ? "Next" : null;
    }

    public ModShortcutEditorViewModel CreateEditor() => _action.CreateEditor(this);

    public Task RemoveAsync() => _action.RemoveShortcutAsync(this);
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
