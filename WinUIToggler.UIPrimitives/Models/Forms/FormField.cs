using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Linq;

namespace WinUIModToggler.UIPrimitives.Forms;

public partial class FormField<T> : ObservableObject, IFormField
{
    private readonly Func<T, string?>[] _validators;
    private T _initialValue;

    [ObservableProperty] private T _value;

    // 🎯 Angular Interaction States
    [ObservableProperty] private bool _isTouched;
    [ObservableProperty] private bool _isPristine = true;

    // 🎯 Session Latch
    [ObservableProperty] private bool _hasBecomeInvalidAfterEdit;

    // Derived Value State
    public bool IsDirty => !IsPristine;

    // 🎯 Angular Validation States
    [ObservableProperty] private string? _inlineErrorMessage;
    public bool IsValid => string.IsNullOrEmpty(InlineErrorMessage);
    public bool IsInvalid => !IsValid;

    public FormField(T initialValue, params Func<T, string?>[] validators)
    {
        _initialValue = initialValue;
        _value = initialValue;
        _validators = validators;

        EvaluateValidationRules(initialValue);
    }

    private bool _isResetting;

    partial void OnValueChanging(T value)
    {
        if (_isResetting)
            return;

        IsPristine = EqualityComparer<T>.Default.Equals(value, _initialValue);
        IsTouched = true;

        EvaluateValidationRules(value);

        if (IsInvalid)
        {
            HasBecomeInvalidAfterEdit = true;
        }
    }

    public void MarkAsTouched()
    {
        if (!IsTouched)
        {
            IsTouched = true;
            NotifyUIComputedProperties();
        }
    }

    public void Validate() => EvaluateValidationRules(Value);

    private void EvaluateValidationRules(T value)
    {
        InlineErrorMessage = _validators
            .Select(v => v(value))
            .FirstOrDefault(msg => msg != null);

        NotifyUIComputedProperties();
    }

    public void Reset()
    {
        _isResetting = true;

        try
        {
            _value = _initialValue;
            OnPropertyChanged(nameof(Value));

            IsPristine = true;
            IsTouched = false;
            HasBecomeInvalidAfterEdit = false;

            EvaluateValidationRules(_initialValue);
        }
        finally
        {
            _isResetting = false;
        }
    }

    private void NotifyUIComputedProperties()
    {
        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(IsValid));
        OnPropertyChanged(nameof(IsInvalid));
    }

    public void SetInitialValue()
    {
        _initialValue = Value;
    }
}