namespace WinUIModToggler.AppRuntime.Models;

public static class StarterColorPresets
{
    // The background hues are from the Files v4.3 tint palette.
    public static IReadOnlyList<AppColorPreset> All { get; } = Array.AsReadOnly<AppColorPreset>(
    [
        Create("Yellow Gold",       "FFB900", "A87600", "168C77", "D47C32"),
        Create("Orange Bright",    "F7630C", "C4510E", "16878B", "D49C34"),
        Create("Brick Red",        "D13438", "D04448", "328D79", "C38D38"),
        Create("Mod Red",          "FF4343", "D7474E", "26938F", "D39B3A"),
        Create("Red",              "EA005E", "D43876", "258B77", "CA8640"),
        Create("Rose Bright",      "EA005E", "C34492", "408CA0", "D59147"),
        Create("Blue",             "0078D7", "287ED1", "218E83", "D59237"),
        Create("Iris Pastel",      "8764B8", "8D68BD", "318F8C", "CE8C45"),
        Create("Violet Red Light", "B146C2", "AB56BC", "2A8A81", "D58B43"),
        Create("Cool Blue Bright", "0099BC", "168499", "398F70", "CF8250"),
        Create("Seafoam",          "00B7C3", "12888F", "5487BE", "D28C42"),
        Create("Mint Light",       "00B294", "168662", "438BBD", "CF8744"),
        Create("Gray",             "7A7574", "827571", "388F88", "BF874B"),
        Create("Green",            "107C10", "378332", "4388AA", "CE8B39"),
        Create("Overcast",         "767676", "707C86", "318F83", "C18C4F"),
        Create("Storm",            "4C4A48", "7E758C", "32958C", "CE8E4B"),
        Create("Blue Gray",        "69797E", "567F92", "448D78", "C78B50"),
        Create("Gray Dark",        "4A5459", "638098", "469386", "CD8950"),
        Create("Camouflage",       "7E735F", "887647", "498B83", "C18048")
    ]);

    private static AppColorPreset Create(string name, string tint, string accent, string fill, string replace) =>
        new("starter-" + name.ToLowerInvariant().Replace(' ', '-'), name)
        {
            Tint = tint,
            TintAlpha = 0x32,
            Accent = accent,
            FillLayer = fill,
            OverrideLayer = replace
        };
}
