using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Windows.Storage.Pickers;
using WinRT.Interop;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UI.Services;
using WinUIModToggler.UI.Utilities;

namespace WinUIModToggler.UI.Views.Controls.Settings;

internal enum StartupRecoveryAction
{
    Exit,
    Retry,
    ChooseWorkspace,
    CreateWorkspace,
    ApplyDefaultSettings,
    Continue
}

internal enum ProfileRecoveryAction
{
    Retry,
    Ignore,
    Recycle
}

public sealed partial class StartupRecoveryModal : UserControl
{
    private string? _folderPath;
    private StartupProfileProblem? _profileProblem;
    private readonly Func<ProfileRecoveryAction, StartupProfileProblem, Task<IReadOnlyList<StartupProfileProblem>>>? _recoverProfile;
    private int _resolvedProfileProblems;

    internal StartupRecoveryModal(StartupProblem workspaceProblem)
        : this(workspaceProblem, isWorkspaceFile: false, SettingsRecoveryOption.None)
    {
    }

    internal static StartupRecoveryModal ForWorkspaceFile(StartupProblem problem, SettingsRecoveryOption settingsRecovery,
        string? recoveryError = null)
    {
        var dialog = new StartupRecoveryModal(problem, isWorkspaceFile: true, settingsRecovery);
        if (recoveryError is not null)
        {
            string action = settingsRecovery == SettingsRecoveryOption.CreateDefaults ? "create" : "restore";
            dialog.ShowActionError($"Couldn't {action} default settings", recoveryError);
        }
        return dialog;
    }

    private StartupRecoveryModal(StartupProblem problem, bool isWorkspaceFile, SettingsRecoveryOption settingsRecovery)
    {
        InitializeComponent();
        Heading.Text = isWorkspaceFile ? "Couldn't read a workspace file" : "Couldn't open the workspace";
        ShowProblem(problem, showFileDetails: isWorkspaceFile);
        if (isWorkspaceFile)
        {
            HideWorkspaceActions();
            if (settingsRecovery != SettingsRecoveryOption.None)
            {
                bool create = settingsRecovery == SettingsRecoveryOption.CreateDefaults;
                DefaultSettingsButton.Content = create ? "Create default settings" : "Restore default settings";
                DefaultSettingsButton.Visibility = Visibility.Visible;
                if (!create)
                    ToolTipService.SetToolTip(DefaultSettingsButton, "Back up the original file and restore default app settings");
            }
        }
    }

    internal StartupRecoveryModal(IReadOnlyList<StartupProfileProblem> problems,
        Func<ProfileRecoveryAction, StartupProfileProblem, Task<IReadOnlyList<StartupProfileProblem>>> recoverProfile)
    {
        InitializeComponent();
        _recoverProfile = recoverProfile;
        HideWorkspaceActions();
        IgnoreProfileButton.Visibility = Visibility.Visible;
        DeleteProfileButton.Visibility = Visibility.Visible;
        ShowProfileProblem(problems[0], problems.Count);
    }

    private void HideWorkspaceActions()
    {
        WorkspaceChooseButton.Visibility = Visibility.Collapsed;
        WorkspaceCreateButton.Visibility = Visibility.Collapsed;
    }

    private void ShowProblem(StartupProblem problem, bool showFileDetails)
    {
        WorkspaceProblem.Visibility = Visibility.Visible;
        WorkspaceProblemTitle.Text = problem.Message.TrimEnd('.');
        AutomationProperties.SetName(WorkspaceProblem, WorkspaceProblemTitle.Text);
        _folderPath = problem.Path;
        WorkspaceFolderButton.Visibility = FindOpenFolder(_folderPath) is null ? Visibility.Collapsed : Visibility.Visible;
        if (showFileDetails)
        {
            WorkspaceFolderLabel.Text = "Open folder";
            AutomationProperties.SetName(WorkspaceFolderButton, "Open folder");
        }
        else if (!Directory.Exists(_folderPath))
        {
            AutomationProperties.SetName(WorkspaceFolderButton, "Open location (parent folder)");
            ToolTipService.SetToolTip(WorkspaceFolderButton, "Open parent folder");
        }

        string? details = problem.Detail;
        if (showFileDetails)
            details = string.IsNullOrWhiteSpace(details) ? problem.Path : $"{problem.Path}\n\n{details}";

        if (details is not null)
        {
            WorkspaceDetailsText.Text = details;
            WorkspaceDetails.Visibility = Visibility.Visible;
        }
    }

    private void ShowProfileProblem(StartupProfileProblem profile, int remaining)
    {
        if (!string.Equals(_profileProblem?.FolderPath, profile.FolderPath, StringComparison.OrdinalIgnoreCase))
            WorkspaceDetails.IsExpanded = false;

        _profileProblem = profile;
        Heading.Text = "Couldn't open a game profile";
        ProfileName.Text = profile.Problem.Name;
        int total = _resolvedProfileProblems + remaining;
        ProfileProgress.Text = total > 1 ? $"{_resolvedProfileProblems + 1} of {total}" : string.Empty;
        ProfileHeader.Visibility = Visibility.Visible;
        ShowProblem(profile.Problem, showFileDetails: true);
    }

    internal (StartupRecoveryAction Action, string? FolderPath) Result { get; private set; }

    private async void Retry_Click(object sender, RoutedEventArgs e)
    {
        if (_profileProblem is null)
            Complete(StartupRecoveryAction.Retry);
        else
            await ProcessProfileActionAsync(ProfileRecoveryAction.Retry, (Button)sender);
    }

    private void DefaultSettings_Click(object sender, RoutedEventArgs e) => Complete(StartupRecoveryAction.ApplyDefaultSettings);
    private async void ChooseWorkspace_Click(object sender, RoutedEventArgs e) =>
        await SelectActionAsync(StartupRecoveryAction.ChooseWorkspace, (Button)sender);
    private async void CreateWorkspace_Click(object sender, RoutedEventArgs e) =>
        await SelectActionAsync(StartupRecoveryAction.CreateWorkspace, (Button)sender);
    private async void IgnoreProfile_Click(object sender, RoutedEventArgs e) =>
        await ProcessProfileActionAsync(ProfileRecoveryAction.Ignore, (Button)sender);

    private void DeleteProfile_Click(object sender, RoutedEventArgs e)
    {
        if (_profileProblem is not { } profile)
            return;

        ActionError.IsOpen = false;
        ProfileConfirmationText.Text = $"Move the {profile.Problem.Name} profile folder from this workspace to the Recycle Bin?";
        ProfileConfirmationPath.Text = profile.FolderPath;
        SetProfileConfirmationVisible(true);
        CancelRecycleButton.Focus(FocusState.Programmatic);
    }

    private void CancelRecycle_Click(object sender, RoutedEventArgs e)
    {
        SetProfileConfirmationVisible(false);
        DeleteProfileButton.Focus(FocusState.Programmatic);
    }

    private async void ConfirmRecycle_Click(object sender, RoutedEventArgs e) =>
        await ProcessProfileActionAsync(ProfileRecoveryAction.Recycle, DeleteProfileButton);

    private void SetProfileConfirmationVisible(bool visible)
    {
        Heading.Text = visible ? "Remove this game profile?" : "Couldn't open a game profile";
        var recoveryVisibility = visible ? Visibility.Collapsed : Visibility.Visible;
        ProfileHeader.Visibility = recoveryVisibility;
        WorkspaceProblem.Visibility = recoveryVisibility;
        WorkspaceDetails.Visibility = recoveryVisibility;
        RecoveryFooter.Visibility = recoveryVisibility;
        ProfileConfirmation.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        ConfirmationFooter.Visibility = ProfileConfirmation.Visibility;
    }

    private async Task ProcessProfileActionAsync(ProfileRecoveryAction action, Button source)
    {
        if (!IsEnabled || _profileProblem is not { } profile || _recoverProfile is null)
            return;

        ActionError.IsOpen = false;
        IReadOnlyList<StartupProfileProblem> remaining;
        IsEnabled = false;
        try
        {
            remaining = await _recoverProfile(action, profile);
        }
        catch (Exception ex) when (StartupProblem.IsDataFailure(ex) || ex is COMException)
        {
            SetProfileConfirmationVisible(false);
            ShowActionError(action == ProfileRecoveryAction.Recycle
                ? "Couldn't move the profile to the Recycle Bin" : "Couldn't recheck the game profile", ex.Message);
            if (IsLoaded)
            {
                IsEnabled = true;
                source.Focus(FocusState.Programmatic);
            }
            return;
        }
        finally
        {
            IsEnabled = true;
        }

        if (!IsLoaded)
            return;

        if (remaining.Count == 0)
        {
            Complete(StartupRecoveryAction.Continue);
            return;
        }

        var next = remaining.FirstOrDefault(problem =>
            string.Equals(problem.FolderPath, profile.FolderPath, StringComparison.OrdinalIgnoreCase));
        if (next is null)
            _resolvedProfileProblems++;

        SetProfileConfirmationVisible(false);
        ShowProfileProblem(next ?? remaining[0], remaining.Count);
        (next is null ? RetryButton : source).Focus(FocusState.Programmatic);
    }

    private async Task SelectActionAsync(StartupRecoveryAction action, Button source)
    {
        if (!IsEnabled)
            return;

        string? folderPath = null;
        IsEnabled = false;
        ActionError.IsOpen = false;
        try
        {
            var picker = new FolderPicker
            {
                CommitButtonText = action == StartupRecoveryAction.CreateWorkspace
                    ? "Create workspace here" : "Use this workspace"
            };
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.MainWindow));
            picker.FileTypeFilter.Add("*");
            folderPath = (await picker.PickSingleFolderAsync())?.Path;
        }
        catch (Exception ex) when (StartupProblem.IsDataFailure(ex) || ex is COMException)
        {
            ShowActionError("Couldn't open the folder picker", ex.Message);
        }
        finally
        {
            IsEnabled = true;
        }

        if (!IsLoaded)
            return;

        if (string.IsNullOrWhiteSpace(folderPath))
        {
            source.Focus(FocusState.Programmatic);
            return;
        }

        Complete(action, folderPath);
    }

    private void Complete(StartupRecoveryAction action, string? folderPath = null)
    {
        if (!IsEnabled)
            return;

        IsEnabled = false;
        Result = (action, folderPath);
        App.Services.GetRequiredService<ModalService>().Close();
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        if (_folderPath is null)
            return;
        try
        {
            string folder = FindOpenFolder(_folderPath) ?? throw new DirectoryNotFoundException("The folder is unavailable.");

            ExplorerLauncher.OpenFolder(folder);
            ActionError.IsOpen = false;
        }
        catch (Exception ex) when (StartupProblem.IsDataFailure(ex) || ex is System.ComponentModel.Win32Exception)
        {
            ShowActionError("Couldn't open the folder", ex.Message);
        }
    }

    private void ShowActionError(string title, string message)
    {
        ActionError.Title = title;
        ActionError.Message = message;
        ActionError.IsOpen = true;
    }

    private static string? FindOpenFolder(string path)
    {
        try
        {
            if (!Path.IsPathFullyQualified(path))
                return null;

            string? folder = path;
            while (folder is not null && !Directory.Exists(folder))
                folder = Path.GetDirectoryName(folder);
            return folder;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
