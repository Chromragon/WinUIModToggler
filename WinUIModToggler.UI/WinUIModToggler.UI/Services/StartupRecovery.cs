using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using WinRT.Interop;
using WinUIModToggler.AppRuntime.Models;
using WinUIModToggler.AppRuntime.Services;
using WinUIModToggler.UI.Utilities;
using WinUIModToggler.UI.Views.Controls.Settings;

namespace WinUIModToggler.UI.Services;

internal sealed class StartupRecovery(MainWindow window, ModalService modal)
{
    private bool _windowShown;
    internal bool HadProfileRecovery { get; private set; }

    internal async Task<StartupWorkspace?> PrepareWorkspaceAsync()
    {
        string? path = null;
        bool rememberLocation = false;
        StartupWorkspace? workspace = null;
        var ignoredProfiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var choice = (Action: StartupRecoveryAction.Retry, FolderPath: (string?)null);
        while (choice.Action != StartupRecoveryAction.Exit)
        {
            string? creationParent = null;
            try
            {
                switch (choice)
                {
                    case (StartupRecoveryAction.ChooseWorkspace, { } selectedPath):
                        path = selectedPath;
                        rememberLocation = true;
                        ignoredProfiles.Clear();
                        break;
                    case (StartupRecoveryAction.CreateWorkspace, { } parent):
                        creationParent = parent;
                        path = await Task.Run(() => WorkspaceLocation.CreateWorkspace(parent));
                        rememberLocation = true;
                        ignoredProfiles.Clear();
                        break;
                    case (StartupRecoveryAction.ApplyDefaultSettings, _) when workspace?.SettingsProblem is { } fileProblem:
                        try
                        {
                            await Task.Run(workspace.RecoverSettings);
                        }
                        catch (Exception ex) when (StartupProblem.IsDataFailure(ex))
                        {
                            choice = await ShowAsync(StartupRecoveryModal.ForWorkspaceFile(fileProblem,
                                workspace.SettingsRecovery, ex.Message));
                            continue;
                        }
                        break;
                    case (StartupRecoveryAction.Retry, _) when !rememberLocation:
                        path = null;
                        break;
                }

                path ??= await Task.Run(WorkspaceLocation.GetLaunchPath);
                workspace = await Task.Run(() => StartupWorkspace.Inspect(path, ignoredProfiles));
                if (workspace.ProfileProblems.Count != 0)
                {
                    HadProfileRecovery = true;
                    workspace = await RecoverProfilesAsync(workspace, ignoredProfiles);
                }

                if (workspace.SettingsProblem is { } settingsProblem)
                {
                    choice = await ShowAsync(StartupRecoveryModal.ForWorkspaceFile(settingsProblem, workspace.SettingsRecovery));
                    continue;
                }

                await Task.Run(() => WorkspaceLocation.UseAtLaunch(workspace, rememberLocation));
                return workspace;
            }
            catch (Exception ex) when (StartupProblem.IsDataFailure(ex) || ex is System.Runtime.InteropServices.COMException)
            {
                var problem = WorkspaceLocation.DescribeLaunchError(creationParent ?? path ?? WorkspaceLocation.CurrentPath,
                    ex, creatingWorkspace: creationParent is not null);
                choice = await ShowAsync(new StartupRecoveryModal(problem));
            }
        }

        return null;
    }

    private async Task<StartupWorkspace> RecoverProfilesAsync(StartupWorkspace workspace, HashSet<string> ignoredProfiles)
    {
        string workspacePath = workspace.Path;
        await ShowAsync(new StartupRecoveryModal(workspace.ProfileProblems, ApplyProfileActionAsync));
        return workspace;

        async Task<IReadOnlyList<StartupProfileProblem>> ApplyProfileActionAsync(ProfileRecoveryAction action,
            StartupProfileProblem profile)
        {
            if (action == ProfileRecoveryAction.Ignore)
                ignoredProfiles.Add(profile.FolderPath);

            var inspected = await Task.Run(() => StartupWorkspace.Inspect(workspacePath, ignoredProfiles));
            if (action == ProfileRecoveryAction.Recycle &&
                inspected.ProfileProblems.FirstOrDefault(problem =>
                    string.Equals(problem.FolderPath, profile.FolderPath, StringComparison.OrdinalIgnoreCase)) is { } current)
            {
                string folder = inspected.GetProfileFolderForRemoval(current);
                RecycleBin.MoveFolder(folder, WindowNative.GetWindowHandle(window));
                inspected = await Task.Run(() => StartupWorkspace.Inspect(workspacePath, ignoredProfiles));
            }

            workspace = inspected;
            return workspace.ProfileProblems;
        }
    }

    private async Task<(StartupRecoveryAction Action, string? FolderPath)> ShowAsync(StartupRecoveryModal dialog)
    {
        if (!_windowShown)
        {
            _windowShown = true;
            window.ApplyLaunchWindowSize(LaunchWindowSize.Default, atLaunch: true);
            window.ApplyAppBackdrop(AppBackdrop.None);
            window.ApplyColorPreset();
            window.Activate();
        }

        await modal.ShowAsync(dialog, closeOnBackdropClick: false, closeOnEscape: false);
        return dialog.Result;
    }
}
