using System.Text.Json.Serialization;

namespace OsShell;

public sealed class GameItem
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("title")]
    public string Title { get; set; } = "Untitled";

    [JsonPropertyName("platform")]
    public string Platform { get; set; } = "CUSTOM";

    [JsonPropertyName("badge")]
    public string? Badge { get; set; }

    [JsonPropertyName("command")]
    public string Command { get; set; } = "";

    [JsonPropertyName("args")]
    public string Args { get; set; } = "";
}

public sealed class GamesConfig
{
    [JsonPropertyName("activeTheme")]
    public string ActiveTheme { get; set; } = "cyberpunk_ps4";

    [JsonPropertyName("games")]
    public List<GameItem> Games { get; set; } = new();
}

public sealed class ThemeConfig
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = "Default";

    [JsonPropertyName("topBgColor")]
    public string TopBgColor { get; set; } = "#FCEE09";

    [JsonPropertyName("bgColor")]
    public string BgColor { get; set; } = "#121722";

    [JsonPropertyName("panelColor")]
    public string PanelColor { get; set; } = "#181E2C";

    [JsonPropertyName("gridLineColor")]
    public string GridLineColor { get; set; } = "#000000";

    [JsonPropertyName("accentColor")]
    public string AccentColor { get; set; } = "#FCEE09";

    [JsonPropertyName("secondaryAccent")]
    public string SecondaryAccent { get; set; } = "#00F0FF";

    [JsonPropertyName("textColor")]
    public string TextColor { get; set; } = "#F5F7FF";

    [JsonPropertyName("mutedTextColor")]
    public string MutedTextColor { get; set; } = "#9AA4BD";

    [JsonPropertyName("fontPath")]
    public string? FontPath { get; set; }

    [JsonPropertyName("backgroundPath")]
    public string? BackgroundPath { get; set; }

    [JsonPropertyName("musicPath")]
    public string? MusicPath { get; set; }

    [JsonPropertyName("musicVolume")]
    public float MusicVolume { get; set; } = 0.35f;

    [JsonPropertyName("sfxMove")]
    public string? SfxMove { get; set; }

    [JsonPropertyName("sfxSelect")]
    public string? SfxSelect { get; set; }

    [JsonPropertyName("sfxBack")]
    public string? SfxBack { get; set; }
}

public sealed record SystemActionItem(string Id, string Label, string Glyph);

public enum ActiveScreen
{
    Home,
    Themes,
    Wifi,
    Display
}

public sealed record WifiNetworkInfo(string Ssid, int Signal, string Security);