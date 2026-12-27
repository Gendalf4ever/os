using System.Drawing;
using System.Globalization;
using System.Text.Json;
using Raylib.cs;

namespace OsShell;

public sealed class ThemeManager: IDisposable
{
    private readonly string _baseDir;

    public ThemeConfig Config {get; private set;} = new();
    public Color BgColor {get; private set;}
    public Color PanelColor {get; private set;}
}