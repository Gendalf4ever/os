using System.Globalization;
using System.Text;
using System.Text.Json;
using Raylib_cs;

namespace OsShell;

public sealed class ThemeManager : IDisposable
{
    private readonly string _baseDir;
    private readonly Dictionary<string, Texture2D> _topIcons = new();

    public ThemeConfig Config { get; private set; } = new();
    public Color TopBgColor { get; private set; }
    public Color BgColor { get; private set; }
    public Color PanelColor { get; private set; }
    public Color GridLineColor { get; private set; }
    public Color AccentColor { get; private set; }
    public Color SecondaryAccent { get; private set; }
    public Color TextColor { get; private set; }
    public Color MutedTextColor { get; private set; }

    public Font? CustomFont { get; private set; }
    public Texture2D? BackgroundTexture { get; private set; }
    public Music? BackgroundMusic { get; private set; }
    public Sound? SfxMove { get; private set; }
    public Sound? SfxSelect { get; private set; }
    public Sound? SfxBack { get; private set; }

    public ThemeManager(string baseDir)
    {
        _baseDir = baseDir;
    }

    public void LoadTheme(string themeName)
    {
        UnloadCurrent();

        string themeDir = Path.Combine(_baseDir, "themes", themeName);
        string jsonPath = Path.Combine(themeDir, "theme.json");

        if (File.Exists(jsonPath))
        {
            string json = File.ReadAllText(jsonPath);
            Config = JsonSerializer.Deserialize<ThemeConfig>(json) ?? new ThemeConfig();
        }
        else
        {
            Config = new ThemeConfig { Name = themeName };
        }

        TopBgColor = ParseHex(Config.TopBgColor, new Color(252, 238, 9, 255));
        BgColor = ParseHex(Config.BgColor, new Color(18, 23, 34, 255));
        PanelColor = ParseHex(Config.PanelColor, new Color(24, 30, 44, 245));
        GridLineColor = ParseHex(Config.GridLineColor, new Color(0, 0, 0, 255));
        AccentColor = ParseHex(Config.AccentColor, new Color(252, 238, 9, 255));
        SecondaryAccent = ParseHex(Config.SecondaryAccent, new Color(0, 240, 255, 255));
        TextColor = ParseHex(Config.TextColor, new Color(245, 247, 255, 255));
        MutedTextColor = ParseHex(Config.MutedTextColor, new Color(154, 164, 189, 255));

        string? fontFile = ResolvePath(themeDir, Config.FontPath) ?? FindSystemCyrillicFont();
        if (fontFile is not null)
        {
            CustomFont = LoadFontWithCyrillic(fontFile, 48);
            if (CustomFont is { } f && f.Texture.Id != 0)
            {
                Raylib.SetTextureFilter(f.Texture, TextureFilter.Bilinear);
            }
        }

        LoadTopIcons(themeDir);

        string? bgFile = ResolvePath(themeDir, Config.BackgroundPath);
        if (bgFile is not null)
        {
            Texture2D texture = Raylib.LoadTexture(bgFile);
            if (texture.Id != 0)
            {
                Raylib.SetTextureFilter(texture, TextureFilter.Bilinear);
                BackgroundTexture = texture;
            }
        }

        string? musicFile = ResolvePath(themeDir, Config.MusicPath);
        if (musicFile is not null)
        {
            Music music = Raylib.LoadMusicStream(musicFile);
            if (music.Stream.Buffer != nint.Zero)
            {
                music.Looping = true;
                Raylib.SetMusicVolume(music, Math.Clamp(Config.MusicVolume, 0f, 1f));
                Raylib.PlayMusicStream(music);
                BackgroundMusic = music;
            }
        }

        SfxMove = LoadOptionalSound(ResolvePath(themeDir, Config.SfxMove));
        SfxSelect = LoadOptionalSound(ResolvePath(themeDir, Config.SfxSelect));
        SfxBack = LoadOptionalSound(ResolvePath(themeDir, Config.SfxBack));
    }

    private static unsafe Font? LoadFontWithCyrillic(string fontPath, int fontSize)
    {
        int[] codepoints = BuildCyrillicCodepoints();
        byte[] utf8Path = Encoding.UTF8.GetBytes(fontPath + '\0');

        fixed (byte* pathPtr = utf8Path)
        fixed (int* cpPtr = codepoints)
        {
            Font font = Raylib.LoadFontEx((sbyte*)pathPtr, fontSize, cpPtr, codepoints.Length);
            return font.Texture.Id != 0 ? font : null;
        }
    }

    public bool TryGetTopIcon(string actionId, out Texture2D texture) =>
        _topIcons.TryGetValue(actionId, out texture);

    public void UpdateAudio()
    {
        if (BackgroundMusic is { } music)
        {
            Raylib.UpdateMusicStream(music);
        }
    }

    public void SetMusicPaused(bool paused)
    {
        if (BackgroundMusic is not { } music) return;
        if (paused)
            Raylib.PauseMusicStream(music);
        else
            Raylib.ResumeMusicStream(music);
    }

    public void PlayMove() => PlayOptionalSound(SfxMove);
    public void PlaySelect() => PlayOptionalSound(SfxSelect);
    public void PlayBack() => PlayOptionalSound(SfxBack);

    private void LoadTopIcons(string themeDir)
    {
        string iconsDir = Path.Combine(themeDir, "icons");
        if (!Directory.Exists(iconsDir)) return;

        foreach (string file in Directory.GetFiles(iconsDir, "*.png"))
        {
            string id = Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
            Texture2D texture = Raylib.LoadTexture(file);
            if (texture.Id != 0)
            {
                Raylib.SetTextureFilter(texture, TextureFilter.Bilinear);
                _topIcons[id] = texture;
            }
        }
    }

    private static int[] BuildCyrillicCodepoints()
    {
        var list = new List<int>(256 + 96);
        for (int cp = 32; cp <= 126; cp++) list.Add(cp);
        for (int cp = 0x0400; cp <= 0x04FF; cp++) list.Add(cp);
        return list.ToArray();
    }

    private static string? FindSystemCyrillicFont()
    {string winFonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        string[] candidates =
        [
            Path.Combine(winFonts, "arial.ttf"),
            Path.Combine(winFonts, "segoeui.ttf"),
            Path.Combine(winFonts, "tahoma.ttf"),
            Path.Combine(winFonts, "DejaVuSans.ttf"),
            "/usr/share/fonts/TTF/DejaVuSans.ttf",
            "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
            "/usr/share/fonts/TTF/NotoSans-Regular.ttf",
            "/usr/share/fonts/truetype/noto/NotoSans-Regular.ttf",
            "/usr/share/fonts/TTF/LiberationSans-Regular.ttf",
            "/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf"
        ];

        foreach (string path in candidates)
        {
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                return path;
        }

        return null;
    }

    private static Sound? LoadOptionalSound(string? path)
    {
        if (path is null) return null;
        Sound sound = Raylib.LoadSound(path);
        return sound.FrameCount > 0 ? sound : null;
    }

    private static void PlayOptionalSound(Sound? sound)
    {
        if (sound is { } s)
        {
            Raylib.PlaySound(s);
        }
    }

    private string? ResolvePath(string themeDir, string? relativeOrPath)
    {
        if (string.IsNullOrWhiteSpace(relativeOrPath)) return null;

        string candidate1 = Path.IsPathRooted(relativeOrPath)
            ? relativeOrPath
            : Path.Combine(themeDir, relativeOrPath);
        if (File.Exists(candidate1)) return candidate1;

        string candidate2 = Path.Combine(_baseDir, relativeOrPath);
        return File.Exists(candidate2) ? candidate2 : null;
    }

    private static Color ParseHex(string? hex, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        string clean = hex.Trim().TrimStart('#');
        if (clean.Length == 6 &&
            byte.TryParse(clean[..2], NumberStyles.HexNumber, null, out byte r) &&
            byte.TryParse(clean[2..4], NumberStyles.HexNumber, null, out byte g) &&
            byte.TryParse(clean[4..6], NumberStyles.HexNumber, null, out byte b))
        {
            return new Color((int)r, (int)g, (int)b, 255);
        }
        return fallback;
    }

    private void UnloadCurrent()
    {
        foreach (Texture2D texture in _topIcons.Values) Raylib.UnloadTexture(texture);
        _topIcons.Clear();

        if (SfxMove is { } s1) { Raylib.UnloadSound(s1); SfxMove = null; }
        if (SfxSelect is { } s2) { Raylib.UnloadSound(s2); SfxSelect = null; }
        if (SfxBack is { } s3) { Raylib.UnloadSound(s3); SfxBack = null; }

        if (BackgroundMusic is { } m) { Raylib.UnloadMusicStream(m); BackgroundMusic = null; }
        if (BackgroundTexture is { } t) { Raylib.UnloadTexture(t); BackgroundTexture = null; }
        if (CustomFont is { } f) { Raylib.UnloadFont(f); CustomFont = null; }
    }

    public void Dispose()
    {
        UnloadCurrent();
    }
    
    public void SetMusicVolume(float volume)
    {
        Config.MusicVolume = Math.Clamp(volume, 0f, 1f);
        if (BackgroundMusic is {} music)
        {
            Raylib.SetMusicVolume(music, Config.MusicVolume);
        }
    }
}