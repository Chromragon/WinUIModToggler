using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.UIPrimitives.Models;

namespace WinUIModToggler.UI.Views.Controls.Common;

public sealed partial class GameProfileSelector : UserControl
{
    public GameProfileSelector()
    {
        InitializeComponent();
    }

    public static readonly DependencyProperty SelectionProperty =
    DependencyProperty.Register(
        nameof(Selection),
        typeof(Selection<StringSelectionOption>),
        typeof(GameProfileSelector),
        new PropertyMetadata(null));

    public Selection<StringSelectionOption>? Selection
    {
        get => (Selection<StringSelectionOption>?)GetValue(SelectionProperty);
        set => SetValue(SelectionProperty, value);
    }
}