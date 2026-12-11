using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.ViewModels.CardThemeEditor.Sections;

namespace WinUIModToggler.ViewModels.CardThemeEditor.Pages;

public sealed partial class RootPropertiesPageViewModel : ObservableObject
{
    public CardRootElement Element { get; }
    public SizeSectionViewModel SizeSection { get; }
    public GridLayoutSectionViewModel GridLayoutSection { get; }
    public FourValueEditorViewModel GridMarginSection { get; }
    public AlignmentSectionViewModel ContentAlignmentSection { get; }
    public FourValueEditorViewModel PaddingSection { get; }
    public FillSectionViewModel FillSection { get; }
    public StrokeSectionViewModel StrokeSection { get; }
    public FourValueEditorViewModel CornerRadiusSection { get; }
    public EffectsSectionViewModel EffectsSection { get; }

    public RootPropertiesPageViewModel(CardRootElement element, Action onChanged)
    {
        Element = element;
        element.GridMargin ??= new CardSpacingThickness(16);

        SizeSection = new SizeSectionViewModel(element, onChanged, isAutoAllowed: false, title: "Card Dimensions");
        GridLayoutSection = new GridLayoutSectionViewModel(element, onChanged, title: "Grid Layout");
        GridMarginSection = FourValueEditorViewModel.ForSpacing(element.GridMargin, onChanged, "Grid Margin");
        ContentAlignmentSection = AlignmentSectionViewModel.ForRootContent(element, onChanged, title: "Content Alignment");
        PaddingSection = FourValueEditorViewModel.ForSpacing(element.Padding, onChanged, "Padding");
        FillSection = new FillSectionViewModel(element.Background, onChanged, title: "Background Fill");
        CornerRadiusSection = FourValueEditorViewModel.ForCorners(element.CornerRadius, onChanged);
        StrokeSection = new StrokeSectionViewModel(element, onChanged);
        EffectsSection = new EffectsSectionViewModel(element, onChanged, title: "Effects");
    }
}
