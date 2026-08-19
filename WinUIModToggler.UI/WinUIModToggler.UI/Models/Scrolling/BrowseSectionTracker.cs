namespace WinUIModToggler.UI.Models.Scrolling;

using System;
using System.Collections.Generic;
using WinUIModToggler.ViewModels.Mods;

public static class BrowseSectionTracker
{
    public static SectionTrackingResult<BrowseSectionViewModel> Track(
        IReadOnlyList<ModCardViewModel> mods,
        double availableWidth,
        double viewportHeight,
        double verticalOffset,
        BrowseGridLayout layout,
        Func<string, BrowseSectionViewModel?> getSectionForCharacterKey)
    {
        if (mods.Count == 0 || availableWidth <= 0 || viewportHeight <= 0)
            return SectionTrackingResult<BrowseSectionViewModel>.Empty;

        int columns = layout.CalculateColumns(availableWidth);
        int maxRow = (mods.Count - 1) / columns;

        double scrollTop = verticalOffset;
        double scrollBottom = scrollTop + viewportHeight;

        int startRow = (int)Math.Max(0, Math.Floor((scrollTop - layout.TopMargin) / layout.RowPitch));
        int endRow = (int)Math.Min(maxRow, Math.Floor((scrollBottom - layout.TopMargin) / layout.RowPitch));

        if (startRow > endRow)
            return SectionTrackingResult<BrowseSectionViewModel>.Empty;

        var visibleSections = new HashSet<BrowseSectionViewModel>();
        BrowseSectionViewModel? firstVisibleSection = null;

        for (int row = startRow; row <= endRow; row++)
        {
            double rowTop = layout.TopMargin + (row * layout.RowPitch);
            double rowBottom = rowTop + layout.ItemHeight;

            // Only track fully or mostly visible cards based on row bounds
            if (rowTop < scrollTop || rowBottom > scrollBottom)
                continue;

            int firstIndex = row * columns;
            int lastIndex = Math.Min(firstIndex + columns - 1, mods.Count - 1);

            for (int i = firstIndex; i <= lastIndex; i++)
            {
                var mod = mods[i];
                var section = getSectionForCharacterKey(mod.CharacterKey);

                if (section is null)
                    continue;

                visibleSections.Add(section);
                firstVisibleSection ??= section;
            }
        }

        return new SectionTrackingResult<BrowseSectionViewModel>(
            visibleSections,
            firstVisibleSection);
    }
}
public readonly record struct SectionTrackingResult<TSection>(
    IReadOnlySet<TSection> VisibleSections,
    TSection? FirstVisibleSection)
    where TSection : class
{
    public bool HasVisibleSections => VisibleSections.Count > 0;

    public static SectionTrackingResult<TSection> Empty =>
        new(
            new HashSet<TSection>(),
            null);
}