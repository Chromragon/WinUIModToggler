using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Composition;
using System;
using System.Collections;
using System.Linq;
using System.Numerics;

namespace WinUIModToggler.UI.Views.Controls.Common
{
    public partial class SettingsBreadcrumbHeader : UserControl
    {
        public static readonly DependencyProperty ItemsSourceProperty =
            DependencyProperty.Register(nameof(ItemsSource), typeof(IEnumerable), typeof(SettingsBreadcrumbHeader), new PropertyMetadata(null, (d, a) => ((SettingsBreadcrumbHeader)d).RenderItems()));

        public SettingsBreadcrumbHeader() => InitializeComponent();

        public event EventHandler<SettingsBreadcrumbHeaderItemClickedEventArgs>? ItemClicked;
        public IEnumerable? ItemsSource { get => (IEnumerable?)GetValue(ItemsSourceProperty); set => SetValue(ItemsSourceProperty, value); }

        private void RenderItems()
        {
            if (ItemsSource is null) { BreadcrumbItemsPanel.Children.Clear(); return; }

            var items = ItemsSource.Cast<object?>().Select(item => item?.ToString() ?? "").Where(t => !string.IsNullOrWhiteSpace(t)).ToList();
            int requiredChildCount = items.Count > 0 ? (items.Count * 2) - 1 : 0;

            while (BreadcrumbItemsPanel.Children.Count > requiredChildCount)
                BreadcrumbItemsPanel.Children.RemoveAt(BreadcrumbItemsPanel.Children.Count - 1);

            int itemIdx = 0;
            for (int i = 0; i < requiredChildCount; i++)
            {
                if (i % 2 != 0) // Chevron
                {
                    if (i >= BreadcrumbItemsPanel.Children.Count)
                    {
                        var chevron = CreateChevron();
                        BreadcrumbItemsPanel.Children.Add(chevron);
                        EnableImplicitOpacityAnimation(chevron); // ✨ Smooth fade-in for chevrons
                    }
                }
                else // Crumb Item
                {
                    var text = items[itemIdx];
                    bool isCurrent = itemIdx == items.Count - 1;

                    if (i < BreadcrumbItemsPanel.Children.Count)
                    {
                        if (BreadcrumbItemsPanel.Children[i] is Grid existingCrumbGrid)
                        {
                            UpdateCrumbVisuals(existingCrumbGrid, text, itemIdx, isCurrent);
                        }
                    }
                    else
                    {
                        var newCrumb = CreateCrumbGrid(text, itemIdx, isCurrent);
                        BreadcrumbItemsPanel.Children.Add(newCrumb);
                        EnableImplicitOpacityAnimation(newCrumb); // ✨ Smooth fade-in for new crumbs
                    }
                    itemIdx++;
                }
            }
        }

        private Grid CreateCrumbGrid(string text, int index, bool isCurrent)
        {
            var grid = new Grid { Tag = index };

            var dimText = new TextBlock { Name = "DimText", Text = text, Style = (Style)Resources["BreadcrumbHeaderTextBlockStyle"], Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"] };
            var brightText = new TextBlock { Name = "BrightText", Text = text, Style = (Style)Resources["BreadcrumbHeaderTextBlockStyle"], Foreground = (Brush)Application.Current.Resources["TextFillColorPrimaryBrush"] };

            grid.Children.Add(dimText);
            grid.Children.Add(brightText);

            // ✨ Attach implicit animation to the bright layer so hover transitions are perfectly smooth
            EnableImplicitOpacityAnimation(brightText);

            grid.Tapped += (s, e) => {
                var g = (Grid)s;
                if (g.IsHitTestVisible)
                    ItemClicked?.Invoke(this, new SettingsBreadcrumbHeaderItemClickedEventArgs((int)g.Tag));
            };

            grid.PointerEntered += (s, e) => {
                var g = (Grid)s;
                if (g.IsHitTestVisible) GetTextLayer(g, "BrightText").Opacity = 1.0; // Automatically fades smoothly!
            };

            grid.PointerExited += (s, e) => {
                var g = (Grid)s;
                if (g.IsHitTestVisible) GetTextLayer(g, "BrightText").Opacity = 0.0; // Automatically fades smoothly!
            };

            UpdateCrumbVisuals(grid, text, index, isCurrent);
            return grid;
        }

        private void UpdateCrumbVisuals(Grid grid, string text, int index, bool isCurrent)
        {
            grid.Tag = index;
            grid.IsHitTestVisible = !isCurrent;

            var dim = GetTextLayer(grid, "DimText");
            var bright = GetTextLayer(grid, "BrightText");

            dim.Text = text;
            bright.Text = text;

            bright.Opacity = isCurrent ? 1.0 : 0.0;
        }

        /// <summary>
        /// 🚀 The Secret Sauce: Uses the Windows Composition Layer to animate Opacity changes 
        /// automatically on the GPU without Storyboards or boilerplate code.
        /// </summary>
        private void EnableImplicitOpacityAnimation(UIElement element)
        {
            var visual = ElementCompositionPreview.GetElementVisual(element);
            var compositor = visual.Compositor;

            var opacityAnimation = compositor.CreateScalarKeyFrameAnimation();
            opacityAnimation.Target = "Opacity";
            opacityAnimation.Duration = TimeSpan.FromMilliseconds(150);
            opacityAnimation.InsertExpressionKeyFrame(1.0f, "this.FinalValue");

            var implicitAnimationCollection = compositor.CreateImplicitAnimationCollection();
            implicitAnimationCollection["Opacity"] = opacityAnimation;

            visual.ImplicitAnimations = implicitAnimationCollection;
        }

        private TextBlock GetTextLayer(Grid grid, string name) => (TextBlock)grid.Children.First(c => c is TextBlock t && t.Name == name);

        private FontIcon CreateChevron() => new() { Glyph = "\uE974", FontSize = 16, FontWeight = FontWeights.Bold, Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"], Margin = new Thickness(4, 14, 4, 10), VerticalAlignment = VerticalAlignment.Center };
    }

    public sealed class SettingsBreadcrumbHeaderItemClickedEventArgs : EventArgs
    {
        public SettingsBreadcrumbHeaderItemClickedEventArgs(int index) => Index = index;
        public int Index { get; }
    }
}