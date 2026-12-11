using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.ViewModels.CardThemeEditor.Sections;

namespace WinUIModToggler.UI.Views.Controls.CardThemeEditor;

public sealed partial class VisibilityConditionsModalContent : UserControl
{
    private readonly VisibilitySectionViewModel _section;
    private readonly HashSet<CardVisibilityCondition> _draft;
    private readonly Action _close;

    internal VisibilityConditionsModalContent(VisibilitySectionViewModel section, Action close)
    {
        _section = section;
        _draft = section.CreateDraft();
        _close = close;
        InitializeComponent();

        AddGroup(VisibilitySectionViewModel.Pages.Title, [CreateMultiple(VisibilitySectionViewModel.Pages)]);
        foreach (var group in VisibilitySectionViewModel.Choices.GroupBy(choice => choice.Group))
            AddGroup(group.Key, group.Select(CreateRow));
        AddPreviewGroup();
    }

    private void AddGroup(string title, IEnumerable<UIElement> rows)
    {
        var panel = new StackPanel { Spacing = 4 };
        var heading = (FrameworkElement)((DataTemplate)Resources["HeadingTemplate"]).LoadContent();
        heading.DataContext = title;
        panel.Children.Add(heading);
        foreach (var row in rows)
            panel.Children.Add(row);
        Groups.Children.Add(panel);
    }

    private Segmented CreateMultiple(VisibilityGroup group)
    {
        var selector = new Segmented
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            SelectionMode = ListViewSelectionMode.Multiple,
            IsMultiSelectCheckBoxEnabled = false
        };
        AutomationProperties.SetName(selector, group.Title);
        int mask = group.GetMask(_draft);
        if (mask == 0)
        {
            // Contradictory legacy rules have no selectable state.
            mask = VisibilityGroup.All;
            group.Select(_draft, mask);
        }

        foreach (var label in group.Labels)
            selector.Items.Add(new SegmentedItem { Content = label });

        // Segmented initializes its item containers during load. Ignore selection
        // notifications until the saved page set has been applied to those containers.
        bool syncing = true;
        selector.Loaded += (_, _) =>
        {
            syncing = true;
            int pages = group.GetMask(_draft);
            for (int i = 0; i < selector.Items.Count; i++)
            {
                var item = (SegmentedItem)selector.Items[i];
                item.IsSelected = (pages & (1 << i)) != 0;
            }
            syncing = false;
        };

        selector.SelectionChanged += (_, args) =>
        {
            if (syncing) return;
            if (selector.SelectedItems.Count == 0)
            {
                if (args.RemovedItems.Count > 0)
                    selector.SelectedItems.Add(args.RemovedItems[0]);
                return;
            }

            int selected = 0;
            for (int i = 0; i < selector.Items.Count; i++)
                if (selector.SelectedItems.Contains(selector.Items[i]))
                    selected |= 1 << i;

            group.Select(_draft, selected);
        };
        return selector;
    }

    private void AddPreviewGroup()
    {
        var (index, keepDuringFade) = VisibilitySectionViewModel.ReadPreview(_draft);
        var selector = new Segmented
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Items =
            {
                new SegmentedItem { Content = "Any" },
                new SegmentedItem { Content = "Present" },
                new SegmentedItem { Content = "Absent" }
            },
            SelectedIndex = index
        };
        AutomationProperties.SetName(selector, "Preview");
        var keep = new CheckBox
        {
            Content = "Keep visible during preview fade-in",
            IsChecked = keepDuringFade,
            Visibility = index == 2 ? Visibility.Visible : Visibility.Collapsed
        };

        void UpdatePreview()
        {
            int selected = selector.SelectedIndex;
            if (selected < 0) return;
            keep.Visibility = selected == 2 ? Visibility.Visible : Visibility.Collapsed;
            VisibilitySectionViewModel.SetPreview(_draft, selected, keep.IsChecked == true);
        }

        selector.SelectionChanged += (_, _) => UpdatePreview();
        keep.Click += (_, _) => UpdatePreview();
        AddGroup("Preview", [selector, keep]);
    }

    private Grid CreateRow(VisibilityChoice choice)
    {
        var positive = choice.Positive.Condition;
        var negative = choice.Negative.Condition;
        bool yes = _draft.Contains(positive);
        bool no = _draft.Contains(negative);
        if (yes && no)
        {
            _draft.Remove(positive);
            _draft.Remove(negative);
        }
        var selector = new Segmented
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Items =
            {
                new SegmentedItem { Content = "Any" },
                new SegmentedItem { Content = choice.PositiveText },
                new SegmentedItem { Content = choice.NegativeText }
            },
            SelectedIndex = yes == no ? 0 : yes ? 1 : 2
        };
        AutomationProperties.SetName(selector, choice.Label);
        selector.SelectionChanged += (_, _) =>
        {
            if (selector.SelectedIndex < 0) return;
            _draft.Remove(positive);
            _draft.Remove(negative);
            if (selector.SelectedIndex == 1) _draft.Add(positive);
            if (selector.SelectedIndex == 2) _draft.Add(negative);
        };
        Grid.SetColumn(selector, 1);
        return new Grid
        {
            ColumnSpacing = 12,
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(106) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            },
            Children = { new TextBlock { Text = choice.Label, VerticalAlignment = VerticalAlignment.Center }, selector }
        };
    }

    private void Done_Click(object sender, RoutedEventArgs e)
    {
        _section.Apply(_draft);
        _close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => _close();
}
