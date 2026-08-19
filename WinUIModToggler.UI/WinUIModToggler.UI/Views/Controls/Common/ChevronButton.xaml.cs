using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace WinUIModToggler.UI.Views.Controls
{
    public enum ChevronDirection
    {
        Left,
        Right,
        Up,
        Down
    }

    public sealed partial class ChevronButton : UserControl
    {
        public ChevronButton()
        {
            InitializeComponent();
            UpdateGlyph();
        }

        public ChevronDirection Direction
        {
            get => (ChevronDirection)GetValue(DirectionProperty);
            set => SetValue(DirectionProperty, value);
        }

        public static readonly DependencyProperty DirectionProperty =
            DependencyProperty.Register(
                nameof(Direction),
                typeof(ChevronDirection),
                typeof(ChevronButton),
                new PropertyMetadata(ChevronDirection.Left, OnDirectionChanged));

        private static void OnDirectionChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((ChevronButton)d).UpdateGlyph();
        }

        private void UpdateGlyph()
        {
            if (Arrow == null) return;

            Arrow.Glyph = Direction switch
            {
                ChevronDirection.Left => "\uEDD9",
                ChevronDirection.Right => "\uEDDA",
                ChevronDirection.Up => "\uEDDB",
                ChevronDirection.Down => "\uEDDC",
                _ => "\uEDD9"
            };
        }
    }
}