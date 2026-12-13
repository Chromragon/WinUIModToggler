using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using System;
using System.Reactive;
using System.Threading.Tasks;
using Windows.System;
using WinUIModToggler.UIPrimitives.Forms;

namespace WinUIModToggler.UI.Views.Controls.Common;

public sealed partial class NameModalContent : UserControl
{
    private readonly Func<Task> _closeModal;

    public FormGroup<NameFields, Unit> Form { get; }

    public NameModalContent(
        string title,
        string confirmText,
        string initialValue,
        Action<string> onConfirm,
        Func<Task> closeModal,
        string fieldLabel,
        string placeholder = "",
        Func<string, string?>? validateName = null)
    {
        ArgumentNullException.ThrowIfNull(onConfirm);
        _closeModal = closeModal ?? throw new ArgumentNullException(nameof(closeModal));
        Form = FormGroup.Create(new NameFields
        {
            Name = new FormField<string>(
                initialValue ?? string.Empty,
                Validators.Required("Name cannot be empty."),
                name => validateName?.Invoke(name.Trim()))
        })
        .OnSubmit(fields =>
        {
            onConfirm(fields.Name.Value.Trim());
            return Task.CompletedTask;
        })
        .Build();

        InitializeComponent();

        TitleTextBlock.Text = title;
        ConfirmButton.Content = confirmText;
        NameTextBox.Header = fieldLabel;
        NameTextBox.PlaceholderText = placeholder;
        if (!Form.CanSubmit)
            ConfirmButton.Style = (Style)Application.Current.Resources["InitiallyDisabledAccentButtonStyle"];

        Loaded += (_, _) =>
        {
            NameTextBox.Focus(FocusState.Programmatic);
            NameTextBox.SelectAll();
        };
    }

    private async void NameTextBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            await SubmitAsync();
        }
    }

    private async void ConfirmButton_Click(object sender, RoutedEventArgs e) => await SubmitAsync();

    private async void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        if (IsEnabled)
            await _closeModal();
    }

    private async Task SubmitAsync()
    {
        if (!IsEnabled || !Form.CanSubmit)
            return;

        IsEnabled = false;
        var xamlRoot = XamlRoot;
        var closing = _closeModal();
        try
        {
            await Form.SubmitAsync();
        }
        catch (Exception ex)
        {
            await closing;
            if (xamlRoot is null)
                return;

            var error = new ContentDialog
            {
                XamlRoot = xamlRoot,
                Title = "Couldn't save the name",
                Content = ex.Message,
                CloseButtonText = "OK"
            };
            await error.ShowAsync();
            return;
        }

        await closing;
    }

    public sealed class NameFields
    {
        public required FormField<string> Name { get; init; }
    }
}
