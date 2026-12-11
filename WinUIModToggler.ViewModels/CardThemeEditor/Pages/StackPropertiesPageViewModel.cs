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
    public FourValueEditorViewModel PaddingSection { get; }
    public AlignmentSectionViewModel ContentAlignmentSection { get; }
    public SizeSectionViewModel SizeSection { get; }
    public AlignmentSectionViewModel AlignmentSection { get; }
    public FourValueEditorViewModel MarginSection { get; }
    public FillSectionViewModel FillSection { get; }
    public StrokeSectionViewModel StrokeSection { get; }
    public FourValueEditorViewModel CornerRadiusSection { get; }
    public EffectsSectionViewModel EffectsSection { get; }

    public StackPropertiesPageViewModel(CardStackElement element, Action onChanged)
    {
        Element = element;

        IdentitySection = new LayerIdentitySectionViewModel(element, onChanged, title: "Layer");
        VisibilitySection = new VisibilitySectionViewModel(element, onChanged);
        if (element.Orientation != CardStackOrientation.Frame)
            AutoLayoutSection = new AutoLayoutSectionViewModel(element, onChanged, title: "Auto Layout");
        PaddingSection = FourValueEditorViewModel.ForSpacing(element.Padding, onChanged, "Padding");
        ContentAlignmentSection = AlignmentSectionViewModel.ForStackContent(element, onChanged, title: "Content Alignment");
        SizeSection = new SizeSectionViewModel(element, onChanged, isAutoAllowed: true, title: "Size");
        AlignmentSection = AlignmentSectionViewModel.ForElement(element, onChanged, title: "Alignment");
        MarginSection = FourValueEditorViewModel.ForSpacing(element.Margin, onChanged, "Margin", minimum: -200);
        FillSection = new FillSectionViewModel(element.Background, onChanged, title: "Fill");
        CornerRadiusSection = FourValueEditorViewModel.ForCorners(element.CornerRadius, onChanged);
        StrokeSection = new StrokeSectionViewModel(element, onChanged);
        EffectsSection = new EffectsSectionViewModel(element, onChanged, title: "Effects");
    }
}
