using CommunityToolkit.Mvvm.ComponentModel;
using WinUIModToggler.AppRuntime.Models;

namespace WinUIModToggler.ViewModels.CardThemeEditor.Sections;

public sealed partial class FourValueEditorViewModel : ObservableObject
{
    private readonly Action<double, double, double, double> _apply;
    private double _first;
    private double _second;
    private double _third;
    private double _fourth;

    public string Title { get; }
    public string Header { get; }
    public double Minimum { get; }
    public double Maximum { get; }
    public bool IsCornerRadius { get; }
    public string FirstLabel => IsCornerRadius ? "Top Left" : "Left";
    public string SecondLabel => IsCornerRadius ? "Top Right" : "Top";
    public string ThirdLabel => IsCornerRadius ? "Bottom Left" : "Right";
    public string FourthLabel => IsCornerRadius ? "Bottom Right" : "Bottom";

    [ObservableProperty]
    public partial bool ShowIndividualValues { get; set; }

    public double UniformValue
    {
        get => _first == _second && _first == _third && _first == _fourth ? _first : double.NaN;
        set => Update(value, value, value, value);
    }

    public double First
    {
        get => _first;
        set => Update(value, _second, _third, _fourth);
    }

    public double Second
    {
        get => _second;
        set => Update(_first, value, _third, _fourth);
    }

    public double Third
    {
        get => _third;
        set => Update(_first, _second, value, _fourth);
    }

    public double Fourth
    {
        get => _fourth;
        set => Update(_first, _second, _third, value);
    }

    internal FourValueEditorViewModel(
        string title,
        string header,
        double minimum,
        double maximum,
        double first,
        double second,
        double third,
        double fourth,
        Action<double, double, double, double> apply,
        bool isCornerRadius = false)
    {
        Title = title.ToUpperInvariant();
        Header = header;
        Minimum = minimum;
        Maximum = maximum;
        IsCornerRadius = isCornerRadius;
        _first = first;
        _second = second;
        _third = third;
        _fourth = fourth;
        _apply = apply;
        ShowIndividualValues = double.IsNaN(UniformValue);
    }

    public static FourValueEditorViewModel ForSpacing(
        CardSpacingThickness spacing, Action onChanged, string title, double minimum = 0)
    {
        return new(title, "All Sides", minimum, 400, spacing.Left, spacing.Top, spacing.Right, spacing.Bottom,
            (left, top, right, bottom) =>
            {
                spacing.Left = left;
                spacing.Top = top;
                spacing.Right = right;
                spacing.Bottom = bottom;
                onChanged();
            });
    }

    public static FourValueEditorViewModel ForCorners(CardCornerRadius radius, Action onChanged)
    {
        return new("Corner Radius", "All Corners", 0, 100,
            radius.TopLeft, radius.TopRight, radius.BottomLeft, radius.BottomRight,
            (topLeft, topRight, bottomLeft, bottomRight) =>
            {
                radius.TopLeft = topLeft;
                radius.TopRight = topRight;
                radius.BottomLeft = bottomLeft;
                radius.BottomRight = bottomRight;
                onChanged();
            }, isCornerRadius: true);
    }

    private void Update(double first, double second, double third, double fourth)
    {
        if (!double.IsFinite(first) || !double.IsFinite(second) || !double.IsFinite(third) || !double.IsFinite(fourth))
            return;

        bool firstChanged = _first != first;
        bool secondChanged = _second != second;
        bool thirdChanged = _third != third;
        bool fourthChanged = _fourth != fourth;
        if (!firstChanged && !secondChanged && !thirdChanged && !fourthChanged)
            return;

        double previousUniformValue = UniformValue;
        _first = first;
        _second = second;
        _third = third;
        _fourth = fourth;
        _apply(first, second, third, fourth);

        if (firstChanged) OnPropertyChanged(nameof(First));
        if (secondChanged) OnPropertyChanged(nameof(Second));
        if (thirdChanged) OnPropertyChanged(nameof(Third));
        if (fourthChanged) OnPropertyChanged(nameof(Fourth));
        if (!previousUniformValue.Equals(UniformValue)) OnPropertyChanged(nameof(UniformValue));
    }
}
