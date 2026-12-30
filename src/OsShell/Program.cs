using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using Raylib_cs;

namespace OsShell;

internal static class Program
{
    private const int ScreenWidth = 1280;
    private const int ScreenHeight = 720;

    private static readonly Dictionary<string, Texture2D> _icons = new();
    private static readonly List<SystemActionItem> _topItems =
    [
        new("wifi", "Wi-Fi", "NET"),
        new("screen", "Экран", "DSP"),
        new("themes", "Темы", "THM"),
        new("settings", "Настройки", "CFG"),
        new("power", "Питание", "PWR")
    ];

    public static void Main()
    {
        string baseDir = AppContext.BaseDirectory;
        GamesConfig config = LoadGamesConfig(baseDir);

        Raylib.SetConfigFlags(ConfigFlags.ResizableWindow | ConfigFlags.VSyncHint);
        Raylib.InitWindow(ScreenWidth, ScreenHeight, "");
        Raylib.InitAudioDevice();
        Raylib.SetTargetFPS(60);

        using var theme = new ThemeManager(baseDir);
        theme.LoadTheme(config.ActiveTheme);

        LoadGameIcons(baseDir, config.Games);

        var settingsScreen = new SettingsScreen(baseDir);
        bool inSettings = false;

        bool focusTopRow = false;
        int topIndex = 0;
        int gameIndex = 0;
        float gameScrollX = 0f;
        string statusMessage = "Вверх/Вниз: ряд | Влево/Вправо: выбор | Enter: открыть/запуск | T: тема";

        while (!Raylib.WindowShouldClose())
        {
            theme.UpdateAudio();

            if (inSettings)
            {
                settingsScreen.Update(theme, config, _ => { }, out bool closeSettings);
                statusMessage = settingsScreen.LastStatus;
                if (closeSettings)
                {
                    inSettings = false;
                    statusMessage = "To Main Menu";
                }
            }
            else
            {
                int gameCount = config.Games.Count;
                if (gameIndex >= gameCount && gameCount > 0) gameIndex = 0;

                bool up = Raylib.IsKeyPressed(KeyboardKey.Up) ||
                          Raylib.IsGamepadButtonPressed(0, GamepadButton.LeftFaceUp);
                bool down = Raylib.IsKeyPressed(KeyboardKey.Down) ||
                            Raylib.IsGamepadButtonPressed(0, GamepadButton.LeftFaceDown);
                bool left = Raylib.IsKeyPressed(KeyboardKey.Left) ||
                            Raylib.IsGamepadButtonPressed(0, GamepadButton.LeftFaceLeft);
                bool right = Raylib.IsKeyPressed(KeyboardKey.Right) ||
                             Raylib.IsGamepadButtonPressed(0, GamepadButton.LeftFaceRight);
                bool confirm = Raylib.IsKeyPressed(KeyboardKey.Enter) ||
                               Raylib.IsGamepadButtonPressed(0, GamepadButton.RightFaceDown);

                if (up && !focusTopRow)
                {
                    focusTopRow = true;
                    theme.PlayMove();
                }
                else if (down && focusTopRow)
                {
                    focusTopRow = false;
                    theme.PlayMove();
                }

                if (focusTopRow)
                {
                    if (left)
                    {
                        topIndex = (topIndex - 1 + _topItems.Count) % _topItems.Count;
                        theme.PlayMove();
                    }
                    else if (right)
                    {
                        topIndex = (topIndex + 1) % _topItems.Count;
                        theme.PlayMove();
                    }

                    if (confirm)
                    {
                        SystemActionItem action = _topItems[topIndex];
                        if (action.Id == "wifi")
                        {
                            theme.PlaySelect();
                            settingsScreen.Open(config, SettingsTab.Wifi);
                            inSettings = true;
                        }
                        else if (action.Id == "themes")
                        {
                            theme.PlaySelect();
                            settingsScreen.Open(config, SettingsTab.Themes);
                            inSettings = true;
                        }
                        else if (action.Id == "screen" || action.Id == "settings")
                        {
                            theme.PlaySelect();
                            settingsScreen.Open(config, SettingsTab.General);
                            inSettings = true;
                        }
                        else if (action.Id == "power")
                        {
                            theme.PlaySelect();
                            statusMessage = "Питание";
                        }
                    }
                }
                else if (gameCount > 0)
                {
                    if (left)
                    {
                        gameIndex = (gameIndex - 1 + gameCount) % gameCount;
                        theme.PlayMove();
                    }
                    else if (right)
                    {
                        gameIndex = (gameIndex + 1) % gameCount;
                        theme.PlayMove();
                    }

                    if (confirm)
                    {
                        theme.PlaySelect();
                        statusMessage = LaunchGame(config.Games[gameIndex], theme);
                    }
                }

                if (Raylib.IsKeyPressed(KeyboardKey.T))
                {
                    theme.PlayBack();
                    string nextTheme = string.Equals(theme.Config.Name, "Cyberpunk PS4", StringComparison.OrdinalIgnoreCase)
                        ? "classic_dark"
                        : "cyberpunk_ps4";
                    theme.LoadTheme(nextTheme);
                    config.ActiveTheme = nextTheme;
                    statusMessage = $"Тема переключена: {theme.Config.Name}";
                }
            }

            int w = Raylib.GetScreenWidth();
            int h = Raylib.GetScreenHeight();
            int splitY = (int)(h * 0.44f);

            float targetScroll = gameIndex * 188f;
            gameScrollX += (targetScroll - gameScrollX) * Math.Min(1f, Raylib.GetFrameTime() * 14f);

            Raylib.BeginDrawing();

            DrawProceduralCyberpunkBackground(theme, w, h, splitY, gameScrollX);

            DrawUiText(theme, $"SYS // {theme.Config.Name.ToUpper()}", 28, 16, 18,
                new Color((int)theme.GridLineColor.R, (int)theme.GridLineColor.G, (int)theme.GridLineColor.B, 185));
            DrawUiText(theme, DateTime.Now.ToString("HH:mm"), w - 95, 16, 20,
                new Color((int)theme.GridLineColor.R, (int)theme.GridLineColor.G, (int)theme.GridLineColor.B, 210));

            if (inSettings)
            {
                settingsScreen.Draw(theme, config, w, h,
                    (txt, x, y, sz, col) => DrawUiText(theme, txt, x, y, sz, col));
            }
            else
            {
                int topRowY = splitY - (focusTopRow ? 92 : 76);
                DrawTopSystemRow(theme, topRowY, topIndex, focusTopRow);

                int stripY = splitY + 18;
                DrawGamesStrip(theme, config.Games, gameIndex, gameScrollX, focusTopRow, w, stripY);

                if (!focusTopRow && config.Games.Count > 0)
                {
                    GameItem active = config.Games[gameIndex];
                    int infoY = stripY + 196;
                    if (infoY + 56 < h - 38)
                    {
                        DrawUiText(theme, active.Title, 64, infoY, 30, theme.TextColor);
                        DrawUiText(theme, $"[{active.Platform}] {active.Command} {active.Args}".Trim(),
                            64, infoY + 36, 18, theme.MutedTextColor);
                    }
                }
            }

            Raylib.DrawRectangle(0, h - 36, w, 36, theme.PanelColor);
            Raylib.DrawLine(0, h - 36, w, h - 36, theme.SecondaryAccent);
            DrawUiText(theme, statusMessage, 24, h - 27, 17, theme.TextColor);

            Raylib.EndDrawing();
        }

        foreach (Texture2D texture in _icons.Values) Raylib.UnloadTexture(texture);
        _icons.Clear();

        Raylib.CloseAudioDevice();
        Raylib.CloseWindow();
    }

    private static void DrawProceduralCyberpunkBackground(
        ThemeManager theme, int w, int h, int splitY, float scrollX)
    {
        Color topLight = theme.TopBgColor;
        Color topDark = new(
            Math.Max(0, topLight.R - 32),
            Math.Max(0, topLight.G - 38),
            (int)topLight.B,
            255);

        Raylib.DrawRectangleGradientV(0, 0, w, splitY, topLight, topDark);

        Color gridAlpha = new((int)theme.GridLineColor.R, (int)theme.GridLineColor.G, (int)theme.GridLineColor.B, 18);
        int step = 48;
        int offsetX = -((int)(scrollX * 0.25f) % step);
        for (int x = offsetX; x < w; x += step)
        {
            Raylib.DrawLine(x, 0, x, splitY, gridAlpha);
        }
        for (int y = 0; y < splitY; y += step)
        {
            Raylib.DrawLine(0, y, w, y, gridAlpha);
        }

        Raylib.DrawTriangle(
            new Vector2(0, splitY),
            new Vector2(140, splitY),
            new Vector2(96, splitY - 24),
            theme.PanelColor);

        Raylib.DrawRectangle(0, splitY, w, h - splitY, theme.BgColor);
        Raylib.DrawLine(0, splitY, w, splitY, theme.SecondaryAccent);
    }

    private static void DrawTopSystemRow(
        ThemeManager theme, int rowY, int selectedIndex, bool isFocused)
    {
        int iconSize = 54;
        int gap = 26;
        int startX = 64;

        for (int i = 0; i < _topItems.Count; i++)
        {
            SystemActionItem item = _topItems[i];
            bool selected = isFocused && i == selectedIndex;
            int x = startX + i * (iconSize + gap);
            int y = selected ? rowY - 6 : rowY;

            Color boxFill = selected ? theme.PanelColor : new Color(16, 21, 32, 210);
            Color stroke = selected ? theme.SecondaryAccent : new Color(
                (int)theme.SecondaryAccent.R, (int)theme.SecondaryAccent.G, (int)theme.SecondaryAccent.B, 130);

            Raylib.DrawRectangle(x, y, iconSize, iconSize, boxFill);
            Raylib.DrawRectangleLinesEx(new Rectangle(x, y, iconSize, iconSize), selected ? 2.5f : 1.5f, stroke);

            if (selected)
            {
                Vector2 center = new(x + iconSize / 2f, y + iconSize / 2f);
                Raylib.DrawPolyLines(center, 6, iconSize * 0.64f, 30f, theme.SecondaryAccent);
            }

            if (theme.TryGetTopIcon(item.Id, out Texture2D customIcon))
            {
                Color tint = selected ? theme.SecondaryAccent : theme.TextColor;
                DrawFitTexture(customIcon, x + 6, y + 6, iconSize - 12, iconSize - 12, tint);
            }
            else
            {
                DrawUiText(theme, item.Glyph, x + 9, y + 17, 16, selected ? theme.SecondaryAccent : theme.TextColor);
            }

            if (selected)
            {
                DrawUiText(theme, item.Label, x - 4, y + iconSize + 12, 18, theme.TextColor);
            }
        }
    }

    private static void DrawGamesStrip(
        ThemeManager theme, List<GameItem> games, int selectedIndex, float scrollX,
        bool focusTopRow, int w, int stripY)
    {
        if (games.Count == 0)
        {
            DrawUiText(theme, "Список игр пуст", 64, stripY + 30, 22, theme.MutedTextColor);
            return;
        }

        float baseSize = 164f;
        float stepX = 188f;
        float startX = 64f - scrollX;

        for (int i = 0; i < games.Count; i++)
        {
            GameItem game = games[i];
            bool selected = !focusTopRow && i == selectedIndex;
            float size = selected ? baseSize + 14f : baseSize;
            float x = startX + i * stepX;
            float y = selected ? stripY - 7f : stripY;

            if (x + size < -40 || x > w + 40) continue;
            Raylib.DrawRectangle((int)x, (int)y, (int)size, (int)size, theme.PanelColor);
            bool hasBadge = !string.IsNullOrWhiteSpace(game.Badge);
            int badgeH = hasBadge ? 22 : 0;

            if (_icons.TryGetValue(game.Id, out Texture2D icon))
            {
                DrawFitTexture(icon, x + 4, y + 4 + badgeH, size - 8, size - 8 - badgeH, Color.White);
            }
            else
            {
                int textTop = (int)y + 12 + badgeH;
                DrawUiText(theme, game.Platform, (int)x + 12, textTop, 16, theme.SecondaryAccent);
                DrawUiText(theme, game.Title, (int)x + 12, textTop + 26, 20, theme.TextColor);
            }

            if (hasBadge)
            {
                Raylib.DrawRectangle((int)x, (int)y, (int)size, badgeH, theme.AccentColor);
                DrawUiText(theme, game.Badge!.ToUpper(), (int)x + 8, (int)y + 4, 14, theme.GridLineColor);
            }

            Color borderColor = selected ? theme.AccentColor : new Color(255, 255, 255, 55);
            float cut = 14f;
            Vector2 p1 = new(x, y);
            Vector2 p2 = new(x + size, y);
            Vector2 p3 = new(x + size, y + size - cut);
            Vector2 p4 = new(x + size - cut, y + size);
            Vector2 p5 = new(x, y + size);

            float thick = selected ? 3f : 1.5f;
            Raylib.DrawLineEx(p1, p2, thick, borderColor);
            Raylib.DrawLineEx(p2, p3, thick, borderColor);
            Raylib.DrawLineEx(p3, p4, thick, borderColor);
            Raylib.DrawLineEx(p4, p5, thick, borderColor);
            Raylib.DrawLineEx(p5, p1, thick, borderColor);
        }
    }

    private static string LaunchGame(GameItem game, ThemeManager theme)
    {
        if (string.IsNullOrWhiteSpace(game.Command))
        {
            return $"Для {game.Title} не задан command";
        }

        try
        {
            theme.SetMusicPaused(true);

            var psi = new ProcessStartInfo
            {
                FileName = game.Command,
                Arguments = game.Args,
                UseShellExecute = false
            };

            using Process? process = Process.Start(psi);
            process?.WaitForExit();
            theme.SetMusicPaused(false);
            return "Завершено";
        }
        catch (Exception exception)
        {
            theme.SetMusicPaused(false);
            return $"Ошибка запуска {game.Title}: {exception.Message}";
        }
    }

    private static GamesConfig LoadGamesConfig(string baseDir)
    {
        string path = Path.Combine(baseDir, "config", "games.json");
        if (!File.Exists(path))
        {
            return new GamesConfig
            {
                Games =
                [
                    new GameItem { Id = "psp_1", Title = "PSP Game 01", Platform = "PSP", Badge = "PSP", Command = "" },
                    new GameItem { Id = "ps1_1", Title = "PS1 Game 01", Platform = "PS1", Command = "" },
                    new GameItem { Id = "custom_1", Title = "Custom Game 01", Platform = "NATIVE", Badge = "DEV", Command = "" },
                    new GameItem { Id = "psp_2", Title = "PSP Game 02", Platform = "PSP", Command = "" }
                ]
            };
        }

        string json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<GamesConfig>(json) ?? new GamesConfig();
    }

    private static void LoadGameIcons(string baseDir, IEnumerable<GameItem> games)
    {
        foreach (GameItem game in games)
        {
            string iconPath = Path.Combine(baseDir, "media", game.Id, "icon.png");
            if (!File.Exists(iconPath)) continue;

            Texture2D texture = Raylib.LoadTexture(iconPath);
            if (texture.Id != 0)
            {
                Raylib.SetTextureFilter(texture, TextureFilter.Bilinear);
                _icons[game.Id] = texture;
            }
        }
    }

    private static void DrawUiText(ThemeManager theme, string text, int x, int y, int fontSize, Color color)
    {
        if (theme.CustomFont is { } font && font.Texture.Id != 0)
        {
            Raylib.DrawTextEx(font, text, new Vector2(x, y), fontSize, 1.5f, color);
        }
        else
        {
            Raylib.DrawText(text, x, y, fontSize, color);
        }
    }

    private static void DrawFitTexture(Texture2D texture, float x, float y, float boxW, float boxH, Color tint)
    {
        float scale = Math.Min(boxW / texture.Width, boxH / texture.Height);
        float drawW = texture.Width * scale;
        float drawH = texture.Height * scale;
        float drawX = x + (boxW - drawW) / 2f;
        float drawY = y + (boxH - drawH) / 2f;

        Raylib.DrawTexturePro(
            texture,
            new Rectangle(0, 0, texture.Width, texture.Height),
            new Rectangle(drawX, drawY, drawW, drawH),
            Vector2.Zero,
            0f,
            tint
        );
    }
}