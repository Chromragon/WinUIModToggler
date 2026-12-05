using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.UI.Utilities;

internal sealed partial class WindowMaterialBackdrop : SystemBackdrop
{
    private AppBackdrop _material = AppBackdrop.None;
    private ISystemBackdropControllerWithTargets? _controller;
    private ICompositionSupportsSystemBackdrop? _target;
    private SystemBackdropConfiguration? _configuration;

    internal bool SetMaterial(AppBackdrop material)
    {
        var supportedMaterial = material switch
        {
            AppBackdrop.Mica or AppBackdrop.MicaAlt when MicaController.IsSupported() => material,
            AppBackdrop.Acrylic or AppBackdrop.ThinAcrylic when DesktopAcrylicController.IsSupported() => material,
            _ => AppBackdrop.None
        };

        if (_material != supportedMaterial)
        {
            _material = supportedMaterial;
            UpdateController();
        }

        return supportedMaterial != AppBackdrop.None;
    }

    protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop target, XamlRoot xamlRoot)
    {
        base.OnTargetConnected(target, xamlRoot);
        _target = target;
        _configuration = GetDefaultSystemBackdropConfiguration(target, xamlRoot);
        UpdateController();
    }

    protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop target)
    {
        DisconnectController();
        _target = null;
        _configuration = null;
        base.OnTargetDisconnected(target);
    }

    private void UpdateController()
    {
        if (_target is not { } target || _configuration is not { } configuration)
            return;

        ISystemBackdropControllerWithTargets? next = _material switch
        {
            AppBackdrop.Mica => new MicaController { Kind = MicaKind.Base },
            AppBackdrop.MicaAlt => new MicaController { Kind = MicaKind.BaseAlt },
            AppBackdrop.Acrylic => new DesktopAcrylicController { Kind = DesktopAcrylicKind.Base },
            AppBackdrop.ThinAcrylic => new DesktopAcrylicController { Kind = DesktopAcrylicKind.Thin },
            _ => null
        };
        next?.SetSystemBackdropConfiguration(configuration);

        // Keep the Window.SystemBackdrop and its target connected during a material change.
        DisconnectController();
        _controller = next;
        _controller?.AddSystemBackdropTarget(target);
    }

    private void DisconnectController()
    {
        _controller?.RemoveAllSystemBackdropTargets();
        _controller?.Dispose();
        _controller = null;
    }
}
