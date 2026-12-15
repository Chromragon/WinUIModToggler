using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using WinUIModToggler.UIPrimitives.Forms;

namespace WinUIModToggler.UI.Behaviors;

public static class ValidationPresentation
{
    private sealed class Subscription
    {
        private readonly InfoBar _infoBar;
        private IFormGroup? _form;
        private INotifyPropertyChanged? _observableForm;

        public Subscription(InfoBar infoBar)
        {
            _infoBar = infoBar;
            _infoBar.Loaded += OnInfoBarLoaded;
            _infoBar.Unloaded += OnInfoBarUnloaded;
        }

        public void SetForm(IFormGroup? form)
        {
            DetachPropertyChanged();

            _form = form;
            _observableForm = form;

            if (_infoBar.IsLoaded)
            {
                AttachPropertyChanged();
            }

            Update();
        }

        public void Update()
        {
            var policy = GetPolicy(_infoBar);

            if (_form is null || policy is null)
                return;

            var state = policy.Evaluate(_form);

            _infoBar.IsOpen = state.IsOpen;
            _infoBar.Severity = state.Severity;
            _infoBar.Message = state.Message;
        }

        private void OnInfoBarLoaded(object sender, RoutedEventArgs e)
        {
            AttachPropertyChanged();
            Update();
        }

        private void OnInfoBarUnloaded(object sender, RoutedEventArgs e)
        {
            DetachPropertyChanged();
        }

        private void AttachPropertyChanged()
        {
            if (_observableForm is not null)
            {
                _observableForm.PropertyChanged -= OnFormPropertyChanged;
                _observableForm.PropertyChanged += OnFormPropertyChanged;
            }
        }

        private void DetachPropertyChanged()
        {
            if (_observableForm is not null)
            {
                _observableForm.PropertyChanged -= OnFormPropertyChanged;
            }
        }

        private void OnFormPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            Update();
        }
    }

    private static readonly ConditionalWeakTable<InfoBar, Subscription> _subscriptions = new();

    private static Subscription GetSubscription(InfoBar infoBar)
    {
        return _subscriptions.GetValue(
            infoBar,
            static bar => new Subscription(bar));
    }

    public static readonly DependencyProperty FormProperty =
        DependencyProperty.RegisterAttached(
            "Form",
            typeof(IFormGroup),
            typeof(ValidationPresentation),
            new PropertyMetadata(null, OnFormChanged));

    public static readonly DependencyProperty PolicyProperty =
        DependencyProperty.RegisterAttached(
            "Policy",
            typeof(InfoBarPresentationPolicy),
            typeof(ValidationPresentation),
            new PropertyMetadata(null, OnPolicyChanged));

    public static IFormGroup? GetForm(DependencyObject obj)
        => (IFormGroup?)obj.GetValue(FormProperty);

    public static void SetForm(DependencyObject obj, IFormGroup? value)
        => obj.SetValue(FormProperty, value);

    public static InfoBarPresentationPolicy? GetPolicy(DependencyObject obj)
        => (InfoBarPresentationPolicy?)obj.GetValue(PolicyProperty);

    public static void SetPolicy(DependencyObject obj, InfoBarPresentationPolicy? value)
        => obj.SetValue(PolicyProperty, value);

    private static void OnFormChanged(
        DependencyObject d,
        DependencyPropertyChangedEventArgs e)
    {
        if (d is not InfoBar infoBar)
            return;

        GetSubscription(infoBar).SetForm((IFormGroup?)e.NewValue);
    }

    private static void OnPolicyChanged(
        DependencyObject d,
        DependencyPropertyChangedEventArgs e)
    {
        if (d is not InfoBar infoBar)
            return;

        GetSubscription(infoBar).Update();
    }
}

public sealed record InfoBarPresentationResult(
    bool IsOpen,
    InfoBarSeverity Severity,
    string Message);

public abstract class InfoBarPresentationPolicy
{
    public abstract InfoBarPresentationResult Evaluate(IFormGroup form);
}

public sealed class SettingsFlyoutInfoBarPolicy : InfoBarPresentationPolicy
{
    private const string ErrorHeader = "Please fix the following issues:";
    private const string SuccessMessage = "All fields look good!";

    public override InfoBarPresentationResult Evaluate(IFormGroup form)
    {
        if (form.IsInvalid &&
            (form.IsSubmitted ||
             form.Fields.Values.Any(f => f.HasBecomeInvalidAfterEdit)))
        {
            return new(
                IsOpen: true,
                Severity: InfoBarSeverity.Error,
                Message: BuildBulletedList(form));
        }

        if (form.IsValid &&
            form.Fields.Values.Any(f => f.HasBecomeInvalidAfterEdit))
        {
            return new(
                IsOpen: true,
                Severity: InfoBarSeverity.Success,
                Message: SuccessMessage);
        }

        return new(
            IsOpen: false,
            Severity: InfoBarSeverity.Informational,
            Message: string.Empty);
    }

    private static string BuildBulletedList(IFormGroup form)
    {
        var activeErrors = form.Fields.Values
            .Where(f => f.IsInvalid && !string.IsNullOrWhiteSpace(f.InlineErrorMessage))
            .Select(f => f.InlineErrorMessage!);

        return FormatErrors(activeErrors);
    }

    internal static string FormatErrors(IEnumerable<string> errors) =>
        ErrorHeader + Environment.NewLine +
        string.Join(Environment.NewLine, errors.Select(error => $"• {error}"));
}
