using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.ViewModels.CardStyleEditor.Sections;

namespace WinUIModToggler.ViewModels.CardStyleEditor.Pages;

public sealed partial class StackPropertiesPageViewModel : ObservableObject
{
    public CardStackElement Element { get; }
    public LayerIdentitySectionViewModel IdentitySection { get; }
    public VisibilitySectionViewModel VisibilitySection { get; }
    public SizeSectionViewModel SizeSection { get; }
    public AlignmentSectionViewModel AlignmentSection { get; }
    public AlignmentSectionViewModel ContentAlignmentSection { get; }
    public MarginSectionViewModel MarginSection { get; }
    public AutoLayoutSectionViewModel AutoLayoutSection { get; }
    public FillSectionViewModel FillSection { get; }
    public StrokeSectionViewModel StrokeSection { get; }

    public StackPropertiesPageViewModel(CardStackElement element, Action onChanged)
    {
        Element = element;

        IdentitySection = new LayerIdentitySectionViewModel(element, onChanged, title: "Layer");
        VisibilitySection = new VisibilitySectionViewModel(element, onChanged, title: "Visibility");
        SizeSection = new SizeSectionViewModel(element, onChanged, isAutoAllowed: true, title: "Size");
        AlignmentSection = AlignmentSectionViewModel.ForElement(element, onChanged, title: "Alignment");
        ContentAlignmentSection = AlignmentSectionViewModel.ForStackContent(element, onChanged, title: "Content Alignment");
        MarginSection = new MarginSectionViewModel(element.Margin, onChanged, title: "Margin");
        AutoLayoutSection = new AutoLayoutSectionViewModel(element, onChanged, title: "Auto Layout");
        FillSection = new FillSectionViewModel(element.Background, onChanged, title: "Fill");
        StrokeSection = new StrokeSectionViewModel(
            element.CornerRadius,
            element.BorderThickness,
            v => element.BorderThickness = v,
            element.BorderBrush,
            onChanged,
            title: "Stroke & Corner Radius");
    }
}
