using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using WinUIModToggler.ViewModels.Mods;

namespace WinUIModToggler.UI.Views.Controls.ModBrowsing;

public sealed partial class BrowseFiltersModalContent : UserControl
{
    private const double PreferredWidth = 560;
    private const double MinResponsiveWidth = 260;
    private const double HorizontalViewportMargin = 48;

    private readonly Action _closeModal;
    private XamlRoot? _attachedXamlRoot;

    public BrowseFiltersViewModel ViewModel { get; }

    public BrowseFiltersModalContent(
        BrowseFiltersViewModel viewModel,
        Action closeModal)
    {
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _closeModal = closeModal ?? throw new ArgumentNullException(nameof(closeModal));

        InitializeComponent();

        Loading += OnLoading;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoading(FrameworkElement sender, object args)
    {
        UpdateResponsiveWidth();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        AttachXamlRoot();
        UpdateResponsiveWidth();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        DetachXamlRoot();
    }

    private void AttachXamlRoot()
    {
        if (ReferenceEquals(_attachedXamlRoot, XamlRoot))
            return;

        DetachXamlRoot();
        _attachedXamlRoot = XamlRoot;
        if (_attachedXamlRoot is not null)
        {
            _attachedXamlRoot.Changed += OnXamlRootChanged;
        }
    }

    private void DetachXamlRoot()
    {
        if (_attachedXamlRoot is not null)
        {
            _attachedXamlRoot.Changed -= OnXamlRootChanged;
            _attachedXamlRoot = null;
        }
    }

    private void OnXamlRootChanged(XamlRoot sender, XamlRootChangedEventArgs args)
    {
        UpdateResponsiveWidth();
    }

    private void UpdateResponsiveWidth()
    {
        if (XamlRoot is null)
            return;

        double availableWidth = Math.Max(MinResponsiveWidth, XamlRoot.Size.Width - HorizontalViewportMargin);
        RootGrid.Width = Math.Min(PreferredWidth, availableWidth);
    }

    private void ResetButton_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.Reset();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        _closeModal();
    }
}
