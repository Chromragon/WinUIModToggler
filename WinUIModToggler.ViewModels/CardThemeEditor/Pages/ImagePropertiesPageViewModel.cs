using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.ViewModels.CardThemeEditor.Sections;

namespace WinUIModToggler.ViewModels.CardThemeEditor.Pages;

public sealed partial class ImagePropertiesPageViewModel : ObservableObject
{
    public CardImageElement Element { get; }
    public LayerIdentitySectionViewModel IdentitySection { get; }
    public VisibilitySectionViewModel VisibilitySection { get; }
    public ImageSectionViewModel ImageSection { get; }
    public FourValueEditorViewModel CornerRadiusSection { get; }
    public SizeSectionViewModel SizeSection { get; }
    public AlignmentSectionViewModel AlignmentSection { get; }
    public FourValueEditorViewModel MarginSection { get; }

    public ImagePropertiesPageViewModel(
        CardImageElement element,
        CardTheme style,
        Action onChanged)
    {
        Element = element;

        IdentitySection = new LayerIdentitySectionViewModel(element, onChanged, title: "Layer");
        VisibilitySection = new VisibilitySectionViewModel(element, onChanged);
        ImageSection = new ImageSectionViewModel(element, style, onChanged, title: "Image Source");
        SizeSection = new SizeSectionViewModel(element, onChanged, isAutoAllowed: true, title: "Size");
        AlignmentSection = AlignmentSectionViewModel.ForElement(element, onChanged, title: "Alignment");
        CornerRadiusSection = FourValueEditorViewModel.ForCorners(element.CornerRadius, onChanged);
        MarginSection = FourValueEditorViewModel.ForSpacing(element.Margin, onChanged, "Margin", minimum: -200);
    }
}
