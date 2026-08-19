using System.ComponentModel;

namespace WinUIModToggler.UIPrimitives.Forms;

public interface IFormField : INotifyPropertyChanged
{
    // 🎯 Core Status API (Angular-Aligned Validation)
    bool IsValid { get; }
    bool IsInvalid { get; }
    string? InlineErrorMessage { get; }

    // 🎯 UX State Tracking API (Angular-Aligned Interaction + Session Latch)
    bool IsTouched { get; }
    bool IsDirty { get; }
    bool HasBecomeInvalidAfterEdit { get; }

    // 🎯 Behavioral Actions
    void MarkAsTouched();
    void Validate();
    void Reset();
    void SetInitialValue();
}