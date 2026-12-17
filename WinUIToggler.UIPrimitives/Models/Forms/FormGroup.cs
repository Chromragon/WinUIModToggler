using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reactive;
using System.Reflection;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;

namespace WinUIModToggler.UIPrimitives.Forms;

public sealed partial class FormGroup<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TFields, TResult>
    : ObservableObject, IFormGroup
    where TFields : class
{
    private readonly Dictionary<string, IFormField> _fields = [];
    private readonly TFields _typedFields;
    private readonly Func<TFields, Task<TResult>> _submitAction;
    private readonly bool _resetOnSubmit;
    private readonly bool _acceptChangesOnSubmit;

    private bool _isResetting;
    private bool _isSubmitting;

    public TFields Fields => _typedFields;
    IReadOnlyDictionary<string, IFormField> IFormGroup.Fields => _fields;

    [ObservableProperty]
    public partial bool IsSubmitted { get; set; }

    public bool IsValid => _fields.Values.All(f => f.IsValid);
    public bool IsInvalid => !IsValid;
    public bool CanSubmit => !_isSubmitting && IsValid;
    public bool IsDirty => _fields.Values.Any(f => f.IsDirty);
    public bool IsPristine => !IsDirty;
    public bool IsTouched => _fields.Values.Any(f => f.IsTouched);

    internal FormGroup(
        TFields fields,
        Func<TFields, Task<TResult>> submitAction,
        bool resetOnSubmit,
        bool acceptChangesOnSubmit)
    {
        _typedFields = fields;
        _submitAction = submitAction;
        _resetOnSubmit = resetOnSubmit;
        _acceptChangesOnSubmit = acceptChangesOnSubmit;

        RegisterFields();
    }

    /// <summary>
    /// Executes the submit pipeline with strongly typed return results.
    /// </summary>
    public async Task<TResult?> SubmitAsync()
    {
        if (_isSubmitting)
            return default;

        _isSubmitting = true;
        try
        {
            OnPropertyChanged(nameof(CanSubmit));
            MarkAsSubmitted();

            if (!IsValid)
                return default;

            TResult result = await _submitAction(_typedFields);

            if (_acceptChangesOnSubmit)
                AcceptChanges();

            if (_resetOnSubmit)
                Reset();

            return result;
        }
        finally
        {
            _isSubmitting = false;
            OnPropertyChanged(nameof(CanSubmit));
        }
    }

    private void RegisterFields()
    {
        foreach (PropertyInfo property in typeof(TFields).GetProperties())
        {
            if (property.GetValue(_typedFields) is not IFormField field)
                continue;

            _fields[property.Name] = field;
            field.PropertyChanged += HandleFieldPropertyChanged;
        }
    }

    private void HandleFieldPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_isResetting)
            return;

        if (e.PropertyName is nameof(IFormField.IsValid)
            or nameof(IFormField.IsInvalid)
            or nameof(IFormField.HasBecomeInvalidAfterEdit)
            or nameof(IFormField.IsTouched))
        {
            NotifyFormStateChanged();
        }
    }

    public void MarkAsSubmitted()
    {
        IsSubmitted = true;

        foreach (var field in _fields.Values)
            field.Validate();

        NotifyFormStateChanged();
    }

    public void AcceptChanges()
    {
        foreach (var field in _fields.Values)
            field.SetInitialValue();
    }

    public void Reset()
    {
        _isResetting = true;

        try
        {
            IsSubmitted = false;

            foreach (var field in _fields.Values)
                field.Reset();
        }
        finally
        {
            _isResetting = false;
            NotifyFormStateChanged();
        }
    }

    private void NotifyFormStateChanged()
    {
        OnPropertyChanged(nameof(IsValid));
        OnPropertyChanged(nameof(CanSubmit));
        OnPropertyChanged(nameof(IsInvalid));
        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(IsPristine));
        OnPropertyChanged(nameof(IsTouched));
    }
}

public static class FormGroup
{
    public static FormGroupBuilder<TFields> Create<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TFields>(
        TFields fields)
        where TFields : class
    {
        return new FormGroupBuilder<TFields>(fields);
    }
}

public sealed class FormGroupBuilder<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TFields>(
    TFields fields)
    where TFields : class
{
    private bool _resetOnSubmit;
    private bool _acceptChangesOnSubmit;

    public FormGroupBuilder<TFields> AcceptChangesOnSubmit()
    {
        _acceptChangesOnSubmit = true;
        return this;
    }

    public FormGroupBuilder<TFields> ResetOnSubmit()
    {
        _resetOnSubmit = true;
        return this;
    }

    public ConfiguredFormGroupBuilder<TFields, TResult> OnSubmit<TResult>(
        Func<TFields, Task<TResult>> submitAction)
    {
        return new ConfiguredFormGroupBuilder<TFields, TResult>(
            fields,
            submitAction,
            _resetOnSubmit,
            _acceptChangesOnSubmit);
    }

    public ConfiguredFormGroupBuilder<TFields, Unit> OnSubmit(
        Func<TFields, Task> submitAction)
    {
        return new ConfiguredFormGroupBuilder<TFields, Unit>(
            fields,
            async f =>
            {
                await submitAction(f);
                return default;
            },
            _resetOnSubmit,
            _acceptChangesOnSubmit);
    }
}

public sealed class ConfiguredFormGroupBuilder<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TFields, TResult>(
    TFields fields,
    Func<TFields, Task<TResult>> submitAction,
    bool resetOnSubmit,
    bool acceptChangesOnSubmit)
    where TFields : class
{
    private bool _resetOnSubmit = resetOnSubmit;
    private bool _acceptChangesOnSubmit = acceptChangesOnSubmit;

    public ConfiguredFormGroupBuilder<TFields, TResult> AcceptChangesOnSubmit()
    {
        _acceptChangesOnSubmit = true;
        return this;
    }

    public ConfiguredFormGroupBuilder<TFields, TResult> ResetOnSubmit()
    {
        _resetOnSubmit = true;
        return this;
    }

    public FormGroup<TFields, TResult> Build()
    {
        return new FormGroup<TFields, TResult>(
            fields,
            submitAction,
            _resetOnSubmit,
            _acceptChangesOnSubmit);
    }
}
