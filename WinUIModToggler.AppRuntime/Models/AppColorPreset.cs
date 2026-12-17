using System.Text.Json.Serialization;

namespace WinUIModToggler.AppRuntime.Models;

[JsonConverter(typeof(JsonStringEnumConverter<ColorPresetAvailability>))]
public enum ColorPresetAvailability
{
    Both,
    Light,
    Dark
}

public sealed record AppColorPreset(string Id, string Name)
{
    public const string DefaultId = "default";
    public ColorPresetAvailability Availability { get; init; } = ColorPresetAvailability.Both;
    public string? Tint { get; init; }
    public int TintStrength { get; init; } = 20;
    public byte? TintAlpha { get; init; }
    public string? Accent { get; init; }
    public bool? UseSystemAccent { get; init; }
    public string? FillLayer { get; init; }
    public byte? FillLayerAlpha { get; init; }
    public string? OverrideLayer { get; init; }
    public byte? OverrideLayerAlpha { get; init; }

    [JsonIgnore]
    public bool IsSystemAccent => UseSystemAccent ?? Accent is null;

    public bool IsAvailableIn(bool isLight) => Availability == ColorPresetAvailability.Both ||
        Availability == (isLight ? ColorPresetAvailability.Light : ColorPresetAvailability.Dark);
}
