using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.ViewModels.CardThemeEditor.Sections;

namespace WinUIModToggler.ViewModels.CardThemeEditor.Pages;

public sealed partial class StackPropertiesPageViewModel : ObservableObject
{
    public CardStackElement Element { get; }
    public LayerIdentitySectionViewModel IdentitySection { get; }
    public VisibilitySectionViewModel VisibilitySection { get; }
    public AutoLayoutSectionViewModel? AutoLayoutSection { get; }
    public bool HasAutoLayout => AutoLayoutSection is not null;
    public PaddingSectionViewModel PaddingSection { get; }
    public AlignmentSectionViewModel ContentAlignmentSection { get; }
    public SizeSectionViewModel SizeSection { get; }
    public AlignmentSectionViewModel AlignmentSection { get; }
    public MarginSectionViewModel MarginSection { get; }
    public FillSectionViewModel FillSection { get; }
    public StrokeSectionViewModel StrokeSection { get; }
    public EffectsSectionViewModel EffectsSection { get; }

    public StackPropertiesPageViewModel(CardStackElement element, Action onChanged)
    {
        Element = element;

        IdentitySection = new LayerIdentitySectionViewModel(element, onChanged, title: "Layer");
        VisibilitySection = new VisibilitySectionViewModel(element, onChanged, title: "Visibility");
        if (element.Orientation != CardStackOrientation.Frame)
            AutoLayoutSection = new AutoLayoutSectionViewModel(element, onChanged, title: "Auto Layout");
        PaddingSection = new PaddingSectionViewModel(element.Padding, onChanged, title: "Padding");
        ContentAlignmentSection = AlignmentSectionViewModel.ForStackContent(element, onChanged, title: "Content Alignment");
        SizeSection = new SizeSectionViewModel(element, onChanged, isAutoAllowed: true, title: "Size");
        AlignmentSection = AlignmentSectionViewModel.ForElement(element, onChanged, title: "Alignment");
        MarginSection = new MarginSectionViewModel(element.Margin, onChanged, title: "Margin");
        FillSection = new FillSectionViewModel(element.Background, onChanged, title: "Fill");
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
