using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.ViewModels.CardThemeEditor.Sections;

namespace WinUIModToggler.ViewModels.CardThemeEditor.Pages;

public sealed partial class SystemPropertiesPageViewModel : ObservableObject
{
    public CardSystemElement Element { get; }
    public LayerIdentitySectionViewModel IdentitySection { get; }
    public AlignmentSectionViewModel AlignmentSection { get; }
    public FourValueEditorViewModel MarginSection { get; }
    public SystemElementSectionViewModel SystemSection { get; }

    public bool ShowActiveBorderSection => Element.ElementType == CardElementType.ActiveBorder;
    public bool ShowAlignmentSection => Element.ElementType is CardElementType.PrevButton or CardElementType.NextButton;
    public bool ShowMarginSection => Element.ElementType is CardElementType.PrevButton or CardElementType.NextButton;

    public SystemPropertiesPageViewModel(CardSystemElement element, Action onChanged)
    {
        Element = element;

        IdentitySection = new LayerIdentitySectionViewModel(element, onChanged, title: "Layer");
        AlignmentSection = AlignmentSectionViewModel.ForElement(element, onChanged, title: "Alignment");
        MarginSection = FourValueEditorViewModel.ForSpacing(element.Margin, onChanged, "Margin", minimum: -200);
        SystemSection = new SystemElementSectionViewModel(element, onChanged, title: "Active Border");
    }
}
