namespace WinUIModToggler.AppRuntime.Models;

public sealed record CharacterTargetInfo(
    CharacterDefinition Character,
    OutfitVariantDefinition OutfitVariant);

public sealed record CharacterResolvedMod(
    Mod Mod,
    CharacterTargetInfo TargetInfo);
