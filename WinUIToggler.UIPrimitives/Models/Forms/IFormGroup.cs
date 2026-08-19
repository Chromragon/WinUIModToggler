using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WinUIModToggler.UIPrimitives.Forms;

public interface IFormGroup : INotifyPropertyChanged
{
    bool IsValid { get; }
    bool IsInvalid { get; }
    bool IsDirty { get; }
    bool IsPristine { get; }
    bool IsTouched { get; }
    bool IsSubmitted { get; }

    IReadOnlyDictionary<string, IFormField> Fields { get; }
}
