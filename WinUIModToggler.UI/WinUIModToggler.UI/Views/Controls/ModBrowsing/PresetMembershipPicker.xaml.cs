using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.WinUI.Collections;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.System;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.ViewModels.Mods;

namespace WinUIModToggler.UI.Views.Controls.ModBrowsing;

public sealed partial class PresetMembershipPicker : UserControl
{
    private readonly Func<Task> _close;
    private readonly ModCardViewModel _card;
    private readonly GameProfile? _originalProfile;
    private readonly IReadOnlyList<ModPreset> _originalPresets;
    private readonly PresetMembershipOption[] _presets;
    private readonly AdvancedCollectionView _visiblePresets;

    public PresetMembershipPicker(ModCardViewModel card, Func<Task> close)
    {
        _card = card;
        _close = close;
        (_originalProfile, _originalPresets) = card.GetPresetMembershipSnapshot();
        var conflicts = card.GetPresetConflictCandidates();
        _presets = _originalPresets
            .OrderBy(preset => preset.Name, StringComparer.OrdinalIgnoreCase)
            .Select(preset =>
            {
                bool includesMod = card.IsInPreset(preset);
                PresetMembershipReplacement[] replacements = includesMod
                    ? []
                    : preset.ModNormalizedFolderNames
                        .Where(conflicts.ContainsKey)
                        .Select(folder => new PresetMembershipReplacement(preset.Id, folder, conflicts[folder].Mod.ModName))
                        .ToArray();

                return new PresetMembershipOption(preset.Id, preset.Name, includesMod, replacements);
            })
            .ToArray();

        _visiblePresets = new AdvancedCollectionView(_presets);
        InitializeComponent();
        PresetList.ItemsSource = _visiblePresets;
        ApplySearch(SearchBox.Text.Trim());
    }

    private void Search_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (PresetList is not null && EmptyResults is not null && sender is TextBox search)
            ApplySearch(search.Text.Trim());
    }

    private void ApplySearch(string query)
    {
        _visiblePresets.Filter = item => item is PresetMembershipOption preset &&
            preset.Name.Contains(query, StringComparison.OrdinalIgnoreCase);
        EmptyResults.Visibility = _visiblePresets.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void Apply_Click(object sender, RoutedEventArgs e)
    {
        if (!IsEnabled)
            return;

        IsEnabled = false;
        SaveFeedback.IsOpen = false;

        try
        {
            var editedOptions = _presets.Where(preset => preset.IncludesMod != preset.OriginallyIncluded).ToArray();
            var changes = editedOptions.Select(preset => new ModPresetMembershipChange(preset.Id, preset.IncludesMod))
                .ToArray();
            var displayedReplacements = editedOptions.Where(preset => preset.IncludesMod)
                .SelectMany(preset => preset.Replacements)
                .ToArray();
            var result = await _card.UpdatePresetMembershipsAsync(
                _originalProfile, _originalPresets, changes, displayedReplacements);
            if (result.Applied)
            {
                await _close();
                return;
            }

            ShowUpdatedReplacements(editedOptions, result.Replacements);
        }
        catch (Exception ex)
        {
            SaveFeedback.Severity = InfoBarSeverity.Error;
            SaveFeedback.Title = "Couldn't update presets";
            SaveFeedback.Message = ex.Message;
            SaveFeedback.IsOpen = true;
        }
        finally
        {
            IsEnabled = true;
        }
    }

    private void ShowUpdatedReplacements(
        PresetMembershipOption[] editedOptions,
        IReadOnlyList<PresetMembershipReplacement> replacements)
    {
        var replacementsByPreset = replacements.ToLookup(replacement => replacement.PresetId, StringComparer.OrdinalIgnoreCase);
        PresetMembershipOption? firstUpdated = null;
        foreach (var option in editedOptions.Where(preset => preset.IncludesMod))
        {
            var currentReplacements = replacementsByPreset[option.Id].ToArray();
            if (option.Replacements.SequenceEqual(currentReplacements))
                continue;

            option.UpdateReplacements(currentReplacements);
            firstUpdated ??= option;
        }

        SaveFeedback.Severity = InfoBarSeverity.Warning;
        SaveFeedback.Title = "Replacements changed";
        SaveFeedback.Message = "Review the updated preset rows, then select Done again.";
        SaveFeedback.IsOpen = true;

        if (firstUpdated is not null)
        {
            if (!_visiblePresets.Contains(firstUpdated))
                SearchBox.Text = string.Empty;

            PresetList.ScrollIntoView(firstUpdated);
        }
    }

    private async void Close_Click(object sender, RoutedEventArgs e)
    {
        if (IsEnabled)
            await _close();
    }

    private async void Picker_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape && IsEnabled)
        {
            e.Handled = true;
            await _close();
        }
    }
}

public sealed class PresetMembershipOption(
    string id,
    string name,
    bool includesMod,
    IReadOnlyList<PresetMembershipReplacement> replacements) : ObservableObject
{
    private string _replacementDescription = DescribeReplacements(replacements);

    public string Id { get; } = id;
    public string Name { get; } = name;
    public bool OriginallyIncluded { get; } = includesMod;
    public bool IncludesMod { get; set; } = includesMod;
    public IReadOnlyList<PresetMembershipReplacement> Replacements { get; private set; } = replacements;

    public string ReplacementDescription
    {
        get => _replacementDescription;
        private set => SetProperty(ref _replacementDescription, value);
    }

    public void UpdateReplacements(IReadOnlyList<PresetMembershipReplacement> updated)
    {
        Replacements = updated;
        ReplacementDescription = DescribeReplacements(updated);
    }

    private static string DescribeReplacements(IReadOnlyList<PresetMembershipReplacement> replacements) =>
        replacements.Count == 0
            ? string.Empty
            : $"Replaces {string.Join(", ", replacements.Select(replacement => replacement.ModName))}";
}
