using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using System;
using System.Reactive;
using System.Threading.Tasks;
using Windows.System;
using WinUIModToggler.UIPrimitives.Forms;
using WinUIModToggler.ViewModels.GameProfiles;

namespace WinUIModToggler.UI.Views.Controls.ModBrowsing;

public sealed partial class CreateModLinkModalContent : UserControl
{
    private readonly Func<Task> _closeModal;

    public FormGroup<ModLinkFields, Unit> Form { get; }

    public CreateModLinkModalContent(FormGroup<ModLinkFields, Unit> form, Func<Task> closeModal)
    {
        Form = form;
        _closeModal = closeModal;
        InitializeComponent();

        Loaded += (_, _) => NameTextBox.Focus(FocusState.Programmatic);
    }

    private async void CreateButton_Click(object sender, RoutedEventArgs e) => await SubmitAsync();

    private async void CancelButton_Click(object sender, RoutedEventArgs e) => await _closeModal();

    private async void Input_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter || !Form.CanSubmit)
            return;

        e.Handled = true;
        await SubmitAsync();
    }

    private async Task SubmitAsync()
    {
        if (!IsEnabled || !Form.CanSubmit)
            return;

        IsEnabled = false;
        SaveError.IsOpen = false;
        try
        {
            await Form.SubmitAsync();
            if (IsLoaded)
                await _closeModal();
        }
        catch (Exception ex)
        {
            SaveError.Message = ex.Message;
            SaveError.IsOpen = true;
        }
        finally
        {
            IsEnabled = true;
        }
    }
}
