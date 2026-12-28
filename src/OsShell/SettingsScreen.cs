using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using Raylib_cs;

namespace OsShell;

public enum SettingsTab
{
    Wifi,
    Themes,
    General
}

public sealed class SettingsScreen
{
    private readonly string _baseDir;

    private SettingsTab _tab = SettingsTab.Wifi;
    private bool _focusTabs = true;

    // Wi-Fi
    private List<WifiNetworkInfo> _networks = [];
    private int _wifiCursor;
    private bool _enteringPassword;
    private string _password = "";

    // Темы
    private List<string> _themes = [];
    private int _themeCursor;

    // Общие
    private int _generalCursor;
    private static readonly string[] _resolutions = ["1280x720", "1600x900", "1920x1080"];
    private int _resolutionIndex;

    public string LastStatus { get; private set; } = "Tab/стрелки - вкладки, escape/backspace - назад";

    public SettingsScreen(string baseDir)
    {
        _baseDir = baseDir;
    }

    public void Open(GamesConfig config, SettingsTab initialTab = SettingsTab.Wifi)
    {
        _tab = initialTab;
        _focusTabs = false;
        _enteringPassword = false;
        _password = "";

        RefreshThemes(config.ActiveTheme);
        if (_tab == SettingsTab.Wifi)
        {
            RefreshWifi();
        }
        LastStatus = "Настройки";
    }

    public bool Update(
        ThemeManager theme,
        GamesConfig config,
        Action<string> onGamesConfigSaved,
        out bool requestClose)
    {
        requestClose = false;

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

        bool back = Raylib.IsKeyPressed(KeyboardKey.Backspace) ||
                    Raylib.IsGamepadButtonPressed(0, GamepadButton.RightFaceRight);

        if (_tab == SettingsTab.Wifi && _enteringPassword)
        {
            int ch = Raylib.GetCharPressed();
            while (ch > 0)
            {
                if (ch >= 32 && ch <= 126 && _password.Length < 64)
                    _password += (char)ch;
                ch = Raylib.GetCharPressed();
            }
            if (Raylib.IsKeyPressed(KeyboardKey.Backspace) && _password.Length > 0)
            {
                _password = _password[..^1];
                theme.PlayMove();
            }
            else if (Raylib.IsKeyPressed(KeyboardKey.Escape))
            {
                _enteringPassword = false;
                _password = "";
                theme.PlayBack();
                LastStatus = "Ввод пароля отменен";
            }
            else if (confirm && _networks.Count > 0)
            {
                WifiNetworkInfo network = _networks[_wifiCursor];
                LastStatus = ConnectWifi(network.Ssid, _password);
                _enteringPassword = false;
                _password = "";
                theme.PlaySelect();
            }
            return true;
        }

        if (Raylib.IsKeyPressed(KeyboardKey.Escape) || back)
        {
            theme.PlayBack();
            requestClose = true;
            return true;
        }

        if (Raylib.IsKeyPressed(KeyboardKey.Tab) ||
            Raylib.IsGamepadButtonPressed(0, GamepadButton.LeftTrigger1) ||
            Raylib.IsGamepadButtonPressed(0, GamepadButton.RightTrigger1))
        {
            _tab = (SettingsTab)(((int)_tab + 1) % 3);
            theme.PlayMove();
            OnTabChanged(config.ActiveTheme);
            return true;
        }

        if (_focusTabs)
        {
            if (left)
            {
                _tab = (SettingsTab)(((int)_tab + 2) % 3);
                theme.PlayMove();
                OnTabChanged(config.ActiveTheme);
            }
            else if (right)
            {
                _tab = (SettingsTab)(((int)_tab + 1) % 3);
                theme.PlayMove();
                OnTabChanged(config.ActiveTheme);
            }
            else if (down || confirm)
            {
                _focusTabs = false;
                theme.PlayMove();
            }
            return true;
        }

        switch (_tab)
        {
            case SettingsTab.Wifi:
                UpdateWifiTab(theme, up, down, confirm);
                break;
            case SettingsTab.Themes:
                UpdateThemesTab(theme, config, onGamesConfigSaved, up, down, confirm);
                break;
            case SettingsTab.General:
                UpdateGeneralTab(theme, config, onGamesConfigSaved, up, down, left, right, confirm);
                break;
        }
        return true;
    }

    private void OnTabChanged(string activeTheme)
    {
        if (_tab == SettingsTab.Wifi && _networks.Count == 0)
            RefreshWifi();
        if (_tab == SettingsTab.Themes)
            RefreshThemes(activeTheme);
    }

    private void UpdateWifiTab(ThemeManager theme, bool up, bool down, bool confirm)
    {
        if (Raylib.IsKeyPressed(KeyboardKey.R))
        {
            RefreshWifi();
            theme.PlayMove();
            return;
        }

        if (up)
        {
            if (_wifiCursor == 0) { _focusTabs = true; theme.PlayMove(); return; }
            _wifiCursor--;
            theme.PlayMove();
        }
        else if (down && _networks.Count > 0)
        {
            _wifiCursor = (_wifiCursor + 1) % _networks.Count;
            theme.PlayMove();
        }
        else if (confirm && _networks.Count > 0)
        {
            WifiNetworkInfo network = _networks[_wifiCursor];
            bool openNet = string.IsNullOrWhiteSpace(network.Security) || network.Security == "--";
            if (openNet)
            {
                LastStatus = ConnectWifi(network.Ssid, null);
                theme.PlaySelect();
            }
            else
            {
                _enteringPassword = true;
                _password = "";
                theme.PlaySelect();
                LastStatus = $"Пароль для '{network.Ssid}'";
            }
        }
    }

    private void UpdateThemesTab(
        ThemeManager theme,
        GamesConfig config,
        Action<string> onGamesConfigSaved,
        bool up,
        bool down,
        bool confirm)
    {
        if (up)
        {
            if (_themeCursor == 0) { _focusTabs = true; theme.PlayMove(); return; }
            _themeCursor--;
            theme.PlayMove();
        }
        else if (down && _themes.Count > 0)
        {
            _themeCursor = (_themeCursor + 1) % _themes.Count;
            theme.PlayMove();
        }
        else if (confirm && _themes.Count > 0)
        {
            string chosen = _themes[_themeCursor];
            theme.LoadTheme(chosen);
            config.ActiveTheme = chosen;
            SaveGamesConfig(config);
            onGamesConfigSaved(chosen);
            theme.PlaySelect();
            LastStatus = $"Тема применена и сохранена: {chosen}";
        }
    }

    private void UpdateGeneralTab(
        ThemeManager theme,
        GamesConfig config,
        Action<string> onGamesConfigSaved,
        bool up,
        bool down,
        bool left,
        bool right,
        bool confirm)
    {
        if (up)
        {
            if (_generalCursor == 0) { _focusTabs = true; theme.PlayMove(); return; }
            _generalCursor--;
            theme.PlayMove();
        }
        else if (down)
        {
            _generalCursor = (_generalCursor + 1) % 3;
            theme.PlayMove();
        }
        else if (left || right)
        {
            int delta = right ? 1 : -1;
            if (_generalCursor == 0)
            {
                float vol = Math.Clamp(theme.Config.MusicVolume + delta * 0.05f, 0f, 1f);
                theme.SetMusicVolume(vol);
                LastStatus = $"Громкость музыки: {(int)(vol * 100)}%";
                theme.PlayMove();
            }
            else if (_generalCursor == 1)
            {
                _resolutionIndex = (_resolutionIndex + delta + _resolutions.Length) % _resolutions.Length;
                theme.PlayMove();
            }
            else if (_generalCursor == 2)
            {
                Raylib.ToggleFullscreen();
                LastStatus = Raylib.IsWindowFullscreen() ? "Полноэкранный режим вкл" : "Полноэкранный режим выкл";
                theme.PlayMove();
            }
        }
        else if (confirm)
        {
            if (_generalCursor == 1)
            {
                string[] parts = _resolutions[_resolutionIndex].Split('x');
                if (parts.Length == 2 &&
                    int.TryParse(parts[0], out int rw) &&
                    int.TryParse(parts[1], out int rh) &&
                    !Raylib.IsWindowFullscreen())
                {
                    Raylib.SetWindowSize(rw, rh);
                    LastStatus = $"Разрешение окна: {_resolutions[_resolutionIndex]}";
                }
                theme.PlaySelect();
            }
            else if (_generalCursor == 0)
            {
                SaveGamesConfig(config);
                onGamesConfigSaved(config.ActiveTheme);
                theme.PlaySelect();
                LastStatus = "Настройки сохранены";
            }
        }
    }

    public void Draw(ThemeManager theme, GamesConfig config, int w, int h, Action<string, int, int, int, Color> drawText)
    {
        Raylib.DrawRectangle(0, 48, w, h - 84, new Color(11, 15, 24, 245));

        string[] tabLabels = ["WI-FI", "THEMES", "GENERAL"];
        int tabX = 64;
        for (int i = 0; i < tabLabels.Length; i++)
        {
            bool activeTab = (int)_tab == i;
            bool focused = _focusTabs && activeTab;
            int tabW = 160;
            Color fill = activeTab ? theme.PanelColor : new Color(18, 24, 36, 220);
            Color border = focused ? theme.AccentColor : (activeTab ? theme.SecondaryAccent : new Color(255, 255, 255, 40));

            Raylib.DrawRectangle(tabX, 68, tabW, 42, fill);
            Raylib.DrawRectangleLinesEx(new Rectangle(tabX, 68, tabW, 42), focused ? 2.5f : 1.5f, border);
            drawText(tabLabels[i], tabX + 24, 78, 20, activeTab ? theme.AccentColor : theme.MutedTextColor);
            tabX += tabW + 16;
        }

        if (_tab == SettingsTab.Wifi)
            DrawWifi(theme, w, h, drawText);
        else if (_tab == SettingsTab.Themes)
            DrawThemes(theme, config.ActiveTheme, w, h, drawText);
        else
            DrawGeneral(theme, w, drawText);
    }

    private void DrawWifi(ThemeManager theme, int w, int h, Action<string, int, int, int, Color> drawText)
    {
        drawText("Доступные сети: ", 64, 134, 22, theme.SecondaryAccent);

        if (_networks.Count == 0)
        {
            drawText("Сети не найдены", 64, 180, 20, theme.MutedTextColor);
        }
        else
        {
            for (int i = 0; i < _networks.Count; i++)
            {
                WifiNetworkInfo network = _networks[i];
                bool selected = !_focusTabs && i == _wifiCursor;
                int y = 176 + i * 46;
                if (y > h - 150) break;

                if (selected)
                {
                    Raylib.DrawRectangle(60, y - 4, w - 120, 38, theme.PanelColor);
                    Raylib.DrawRectangleLinesEx(new Rectangle(60, y - 4, w - 120, 38), 2f, theme.AccentColor);
                }

                string sec = string.IsNullOrWhiteSpace(network.Security) || network.Security == "--" ? "open" : network.Security;
                drawText($"{network.Ssid} {network.Signal}% [{sec}]", 80, y + 5, 20,
                    selected ? theme.AccentColor : theme.TextColor);
            }
        }

        if (_enteringPassword)
        {
            int boxY = h - 140;
            Raylib.DrawRectangle(60, boxY, w - 120, 74, theme.PanelColor);
            Raylib.DrawRectangleLinesEx(new Rectangle(60, boxY, w - 120, 74), 2.5f, theme.SecondaryAccent);
            drawText("wi fi password:", 80, boxY + 10, 17, theme.MutedTextColor);
            string masked = new string('*', _password.Length);
            drawText(string.IsNullOrEmpty(masked) ? "_" : masked, 80, boxY + 36, 24, theme.TextColor);
        }
    }

    private void DrawThemes(ThemeManager theme, string activeTheme, int w, int h, Action<string, int, int, int, Color> drawText)
    {
        drawText($"loaded themes (active: {activeTheme})", 64, 134, 22, theme.AccentColor);
        for (int i = 0; i < _themes.Count; i++)
        {
            string name = _themes[i];
            bool selected = !_focusTabs && i == _themeCursor;
            int y = 178 + i * 50;
            if (y > h - 90) break;

            if (selected)
            {
                Raylib.DrawRectangle(60, y - 4, w - 120, 42, theme.PanelColor);
                Raylib.DrawRectangleLinesEx(new Rectangle(60, y - 4, w - 120, 42), 2f, theme.SecondaryAccent);
            }

            string mark = name == activeTheme ? " [active]" : "";
            drawText($"{name}{mark}", 80, y + 6, 22, selected ? theme.SecondaryAccent : theme.TextColor);
        }
    }

    private void DrawGeneral(ThemeManager theme, int w, Action<string, int, int, int, Color> drawText)
    {
        drawText("general prefs", 64, 134, 22, theme.AccentColor);

        int volPct = (int)(theme.Config.MusicVolume * 100f);

        string[] rows =
        [
            $"Громкость фоновой музыки: < {volPct}% >",
            $"Разрешение окна: < {_resolutions[_resolutionIndex]} >",
            $"Полноэкранный режим: {(Raylib.IsWindowFullscreen() ? "ВКЛ" : "ВЫКЛ")}  (Влево/Вправо)"
        ];

        for (int i = 0; i < rows.Length; i++)
        {
            bool selected = !_focusTabs && i == _generalCursor;
            int y = 184 + i * 60;

            if (selected)
            {
                Raylib.DrawRectangle(60, y - 6, w - 120, 46, theme.PanelColor);
                Raylib.DrawRectangleLinesEx(new Rectangle(60, y - 6, w - 120, 46), 2f, theme.SecondaryAccent);
            }

            drawText(rows[i], 80, y + 6, 21, selected ? theme.SecondaryAccent : theme.TextColor);
        }
    }

    private void RefreshThemes(string activeTheme)
    {
        var list = new List<string>();
        string themesDir = Path.Combine(_baseDir, "themes");
        if (Directory.Exists(themesDir))
        {
            foreach (string dir in Directory.GetDirectories(themesDir))
                list.Add(Path.GetFileName(dir));
        }

        if (!list.Contains("cyberpunk_ps4")) list.Add("cyberpunk_ps4");
        if (!list.Contains("classic_dark")) list.Add("classic_dark");
        if (!string.IsNullOrWhiteSpace(activeTheme) && !list.Contains(activeTheme))
            list.Insert(0, activeTheme);

        _themes = list;
        _themeCursor = Math.Clamp(_themes.IndexOf(activeTheme), 0, Math.Max(0, _themes.Count - 1));
    }

    private void RefreshWifi()
    {
        _networks = ScanWifiNetworks();
        _wifiCursor = 0;
        LastStatus = _networks.Count > 0
            ? $"networks: {_networks.Count}"
            : "networks not found";
    }

    private static List<WifiNetworkInfo> ScanWifiNetworks()
    {
        var list = new List<WifiNetworkInfo>();
        string? output = RunCommand("nmcli", "-t -f SSID,SIGNAL,SECURITY dev wifi list");
        if (string.IsNullOrWhiteSpace(output)) return list;

        foreach (string rawLine in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts = rawLine.Trim().Split(':');
            if (parts.Length < 2) continue;

            string ssid = parts[0].Replace("\\:", ":");
            if (string.IsNullOrWhiteSpace(ssid)) continue;

            _ = int.TryParse(parts[1], out int signal);
            string security = parts.Length >= 3 ? string.Join(":", parts[2..]) : "";

            if (list.All(x => x.Ssid != ssid))
                list.Add(new WifiNetworkInfo(ssid, signal, security));
        }

        return list.OrderByDescending(x => x.Signal).ToList();
    }

    private static string ConnectWifi(string ssid, string? password)
    {
        string escaped = ssid.Replace("\"", "\\\"");
        string args = string.IsNullOrEmpty(password)
            ? $"dev wifi connect \"{escaped}\""
            : $"dev wifi connect \"{escaped}\" password \"{password.Replace("\"", "\\\"")}\"";

        string? outText = RunCommand("nmcli", args);
        return string.IsNullOrWhiteSpace(outText)
            ? $"connection command sent: {ssid}"
            : outText.Split('\n')[0].Trim();
    }

    private void SaveGamesConfig(GamesConfig config)
    {
        string dir = Path.Combine(_baseDir, "config");
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "games.json");
        string json = JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(path, json);
    }

    private static string? RunCommand(string fileName, string arguments)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using Process? process = Process.Start(psi);
            if (process is null) return null;
            string stdout = process.StandardOutput.ReadToEnd();
            process.WaitForExit(4000);
            return stdout;
        }
        catch
        {
            return null;
        }
    }
}