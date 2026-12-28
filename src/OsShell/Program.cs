using System.Diagnostics;
using System.Drawing;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Raylib.cs;

namespace OsShell;

internal static class Program
{
    private const int ScreenWidth = 1280;
    private const int ScreenHeight = 720;

    private static readonly Dictionary<string, Texture2D> _icon = new();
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
        Raylib.SetConfigFlags(ConfigFlags.ResizableWindow | ConfigFlags.VsyncHint);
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

        while (!Raylib.WindowSholdClose())
        {
            theme.UpdateAudio();

            if(inSettings)
            {
                settingsScreen.Update(theme, config, _=> {}, out bool closeSettings);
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
                    string nextTheme = string.Equals(theme.Config.Name,"Cyberpunk PS4", StringComparison.OrdinalIgnoreCase)
                        ? "classic_dark"
                        : "cyberpunk_ps4";
                    theme.LoadTheme(nextTheme);
                    config.ActiveTheme = nextTheme;
                    statusMessage = $"Тема переключена: {theme.Config.Name} ";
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
                    (txt, x, y, sz, col) => DrawUitext(theme, txt, x, y, sz, col));
            }
            else
            {
                int topRowY = splitY - (focusTopRow ? 92 : 76);
                DrawTowSystemRow(theme, topRowY, topIndex, focusTopRow);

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

            Raylib.DrawRectangleGredientV(0, 0, w, splitY, topLight, topDark);

            Color gridAlpha = new((int)theme.GridLinecolor.R, (int)theme.GridLineColor.G, (int)theme.GridLineColor.B, 18);
            int step = 48;
            int offsetX = -((int)(scrollX * 0.25f) % step);
            for(int x = offsetX; x < w; x += step)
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
                (int)theme.SecondaryAccent.R, (int)theme.SecondaryAccent.G, (int)theme.SecondaryAccent.b, 130);

            Raylib.DrawRectangle(x, y, iconSize, boxFill);
            Raylib.DrawRectangleLinesEx(new Rectangle(x, y, iconSize, iconSize), selected ? 2.5f : 1.5d, stroke);   

            if (selected)
            {
                Vector2 center = new(x + iconSize / 2f, y + oconSize / 2f);
                Raylib.DrawPolyLines(center, 6, iconSize * 0.64f, 30f, theme.SecondaryAccent);
            } 
        }
    }
}