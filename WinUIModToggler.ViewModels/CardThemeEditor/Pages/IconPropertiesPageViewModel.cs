using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.ViewModels.CardThemeEditor.Sections;

namespace WinUIModToggler.ViewModels.CardThemeEditor.Pages;

public sealed partial class IconPropertiesPageViewModel : ObservableObject
{
    public CardIconElement Element { get; }
    public LayerIdentitySectionViewModel IdentitySection { get; }
    public VisibilitySectionViewModel VisibilitySection { get; }
    public IconSectionViewModel IconSection { get; }
    public FillSectionViewModel ForegroundSection { get; }
    public SizeSectionViewModel SizeSection { get; }
    public AlignmentSectionViewModel AlignmentSection { get; }
    public MarginSectionViewModel MarginSection { get; }

    public IconPropertiesPageViewModel(CardIconElement element, Action onChanged)
    {
        Element = element;

        IdentitySection = new LayerIdentitySectionViewModel(element, onChanged, title: "Layer");
        VisibilitySection = new VisibilitySectionViewModel(element, onChanged, title: "Visibility");
        IconSection = new IconSectionViewModel(element, onChanged, title: "Icon Settings");
        ForegroundSection = new FillSectionViewModel(element.Foreground, onChanged, title: "Icon Fill", allowPatterns: false);
        SizeSection = new SizeSectionViewModel(element, onChanged, isAutoAllowed: true, title: "Size");
        AlignmentSection = AlignmentSectionViewModel.ForElement(element, onChanged, title: "Alignment");
        MarginSection = new MarginSectionViewModel(element.Margin, onChanged, title: "Margin");
    }
}
