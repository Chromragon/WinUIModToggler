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
    public FourValueEditorViewModel MarginSection { get; }
    public TypographySectionViewModel TypographySection { get; }
    public FillSectionViewModel ForegroundSection { get; }

    public LabelPropertiesPageViewModel(
        CardLabelElement element,
        CardTheme style,
        Action onChanged)
    {
        Element = element;

        IdentitySection = new LayerIdentitySectionViewModel(element, onChanged, title: "Layer");
        VisibilitySection = new VisibilitySectionViewModel(element, onChanged);
        SizeSection = new SizeSectionViewModel(element, onChanged, isAutoAllowed: true, title: "Size");
        AlignmentSection = AlignmentSectionViewModel.ForElement(element, onChanged, title: "Alignment");
        MarginSection = FourValueEditorViewModel.ForSpacing(element.Margin, onChanged, "Margin", minimum: -200);
        TypographySection = new TypographySectionViewModel(element, style.Fonts.Keys, onChanged, title: "Typography")
        {
            IsInsideScaleToFitStack = IsInsideScaleToFitStack(style.Root, element)
        };
        SizeSection.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(SizeSectionViewModel.IsFixedWidth))
                TypographySection.RefreshWidthConstraint();
        };
        ForegroundSection = new FillSectionViewModel(element.Foreground, onChanged, title: "Text Fill", allowPatterns: false);
    }

    private static bool IsInsideScaleToFitStack(
        CardElementDefinition node, CardLabelElement label, bool insideScaleToFit = false)
    {
        if (ReferenceEquals(node, label))
            return insideScaleToFit;

        bool insideScaledStack = insideScaleToFit || node is CardStackElement { ScaleToFit: true };
        return node.Children.Any(child => IsInsideScaleToFitStack(child, label, insideScaledStack));
    }
}
