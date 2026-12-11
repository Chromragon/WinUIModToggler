using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardThemeEditor.Sections;

public sealed partial class SystemElementSectionViewModel : ObservableObject
{
    private readonly CardSystemElement _systemElement;
    private readonly Action _onChanged;
    private bool _suppressUpdates;

    public string Title { get; }
    private readonly ActiveBorderSettings _border;
    public FillSectionViewModel StaticFill { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStatic))]
    [NotifyPropertyChangedFor(nameof(IsBreathing))]
    public partial int StyleIndex { get; set; }

    public bool IsStatic => StyleIndex == (int)ActiveBorderStyle.Static;
    public bool IsBreathing => StyleIndex == (int)ActiveBorderStyle.Breathing;

    public string StartColorHex
    {
        get => _border.StartColorHex;
        set
        {
            if (string.IsNullOrWhiteSpace(value) || value == StartColorHex) return;
            _border.StartColorHex = CardColorHelper.NormalizeHex(value);
            BorderChanged();
        }
    }

    public string EndColorHex
    {
        get => _border.EndColorHex;
        set
        {
            if (string.IsNullOrWhiteSpace(value) || value == EndColorHex) return;
            _border.EndColorHex = CardColorHelper.NormalizeHex(value);
            BorderChanged();
        }
    }

    public double DurationMilliseconds
    {
        get => _border.DurationMilliseconds;
        set
        {
            if (!double.IsFinite(value) || value == DurationMilliseconds) return;
            _border.DurationMilliseconds = Math.Clamp(value, 100, 60000);
            BorderChanged();
        }
    }

    partial void OnStyleIndexChanged(int value)
    {
        if (_suppressUpdates || value is < 0 or > 1) return;
        _border.Style = (ActiveBorderStyle)value;
        BorderChanged();
    }

    private void BorderChanged()
    {
        _systemElement.ActiveBorder = _border;
        _onChanged();
    }

    [ObservableProperty]
    public partial double StrokeThickness { get; set; }

    [ObservableProperty]
    public partial double CornerRadius { get; set; } = 10.0;

    public SystemElementSectionViewModel(
        CardSystemElement systemElement,
        Action onChanged,
        string title = "Active Border")
    {
        _systemElement = systemElement;
        _onChanged = onChanged;
        Title = title?.ToUpperInvariant() ?? string.Empty;

        _suppressUpdates = true;
        _border = systemElement.ActiveBorder ?? new ActiveBorderSettings();
        StaticFill = new FillSectionViewModel(_border.Fill, BorderChanged, "Border fill", borderOnly: true);
        StyleIndex = (int)_border.Style;
        StrokeThickness = systemElement.StrokeThickness;
        CornerRadius = systemElement.CornerRadius;
        _suppressUpdates = false;
    }

    partial void OnStrokeThicknessChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0) return;
        _systemElement.StrokeThickness = value;
        _onChanged();
    }

    partial void OnCornerRadiusChanged(double value)
    {
        if (_suppressUpdates || double.IsNaN(value) || value < 0) return;
        _systemElement.CornerRadius = value;
        _onChanged();
    }
}
