using System.Collections.ObjectModel;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Utilities;

namespace WinUIModToggler.ViewModels.Mods;

internal static class ModCardCollection
{
    public static void ApplyPreviewChange(
        IEnumerable<ModCardViewModel> cards, GameProfile? profile, ModPreviewChange change)
    {
        if (!string.Equals(profile?.Settings.ProfileId, change.ProfileId, StringComparison.OrdinalIgnoreCase))
            return;

        foreach (var card in cards)
        {
            if (string.Equals(card.FolderPath, change.FolderPath, StringComparison.OrdinalIgnoreCase))
                card.UpdatePreviewImagePaths(change.PreviewImagePaths);
            else if (ReferenceEquals(card.Model.Mod, change.Mod))
                card.RefreshPreviewImagePaths();
        }
    }

    public static void Sync(
        ObservableCollection<ModCardViewModel> cards,
        IEnumerable<ResolvedMod> mods,
        CardTheme cardTheme,
        Func<ResolvedMod, ModCardViewModel> createCard,
        bool preserveUnchangedPreviews = false,
        string? disabledFolderPrefix = null,
        IReadOnlySet<string>? ambiguousFolderNames = null) =>
        SyncInOrder(cards, mods
            .OrderBy(mod => mod.NamespaceRoutingKeyword, StringComparer.OrdinalIgnoreCase)
            .ThenBy(mod => mod.TargetDisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(mod => mod.Mod.ModName, StringComparer.OrdinalIgnoreCase), cardTheme, createCard,
            preserveUnchangedPreviews, disabledFolderPrefix, ambiguousFolderNames);

    public static void SyncInOrder(
        ObservableCollection<ModCardViewModel> cards,
        IEnumerable<ResolvedMod> mods,
        CardTheme cardTheme,
        Func<ResolvedMod, ModCardViewModel> createCard,
        bool preserveUnchangedPreviews = false,
        string? disabledFolderPrefix = null,
        IReadOnlySet<string>? ambiguousFolderNames = null)
    {
        var incoming = mods.ToArray();
        var existingByPath = cards.ToLookup(card => card.FolderPath, StringComparer.Ordinal);
        var retainedCards = new HashSet<ModCardViewModel>();
        var matches = new ModCardViewModel?[incoming.Length];

        for (int index = 0; index < incoming.Length; index++)
        {
            var card = existingByPath[incoming[index].Mod.FolderPath]
                .FirstOrDefault(existing => !retainedCards.Contains(existing));
            if (card is not null)
            {
                matches[index] = card;
                retainedCards.Add(card);
            }
        }

        if (!string.IsNullOrWhiteSpace(disabledFolderPrefix))
            MatchPrefixRenames(cards, incoming, matches, retainedCards, disabledFolderPrefix, ambiguousFolderNames);

        var nextCards = new List<ModCardViewModel>(incoming.Length);
        for (int index = 0; index < incoming.Length; index++)
        {
            var mod = incoming[index];
            var card = matches[index];
            if (card is null)
            {
                card = createCard(mod);
            }
            else
            {
                card.RefreshModel(mod, preserveUnchangedPreviews);
                card.CardTheme = cardTheme;
            }

            nextCards.Add(card);
        }

        SyncOrder(cards, nextCards);
    }

    private static void MatchPrefixRenames(
        IEnumerable<ModCardViewModel> cards,
        IReadOnlyList<ResolvedMod> incoming,
        ModCardViewModel?[] matches,
        HashSet<ModCardViewModel> retainedCards,
        string disabledFolderPrefix,
        IReadOnlySet<string>? ambiguousFolderNames)
    {
        // Reserve exact matches first, then pair only one-to-one unmatched paths.
        string GetPathWithoutPrefix(ParsedMod mod) => Path.Combine(
            Path.GetDirectoryName(mod.FolderPath) ?? string.Empty,
            SelectionMixEngine.GetNormalizedFolderName(mod, disabledFolderPrefix));

        var oldPaths = cards.Where(card => !retainedCards.Contains(card))
            .ToLookup(card => GetPathWithoutPrefix(card.Model.Mod), StringComparer.Ordinal);
        var newPaths = Enumerable.Range(0, incoming.Count).Where(index => matches[index] is null)
            .ToLookup(index => GetPathWithoutPrefix(incoming[index].Mod), StringComparer.Ordinal);

        foreach (var group in newPaths)
        {
            var oldGroup = oldPaths[group.Key];
            if (group.Count() != 1 || oldGroup.Count() != 1 ||
                ambiguousFolderNames?.Contains(Path.GetFileName(group.Key)) == true)
                continue;

            int index = group.First();
            var card = oldGroup.First();
            if (card.Model.Mod.IsDisabled != incoming[index].Mod.IsDisabled)
                matches[index] = card;
        }
    }

    public static void SyncOrder(
        ObservableCollection<ModCardViewModel> cards, IReadOnlyList<ModCardViewModel> nextCards)
    {
        var nextSet = nextCards.ToHashSet();
        for (int index = cards.Count - 1; index >= 0; index--)
        {
            if (!nextSet.Contains(cards[index]))
                cards.RemoveAt(index);
        }

        for (int index = 0; index < nextCards.Count; index++)
        {
            var card = nextCards[index];
            if (index < cards.Count && ReferenceEquals(cards[index], card))
                continue;

            int currentIndex = cards.IndexOf(card);
            if (currentIndex >= 0)
                cards.Move(currentIndex, index);
            else
                cards.Insert(index, card);
        }
    }
}
