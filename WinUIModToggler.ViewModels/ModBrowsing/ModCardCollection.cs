using System.Collections.ObjectModel;
using WinUIModToggler.AppRuntime.Models;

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
        Func<ResolvedMod, ModCardViewModel> createCard)
    {
        var existingByPath = cards.ToLookup(card => card.FolderPath, StringComparer.Ordinal);
        var retainedCards = new HashSet<ModCardViewModel>();
        var nextCards = new List<ModCardViewModel>();

        foreach (var mod in mods
            .OrderBy(mod => mod.NamespaceRoutingKeyword, StringComparer.OrdinalIgnoreCase)
            .ThenBy(mod => mod.TargetDisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(mod => mod.Mod.ModName, StringComparer.OrdinalIgnoreCase))
        {
            var card = existingByPath[mod.Mod.FolderPath]
                .FirstOrDefault(existing => !retainedCards.Contains(existing));
            if (card is null)
            {
                card = createCard(mod);
            }
            else
            {
                retainedCards.Add(card);
                card.RefreshModel(mod);
                card.CardTheme = cardTheme;
            }

            nextCards.Add(card);
        }

        for (int index = cards.Count - 1; index >= 0; index--)
        {
            if (!retainedCards.Contains(cards[index]))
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
