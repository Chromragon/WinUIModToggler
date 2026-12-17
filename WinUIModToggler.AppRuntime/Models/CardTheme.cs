using System.Globalization;
using System.Text.Json.Serialization;

namespace WinUIModToggler.AppRuntime.Models;

public sealed class CardTheme
{
    internal const string LegacyDefaultId = "default";
    public const string DefaultLightId = "builtin-light";
    public const string DefaultDarkId = "builtin-dark";
    public const string SlateDarkId = "builtin-slate-dark";
    public const string InkDarkId = "builtin-ink-dark";

    [JsonIgnore]
    public bool IsBuiltIn =>
        string.Equals(Id, DefaultLightId, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(Id, DefaultDarkId, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(Id, SlateDarkId, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(Id, InkDarkId, StringComparison.OrdinalIgnoreCase);

    public string Id { get; set; } = LegacyDefaultId;
    public string DisplayName { get; set; } = "Default";
    public CardRootElement Root { get; set; } = new();

    [JsonIgnore]
    public string FolderPath { get; set; } = string.Empty;

    [JsonIgnore]
    public Dictionary<string, string> Fonts { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    [JsonIgnore]
    public List<string> AssetFiles { get; set; } = [];
}

public enum CardElementType
{
    Root = 0,
    FlipView = 1,
    PrevButton = 2,
    NextButton = 3,
    ActiveBorder = 4,
    HStack = 5,
    VStack = 6,
    Label = 7,
    Image = 8,
    Icon = 9,
    Placeholder = 10,
    Frame = 11
}

public enum CardStackOrientation
{
    Vertical = 0,
    Horizontal = 1,
    Frame = 2
}

public enum CardHorizontalAlignment
{
    Left,
    Center,
    Right,
    Stretch
}

public enum CardVerticalAlignment
{
    Top,
    Center,
    Bottom,
    Stretch
}

public enum CardBrushType
{
    None,
    SolidColor,
    LinearGradient,
    ThemeResource,
    DiagonalStripes, // Retain the value used by older themes.
    BackdropBlur, // Retain the saved value. Legacy blur renders as transparent.
    Pattern
}

public enum CardStripeDirection
{
    Diagonal,
    Horizontal,
    Vertical,
    DiagonalDown
}

public enum CardVisibilityCondition
{
    AlwaysShow = 0,
    NoFullyVisibleCardPreview = 1, // Preserve the saved value for the fade-aware condition.
    HasCardPreview = 2,
    HasTarget = 3,
    NoTarget = 4,
    HasAuthor = 5,
    NoAuthor = 6,
    HasVersion = 7,
    NoVersion = 8,
    IsEnabled = 9,
    IsDisabled = 10,
    InBrowsePage = 11,
    NotInBrowsePage = 12,
    NoCardPreview = 13,
    InSelectionPage = 14,
    NotInSelectionPage = 15,
    InPresetsPage = 16,
    NotInPresetsPage = 17,
    HasFullyVisibleCardPreview = 18,
    IsPrimaryNamespace = 19,
    IsNotPrimaryNamespace = 20,
    PreviewNotReady = 21,
    PreviewAbsentOrVisible = 22
}

public enum CardThemeBrushKey
{
    None,
    CardBackgroundDefault,
    CardBackgroundSecondary,
    LayerFillDefault,
    CardStrokeDefault,
    DividerStrokeDefault,
    TextPrimary,
    TextSecondary,
    TextDisabled,
    AccentFillDefault,
    SolidBackgroundBase
}

public enum CardGridItemsJustification
{
    Start = 0,
    Center = 1,
    End = 2,
    SpaceAround = 3,
    SpaceBetween = 4,
    SpaceEvenly = 5
}

public enum CardLabelBindingSource
{
    LiteralText,
    ModName,
    ModNameTruncated,
    TargetDisplayName,
    Author,
    Namespace,
    Version
}

[JsonConverter(typeof(JsonStringEnumConverter<CardTextLineBounds>))]
public enum CardTextLineBounds
{
    Full = 0,
    TrimToCapHeight = 1,
    TrimToBaseline = 2,
    Tight = 3
}

public sealed class CardSpacingThickness
{
    public double Left { get; set; }
    public double Top { get; set; }
    public double Right { get; set; }
    public double Bottom { get; set; }

    public CardSpacingThickness()
    {
    }

    public CardSpacingThickness(double uniform)
    {
        Left = Top = Right = Bottom = uniform;
    }

    public CardSpacingThickness(double left, double top, double right, double bottom)
    {
        Left = left;
        Top = top;
        Right = right;
        Bottom = bottom;
    }

    public CardSpacingThickness Clone() => new(Left, Top, Right, Bottom);
}

public sealed class CardCornerRadius
{
    public double TopLeft { get; set; }
    public double TopRight { get; set; }
    public double BottomRight { get; set; }
    public double BottomLeft { get; set; }

    public CardCornerRadius()
    {
    }

    public CardCornerRadius(double uniform)
    {
        TopLeft = TopRight = BottomRight = BottomLeft = uniform;
    }

    public CardCornerRadius(double topLeft, double topRight, double bottomRight, double bottomLeft)
    {
        TopLeft = topLeft;
        TopRight = topRight;
        BottomRight = bottomRight;
        BottomLeft = bottomLeft;
    }

    [JsonIgnore]
    public double UniformValue
    {
        get => TopLeft;
        set => TopLeft = TopRight = BottomRight = BottomLeft = value;
    }

    public CardCornerRadius Clone() => new(TopLeft, TopRight, BottomRight, BottomLeft);
}

public static class CardColorHelper
{
    public static string NormalizeHex(string? hex, string defaultHex = "#FFFFFF")
    {
        if (string.IsNullOrWhiteSpace(hex))
            return defaultHex;

        string s = hex.Trim().ToUpperInvariant();
        if (!s.StartsWith('#'))
            s = "#" + s;

        // Convert legacy 8-digit ARGB "#AARRGGBB" to standard 6-digit RGB "#RRGGBB"
        if (s.Length == 9)
        {
            s = "#" + s[3..];
        }

        return s;
    }
}

public sealed class CardGradientStop
{
    private string _colorHex = "#FFFFFF";

    public string ColorHex
    {
        get => _colorHex;
        set => _colorHex = CardColorHelper.NormalizeHex(value, "#FFFFFF");
    }

    public double Offset { get; set; } = 0.0;
    public double Opacity { get; set; } = 1.0;

    public CardGradientStop()
    {
    }

    public CardGradientStop(string colorHex, double offset)
    {
        ColorHex = colorHex;
        Offset = offset;
    }

    public CardGradientStop Clone() => new(ColorHex, Offset) { Opacity = Opacity };
}

public sealed class CardBrushDefinition
{
    public const double MaxBlurAmount = 250;
    private const double DefaultBlurAmount = 5;
    private double _blurAmount = DefaultBlurAmount;

    public CardBrushType Type { get; set; } = CardBrushType.None;

    private string _solidColorHex = "#FFFFFF";
    public string SolidColorHex
    {
        get => _solidColorHex;
        set => _solidColorHex = CardColorHelper.NormalizeHex(value, "#FFFFFF");
    }

    public CardThemeBrushKey ThemeKey { get; set; } = CardThemeBrushKey.CardBackgroundDefault;
    public double StartX { get; set; } = 0.0;
    public double StartY { get; set; } = 0.5;
    public double EndX { get; set; } = 1.0;
    public double EndY { get; set; } = 0.5;
    public double Opacity { get; set; } = 1.0;
    public List<CardGradientStop> GradientStops { get; set; } = [];

    private string _patternBgHex = "#1B1B1B";
    public string PatternBackgroundColorHex
    {
        get => _patternBgHex;
        set => _patternBgHex = CardColorHelper.NormalizeHex(value, "#1B1B1B");
    }

    private string _patternStripeHex = "#222222";
    public string PatternStripeColorHex
    {
        get => _patternStripeHex;
        set => _patternStripeHex = CardColorHelper.NormalizeHex(value, "#222222");
    }

    // Themes saved before per-color opacity use the brush opacity for both colors.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? PatternBackgroundOpacity { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? PatternStripeOpacity { get; set; }

    [JsonIgnore]
    public double EffectivePatternBackgroundOpacity => Math.Clamp(PatternBackgroundOpacity ?? Opacity, 0.0, 1.0);

    [JsonIgnore]
    public double EffectivePatternStripeOpacity => Math.Clamp(PatternStripeOpacity ?? Opacity, 0.0, 1.0);

    public double PatternStripeSpacing { get; set; } = 7.0;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public CardStripeDirection PatternStripeDirection { get; set; }

    public double BlurAmount
    {
        get => _blurAmount;
        set => _blurAmount = double.IsFinite(value) ? Math.Clamp(value, 0, MaxBlurAmount) : DefaultBlurAmount;
    }

    public static CardBrushDefinition CreateNone() => new() { Type = CardBrushType.None };

    public static CardBrushDefinition CreateSolid(string hex, double opacity = 1.0) => new()
    {
        Type = CardBrushType.SolidColor,
        SolidColorHex = hex,
        Opacity = opacity
    };

    public static CardBrushDefinition CreateTheme(CardThemeBrushKey key, double opacity = 1.0) => new()
    {
        Type = CardBrushType.ThemeResource,
        ThemeKey = key,
        Opacity = opacity
    };

    public static CardBrushDefinition CreateDiagonalStripes(
        string backgroundHex = "#1B1B1B",
        string stripeHex = "#222222",
        double spacing = 7.0,
        double opacity = 1.0) => new()
    {
        Type = CardBrushType.DiagonalStripes,
        PatternBackgroundColorHex = backgroundHex,
        PatternStripeColorHex = stripeHex,
        PatternStripeSpacing = spacing,
        Opacity = opacity
    };

    public static CardBrushDefinition CreateLinearGradient(
        string startColorHex,
        string endColorHex,
        double opacity = 1.0,
        double startX = 0.0,
        double startY = 0.5,
        double endX = 1.0,
        double endY = 0.5) => new()
    {
        Type = CardBrushType.LinearGradient,
        Opacity = opacity,
        StartX = startX,
        StartY = startY,
        EndX = endX,
        EndY = endY,
        GradientStops =
        [
            new CardGradientStop(startColorHex, 0.0),
            new CardGradientStop(endColorHex, 1.0)
        ]
    };

    public CardBrushDefinition Clone() => new()
    {
        Type = Type,
        SolidColorHex = SolidColorHex,
        ThemeKey = ThemeKey,
        StartX = StartX,
        StartY = StartY,
        EndX = EndX,
        EndY = EndY,
        Opacity = Opacity,
        GradientStops = GradientStops.Select(s => s.Clone()).ToList(),
        PatternBackgroundColorHex = PatternBackgroundColorHex,
        PatternStripeColorHex = PatternStripeColorHex,
        PatternBackgroundOpacity = PatternBackgroundOpacity,
        PatternStripeOpacity = PatternStripeOpacity,
        PatternStripeSpacing = PatternStripeSpacing,
        PatternStripeDirection = PatternStripeDirection,
        BlurAmount = BlurAmount
    };
}

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
[JsonDerivedType(typeof(CardRootElement), typeDiscriminator: "root")]
[JsonDerivedType(typeof(CardSystemElement), typeDiscriminator: "system")]
[JsonDerivedType(typeof(CardStackElement), typeDiscriminator: "stack")]
[JsonDerivedType(typeof(CardLabelElement), typeDiscriminator: "label")]
[JsonDerivedType(typeof(CardImageElement), typeDiscriminator: "image")]
[JsonDerivedType(typeof(CardIconElement), typeDiscriminator: "icon")]
public abstract class CardElementDefinition
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string DisplayName { get; set; } = string.Empty;
    public CardElementType ElementType { get; set; }
    public bool IsSystemElement { get; set; }
    public bool CanHaveChildren { get; set; }
    public bool IsVisible { get; set; } = true;
    private List<CardVisibilityCondition>? _visibilityConditions;
    private CardVisibilityCondition _legacyVisibilityCondition;

    public List<CardVisibilityCondition> VisibilityConditions
    {
        get => _visibilityConditions ??= _legacyVisibilityCondition == CardVisibilityCondition.AlwaysShow
            ? []
            : [_legacyVisibilityCondition];
        set => _visibilityConditions = value;
    }

    [JsonPropertyName("visibilityCondition")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public CardVisibilityCondition LegacyVisibilityCondition
    {
        get => CardVisibilityCondition.AlwaysShow;
        set => _legacyVisibilityCondition = value;
    }

    public double? Width { get; set; }
    public double? Height { get; set; }
    public CardSpacingThickness Margin { get; set; } = new();
    public CardHorizontalAlignment HorizontalAlignment { get; set; } = CardHorizontalAlignment.Stretch;
    public CardVerticalAlignment VerticalAlignment { get; set; } = CardVerticalAlignment.Stretch;
    public double Opacity { get; set; } = 1.0;
    public List<CardElementDefinition> Children { get; set; } = [];

    protected void CopyBaseTo(CardElementDefinition target, bool generateNewIds)
    {
        target.Id = generateNewIds ? Guid.NewGuid().ToString("N") : Id;
        target.DisplayName = generateNewIds ? $"{DisplayName} Copy" : DisplayName;
        target.ElementType = ElementType;
        target.IsSystemElement = IsSystemElement;
        target.CanHaveChildren = CanHaveChildren;
        target.IsVisible = IsVisible;
        target.VisibilityConditions = [.. VisibilityConditions];
        target.Width = Width;
        target.Height = Height;
        target.Margin = Margin.Clone();
        target.HorizontalAlignment = HorizontalAlignment;
        target.VerticalAlignment = VerticalAlignment;
        target.Opacity = Opacity;
        target.Children = Children.Select(c => c.DeepClone(generateNewIds)).ToList();
    }

    public abstract CardElementDefinition DeepClone(bool generateNewIds = true);
}

public interface ICardStrokeElement
{
    CardCornerRadius CornerRadius { get; }
    CardBrushDefinition BorderBrush { get; }
    double BorderThickness { get; set; }
    CardSpacingThickness? BorderSides { get; set; }
}

public interface ICardShadowElement
{
    bool ShadowEnabled { get; set; }
    string ShadowTranslation { get; set; }
}

public sealed class CardRootElement : CardElementDefinition, ICardShadowElement, ICardStrokeElement
{
    public CardHorizontalAlignment ContentHorizontalAlignment { get; set; } = CardHorizontalAlignment.Stretch;
    public CardVerticalAlignment ContentVerticalAlignment { get; set; } = CardVerticalAlignment.Stretch;
    public CardSpacingThickness Padding { get; set; } = new();
    public CardBrushDefinition Background { get; set; } = CardBrushDefinition.CreateTheme(CardThemeBrushKey.CardBackgroundDefault);
    public CardCornerRadius CornerRadius { get; set; } = new(10);
    public double BorderThickness { get; set; } = 2.0;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CardSpacingThickness? BorderSides { get; set; }
    public CardBrushDefinition BorderBrush { get; set; } = CardBrushDefinition.CreateSolid("#525C75");
    public bool ShadowEnabled { get; set; } = false;
    public string ShadowTranslation { get; set; } = "0, 0, 16";
    public CardSpacingThickness GridMargin { get; set; } = new(16);
    public double GridColumnSpacing { get; set; } = 16.0;
    public double GridRowSpacing { get; set; } = 16.0;
    public CardGridItemsJustification GridItemsJustification { get; set; } = CardGridItemsJustification.Center;

    public CardRootElement()
    {
        ElementType = CardElementType.Root;
        DisplayName = "Card (Root)";
        IsSystemElement = true;
        CanHaveChildren = true;
        Width = 250;
        Height = 400;
    }

    public override CardElementDefinition DeepClone(bool generateNewIds = true)
    {
        var copy = new CardRootElement
        {
            ContentHorizontalAlignment = ContentHorizontalAlignment,
            ContentVerticalAlignment = ContentVerticalAlignment,
            Padding = Padding.Clone(),
            Background = Background.Clone(),
            CornerRadius = CornerRadius.Clone(),
            BorderThickness = BorderThickness,
            BorderSides = BorderSides?.Clone(),
            BorderBrush = BorderBrush.Clone(),
            ShadowEnabled = ShadowEnabled,
            ShadowTranslation = ShadowTranslation,
            GridMargin = GridMargin.Clone(),
            GridColumnSpacing = GridColumnSpacing,
            GridRowSpacing = GridRowSpacing,
            GridItemsJustification = GridItemsJustification
        };
        CopyBaseTo(copy, generateNewIds);
        return copy;
    }
}

public enum ActiveBorderStyle { Breathing, Static }

public sealed class ActiveBorderSettings
{
    public ActiveBorderStyle Style { get; set; }
    public string StartColorHex { get; set; } = "#F9DA00";
    public string EndColorHex { get; set; } = "#8FBB00";
    public double DurationMilliseconds { get; set; } = 1500;
    public CardBrushDefinition Fill { get; set; } = CardBrushDefinition.CreateSolid("#F9DA00");

    public ActiveBorderSettings Clone() => new()
    {
        Style = Style,
        StartColorHex = StartColorHex,
        EndColorHex = EndColorHex,
        DurationMilliseconds = DurationMilliseconds,
        Fill = Fill.Clone()
    };
}

public sealed class CardSystemElement : CardElementDefinition
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ActiveBorderSettings? ActiveBorder { get; set; }

    public double StrokeThickness { get; set; } = 3.0;
    public double CornerRadius { get; set; } = 10.0;
    public string Glyph { get; set; } = string.Empty;
    public double FontSize { get; set; } = 8.0;

    public CardSystemElement()
    {
        IsSystemElement = true;
        CanHaveChildren = false;
    }

    public CardSystemElement(CardElementType systemType, string displayName)
    {
        ElementType = systemType;
        DisplayName = displayName;
        IsSystemElement = true;
        CanHaveChildren = false;

        if (systemType == CardElementType.PrevButton)
        {
            HorizontalAlignment = CardHorizontalAlignment.Left;
            VerticalAlignment = CardVerticalAlignment.Center;
            Margin = new CardSpacingThickness(4, 0, 0, 0);
            Glyph = "\uEDD9";
            FontSize = 8.0;
        }
        else if (systemType == CardElementType.NextButton)
        {
            HorizontalAlignment = CardHorizontalAlignment.Right;
            VerticalAlignment = CardVerticalAlignment.Center;
            Margin = new CardSpacingThickness(0, 0, 4, 0);
            Glyph = "\uEDDA";
            FontSize = 8.0;
        }
        else if (systemType == CardElementType.ActiveBorder)
        {
            StrokeThickness = 3.0;
            CornerRadius = 10.0;
        }
    }

    public override CardElementDefinition DeepClone(bool generateNewIds = true)
    {
        var copy = new CardSystemElement
        {
            ActiveBorder = ActiveBorder?.Clone(),
            StrokeThickness = StrokeThickness,
            CornerRadius = CornerRadius,
            Glyph = Glyph,
            FontSize = FontSize
        };
        CopyBaseTo(copy, generateNewIds);
        return copy;
    }
}

public sealed class CardStackElement : CardElementDefinition, ICardShadowElement, ICardStrokeElement
{
    private CardStackOrientation _orientation = CardStackOrientation.Vertical;

    public CardStackOrientation Orientation
    {
        get => _orientation;
        set
        {
            _orientation = value;
            ElementType = value switch
            {
                CardStackOrientation.Horizontal => CardElementType.HStack,
                CardStackOrientation.Frame => CardElementType.Frame,
                _ => CardElementType.VStack
            };
        }
    }

    public double Spacing { get; set; } = 4.0;
    public CardHorizontalAlignment ContentHorizontalAlignment { get; set; } = CardHorizontalAlignment.Stretch;
    public CardVerticalAlignment ContentVerticalAlignment { get; set; } = CardVerticalAlignment.Stretch;
    public CardSpacingThickness Padding { get; set; } = new();
    public CardBrushDefinition Background { get; set; } = CardBrushDefinition.CreateNone();
    public CardCornerRadius CornerRadius { get; set; } = new(0);
    public double BorderThickness { get; set; } = 0.0;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CardSpacingThickness? BorderSides { get; set; }
    public CardBrushDefinition BorderBrush { get; set; } = CardBrushDefinition.CreateNone();
    public bool ScaleToFit { get; set; } = false;
    public bool ShadowEnabled { get; set; } = false;
    public string ShadowTranslation { get; set; } = "0, 0, 16";

    public CardStackElement()
    {
        ElementType = CardElementType.VStack;
        DisplayName = "Vertical Stack";
        CanHaveChildren = true;
        IsSystemElement = false;
    }

    public CardStackElement(CardStackOrientation orientation, string? displayName = null)
    {
        Orientation = orientation;
        DisplayName = displayName ?? (orientation switch
        {
            CardStackOrientation.Horizontal => "Horizontal Stack",
            CardStackOrientation.Frame => "Frame",
            _ => "Vertical Stack"
        });
        CanHaveChildren = true;
        IsSystemElement = false;
    }

    public override CardElementDefinition DeepClone(bool generateNewIds = true)
    {
        var copy = new CardStackElement
        {
            Orientation = Orientation,
            Spacing = Spacing,
            ContentHorizontalAlignment = ContentHorizontalAlignment,
            ContentVerticalAlignment = ContentVerticalAlignment,
            Padding = Padding.Clone(),
            Background = Background.Clone(),
            CornerRadius = CornerRadius.Clone(),
            BorderThickness = BorderThickness,
            BorderSides = BorderSides?.Clone(),
            BorderBrush = BorderBrush.Clone(),
            ScaleToFit = ScaleToFit,
            ShadowEnabled = ShadowEnabled,
            ShadowTranslation = ShadowTranslation
        };
        CopyBaseTo(copy, generateNewIds);
        return copy;
    }
}

public enum CardLabelFontWeight : ushort
{
    Light = 300,
    Regular = 400,
    Medium = 500,
    Semibold = 600,
    Bold = 700,
    Black = 900
}

public enum CardLabelTruncation
{
    None,
    FitWidth,
    CharacterLimit
}

public sealed class CardLabelElement : CardElementDefinition
{
    public CardLabelBindingSource BindingSource { get; set; } = CardLabelBindingSource.ModName;
    public string LiteralText { get; set; } = "Sample Text";
    public string FontFamily { get; set; } = "Segoe UI";
    public double FontSize { get; set; } = 14.0;
    public CardBrushDefinition Foreground { get; set; } = CardBrushDefinition.CreateSolid("#FFFFFF");
    public bool IsBold { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CardLabelFontWeight? FontWeight { get; set; }

    [JsonIgnore]
    public CardLabelFontWeight EffectiveFontWeight =>
        FontWeight ?? (IsBold ? CardLabelFontWeight.Bold : CardLabelFontWeight.Regular);

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CardLabelTruncation? Truncation { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int MaxCharacters { get; set; }

    public const int DefaultMaxCharacters = 32;

    [JsonIgnore]
    public CardLabelTruncation EffectiveTruncation =>
        Truncation ?? (EnableCharacterEllipsis ? CardLabelTruncation.FitWidth : CardLabelTruncation.None);

    [JsonIgnore]
    public int EffectiveMaxCharacters => MaxCharacters > 0 ? MaxCharacters : DefaultMaxCharacters;

    public bool IsItalic { get; set; }
    public bool EnableCharacterEllipsis { get; set; } = true;
    public CardTextLineBounds TextLineBounds { get; set; } = CardTextLineBounds.Tight;

    public CardLabelElement()
    {
        ElementType = CardElementType.Label;
        DisplayName = "Text Label";
        CanHaveChildren = false;
        IsSystemElement = false;
        HorizontalAlignment = CardHorizontalAlignment.Left;
        VerticalAlignment = CardVerticalAlignment.Center;
    }

    public string ApplyCharacterLimit(string text)
    {
        if (EffectiveTruncation != CardLabelTruncation.CharacterLimit || text.Length <= EffectiveMaxCharacters)
            return text;

        int[] characterStarts = StringInfo.ParseCombiningCharacters(text);
        return characterStarts.Length > EffectiveMaxCharacters
            ? text[..characterStarts[EffectiveMaxCharacters - 1]] + "…"
            : text;
    }

    public override CardElementDefinition DeepClone(bool generateNewIds = true)
    {
        var copy = new CardLabelElement
        {
            BindingSource = BindingSource,
            LiteralText = LiteralText,
            FontFamily = FontFamily,
            FontSize = FontSize,
            Foreground = Foreground.Clone(),
            IsBold = IsBold,
            FontWeight = FontWeight,
            Truncation = Truncation,
            MaxCharacters = MaxCharacters,
            IsItalic = IsItalic,
            EnableCharacterEllipsis = EnableCharacterEllipsis,
            TextLineBounds = TextLineBounds
        };
        CopyBaseTo(copy, generateNewIds);
        return copy;
    }
}

public sealed class CardImageElement : CardElementDefinition
{
    public string? AssetFileName { get; set; }
    public string Stretch { get; set; } = "UniformToFill";
    public CardCornerRadius CornerRadius { get; set; } = new(0);

    public CardImageElement()
    {
        ElementType = CardElementType.Image;
        DisplayName = "Image";
        CanHaveChildren = false;
        IsSystemElement = false;
    }

    public override CardElementDefinition DeepClone(bool generateNewIds = true)
    {
        var copy = new CardImageElement
        {
            AssetFileName = AssetFileName,
            Stretch = Stretch,
            CornerRadius = CornerRadius.Clone()
        };
        CopyBaseTo(copy, generateNewIds);
        return copy;
    }
}

public sealed class CardIconElement : CardElementDefinition
{
    public string Glyph { get; set; } = "\uE713";
    public double FontSize { get; set; } = 16.0;
    public CardBrushDefinition Foreground { get; set; } = CardBrushDefinition.CreateSolid("#FFFFFF");

    public CardIconElement()
    {
        ElementType = CardElementType.Icon;
        DisplayName = "Icon";
        CanHaveChildren = false;
        IsSystemElement = false;
        HorizontalAlignment = CardHorizontalAlignment.Center;
        VerticalAlignment = CardVerticalAlignment.Center;
    }

    public override CardElementDefinition DeepClone(bool generateNewIds = true)
    {
        var copy = new CardIconElement
        {
            Glyph = Glyph,
            FontSize = FontSize,
            Foreground = Foreground.Clone()
        };
        CopyBaseTo(copy, generateNewIds);
        return copy;
    }
}
