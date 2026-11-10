using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.ViewModels.CardStyleEditor.Sections;

namespace WinUIModToggler.ViewModels.CardStyleEditor.Pages;

public sealed partial class RootPropertiesPageViewModel : ObservableObject
{
    public CardRootElement Element { get; }
    public SizeSectionViewModel SizeSection { get; }
    public AlignmentSectionViewModel ContentAlignmentSection { get; }
    public PaddingSectionViewModel PaddingSection { get; }
    public FillSectionViewModel FillSection { get; }
    public StrokeSectionViewModel StrokeSection { get; }
    public EffectsSectionViewModel EffectsSection { get; }

    public RootPropertiesPageViewModel(CardRootElement element, Action onChanged)
    {
        Element = element;

        SizeSection = new SizeSectionViewModel(element, onChanged, isAutoAllowed: false, title: "Card Dimensions");
        ContentAlignmentSection = AlignmentSectionViewModel.ForRootContent(element, onChanged, title: "Content Alignment");
        PaddingSection = new PaddingSectionViewModel(element.Padding, onChanged, title: "Padding");
        FillSection = new FillSectionViewModel(element.Background, onChanged, title: "Background Fill");
        StrokeSection = new StrokeSectionViewModel(
            element.CornerRadius,
            element.BorderThickness,
            v => element.BorderThickness = v,
            element.BorderBrush,
            onChanged,
            title: "Stroke & Corner Radius");
        EffectsSection = new EffectsSectionViewModel(element, onChanged, title: "Effects");
    }
}
