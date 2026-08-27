using System.Collections.Generic;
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

    public static readonly DependencyProperty OptionsProperty =
        DependencyProperty.Register(
            nameof(Options),
            typeof(IEnumerable<StringSelectionOption>),
            typeof(GameProfileSelector),
            new PropertyMetadata(null));

    public static readonly DependencyProperty SelectedOptionProperty =
        DependencyProperty.Register(
            nameof(SelectedOption),
            typeof(StringSelectionOption),
            typeof(GameProfileSelector),
            new PropertyMetadata(null));

    public IEnumerable<StringSelectionOption> Options
    {
        get => (IEnumerable<StringSelectionOption>)GetValue(OptionsProperty);
        set => SetValue(OptionsProperty, value);
    }

    public StringSelectionOption SelectedOption
    {
        get => (StringSelectionOption)GetValue(SelectedOptionProperty);
        set => SetValue(SelectedOptionProperty, value);
    }

    public event System.EventHandler<StringSelectionOption> ProfileSelected;

    private void OnGameProfileItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is StringSelectionOption selected)
        {
            SelectedOption = selected;
            ProfileSelected?.Invoke(this, selected);
            GameFlyout.Hide();
        }
    }
}