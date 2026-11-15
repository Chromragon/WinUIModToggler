using Microsoft.UI.Xaml;
using System.Threading.Tasks;
using WinUIModToggler.UI.Views.Controls.Common;

namespace WinUIModToggler.UI.Services;

public sealed class ModalService
{
    private ModalHost? _host;

    public bool IsOpen => _host?.IsOpen ?? false;

    internal void AttachHost(ModalHost host, UIElement backgroundRoot)
    {
        _host = host;
        _host.AttachBackgroundRoot(backgroundRoot);
    }

    internal void DetachHost()
    {
        _host?.DetachBackgroundRoot();
        _host = null;
    }

    public Task ShowAsync(
        UIElement content,
        bool closeOnBackdropClick = true,
        bool closeOnEscape = true)
    {
        if (_host is null)
        {
            return Task.CompletedTask;
        }

        return _host.ShowAsync(content, closeOnBackdropClick, closeOnEscape);
    }

    public Task CloseAsync()
    {
        if (_host is null)
        {
            return Task.CompletedTask;
        }

        return _host.CloseAsync();
    }

    public void Close()
    {
        _ = CloseAsync();
    }
}
