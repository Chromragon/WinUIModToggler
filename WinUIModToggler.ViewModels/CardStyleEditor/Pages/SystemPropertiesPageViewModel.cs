using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.ViewModels.CardStyleEditor.Sections;

namespace WinUIModToggler.ViewModels.CardStyleEditor.Pages;

public sealed partial class SystemPropertiesPageViewModel : ObservableObject
{
    public CardSystemElement Element { get; }
    public LayerIdentitySectionViewModel IdentitySection { get; }
    public VisibilitySectionViewModel VisibilitySection { get; }
    public SizeSectionViewModel SizeSection { get; }
    public AlignmentSectionViewModel AlignmentSection { get; }
    public MarginSectionViewModel MarginSection { get; }
    public SystemElementSectionViewModel SystemSection { get; }

    public bool ShowSystemSection => Element.ElementType is CardElementType.ActiveBorder or CardElementType.PrevButton or CardElementType.NextButton;

    public SystemPropertiesPageViewModel(CardSystemElement element, Action onChanged)
    {
        Element = element;

        IdentitySection = new LayerIdentitySectionViewModel(element, onChanged, title: "Layer");
        VisibilitySection = new VisibilitySectionViewModel(element, onChanged, title: "Visibility");
        SizeSection = new SizeSectionViewModel(element, onChanged, isAutoAllowed: true, title: "Size");
        AlignmentSection = AlignmentSectionViewModel.ForElement(element, onChanged, title: "Alignment");
        MarginSection = new MarginSectionViewModel(element.Margin, onChanged, title: "Margin");
        SystemSection = new SystemElementSectionViewModel(element, onChanged, title: "System Settings");
    }
}
