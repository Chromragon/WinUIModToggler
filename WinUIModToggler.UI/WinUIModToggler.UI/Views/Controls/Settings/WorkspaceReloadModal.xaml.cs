using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;

namespace WinUIModToggler.UI.Views.Controls.Settings;

public sealed partial class WorkspaceReloadModal : UserControl
{
    private readonly bool _move;

    public WorkspaceReloadModal(string destination, bool move)
    {
        _move = move;
        InitializeComponent();
        TitleText.Text = move ? "Moving workspace" : "Checking workspace";
        DestinationText.Text = destination;
        MessageText.Text = "This may take a moment.";
    }

    internal void Complete(string? warning)
    {
        TitleText.Text = _move ? "Workspace moved" : "Workspace selected";
        MessageText.Text = "Reload the app to use this workspace.";
        Progress.IsIndeterminate = false;
        Progress.Visibility = Visibility.Collapsed;

        if (warning is not null)
        {
            MoveWarning.Message = warning;
            MoveWarning.IsOpen = true;
            MoveWarning.Visibility = Visibility.Visible;
        }

        Footer.Visibility = Visibility.Visible;
        ReloadButton.Focus(FocusState.Programmatic);
    }

    private void Reload_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            App.ReloadForWorkspace();
        }
        catch (Exception ex)
        {
            ReloadError.Message = ex.Message;
            ReloadError.IsOpen = true;
            ReloadError.Visibility = Visibility.Visible;
            CloseAppButton.Visibility = Visibility.Visible;
            CloseAppButton.Focus(FocusState.Programmatic);
        }
    }

    private void CloseApp_Click(object sender, RoutedEventArgs e) => App.MainWindow.Close();
}
