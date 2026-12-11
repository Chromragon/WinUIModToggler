using System;
using System.Linq;
using CommunityToolkit.WinUI;
using Microsoft.Graphics.Canvas.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.ViewModels.CardThemeEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardThemeEditor;

public sealed partial class TypographySectionControl : UserControl
{
    [GeneratedDependencyProperty]
    public partial TypographySectionViewModel? ViewModel { get; set; }

    public TypographySectionControl()
    {
        this.InitializeComponent();
    }

    private static readonly Lazy<string[]> SystemFonts = new(() =>
        CanvasTextFormat.GetSystemFontFamilies().OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase).ToArray());

    private string[] _fonts = [];

    private void FontFamily_GotFocus(object sender, RoutedEventArgs e)
    {
        if (sender is not AutoSuggestBox box || ViewModel is null)
            return;

        _fonts = ViewModel.AvailableFonts
            .Concat(SystemFonts.Value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        box.ItemsSource = _fonts;
        box.IsSuggestionListOpen = true;
        if (e.OriginalSource is TextBox input)
            input.SelectAll();
    }

    private void FontFamily_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput)
            return;

        string query = sender.Text.Trim();
        sender.ItemsSource = _fonts
            .Where(name => name.Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(name => name.StartsWith(query, StringComparison.OrdinalIgnoreCase))
            .ToArray();
    }

    private void FontFamily_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args) =>
        CommitFont(sender, args.ChosenSuggestion as string ?? args.QueryText);

    private void FontFamily_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is AutoSuggestBox box)
            CommitFont(box);
    }

    internal void CommitFont(AutoSuggestBox box) => CommitFont(box, box.Text);

    private void CommitFont(AutoSuggestBox box, string text)
    {
        if (ViewModel is null)
            return;

        string query = text.Trim();
        string? match = _fonts.FirstOrDefault(name => name.Equals(query, StringComparison.OrdinalIgnoreCase));
        if (match is not null)
            ViewModel.FontFamily = match;

        box.Text = ViewModel.FontFamily;
        box.IsSuggestionListOpen = false;
    }
}
