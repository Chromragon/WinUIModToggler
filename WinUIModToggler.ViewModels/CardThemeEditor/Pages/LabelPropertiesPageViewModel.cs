using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.ViewModels.CardThemeEditor.Sections;

namespace WinUIModToggler.ViewModels.CardThemeEditor.Pages;

public sealed partial class LabelPropertiesPageViewModel : ObservableObject
{
    public CardLabelElement Element { get; }
    public LayerIdentitySectionViewModel IdentitySection { get; }
    public VisibilitySectionViewModel VisibilitySection { get; }
    public SizeSectionViewModel SizeSection { get; }
    public AlignmentSectionViewModel AlignmentSection { get; }
    public MarginSectionViewModel MarginSection { get; }
    public TypographySectionViewModel TypographySection { get; }
    public FillSectionViewModel ForegroundSection { get; }

    public LabelPropertiesPageViewModel(
        CardLabelElement element,
        CardTheme style,
        Action onChanged)
    {
        Element = element;

        IdentitySection = new LayerIdentitySectionViewModel(element, onChanged, title: "Layer");
        VisibilitySection = new VisibilitySectionViewModel(element, onChanged, title: "Visibility");
        SizeSection = new SizeSectionViewModel(element, onChanged, isAutoAllowed: true, title: "Size");
        AlignmentSection = AlignmentSectionViewModel.ForElement(element, onChanged, title: "Alignment");
        MarginSection = new MarginSectionViewModel(element.Margin, onChanged, title: "Margin");
        TypographySection = new TypographySectionViewModel(element, style.Fonts.Keys, onChanged, title: "Typography");
        ForegroundSection = new FillSectionViewModel(element.Foreground, onChanged, title: "Text Fill", allowPatterns: false);
    }
}
