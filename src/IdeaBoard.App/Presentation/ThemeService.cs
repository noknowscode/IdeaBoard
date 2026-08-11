using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace IdeaBoard.App.Presentation;

public enum AppTheme
{
    Light,
    Dark,
}

/// <summary>
/// Switches the app between its light and dark palettes at runtime (design brief §4.4).
/// </summary>
/// <remarks>
/// <para>
/// This repaints by mutating the <see cref="SolidColorBrush.Color"/> of the shared brush
/// instances in the application resources, rather than by <c>ThemeDictionaries</c> and
/// <c>ThemeResource</c>. Every consumer in this app - XAML <c>StaticResource</c>, the
/// <c>Token(key)</c> helpers in code-behind, <c>AccentBrushes</c>, and the map's edge layer -
/// already resolves to the same brush instance, so assigning a new Color repaints all of them
/// live with no reload. That is also why the tokens live in a flat root-level dictionary:
/// custom keys inside ThemeDictionaries resolve unreliably on Uno, and DataTemplates do not
/// receive ThemeResource at all.
/// </para>
/// <para>
/// Consequence to respect: the <c>IdeaBoard.*.Color</c> resources are seeds, not live values.
/// They keep their light-theme value after a switch, so nothing may consume a <c>.Color</c>
/// key directly at render time - always go through the matching <c>.Brush</c>.
/// </para>
/// <para>
/// Stock Material controls (TextBox, ComboBox, ListView, InfoBar, ContentDialog) do not read
/// these tokens; they follow <see cref="FrameworkElement.RequestedTheme"/>, which
/// <see cref="Apply"/> sets on the root so both halves move together. Their dark palette is
/// authored separately in ColorPaletteOverride.xaml.
/// </para>
/// </remarks>
public sealed class ThemeService
{
    /// <summary>
    /// Dark values, measured against the dark surfaces rather than inverted from light.
    /// Ink tiers clear WCAG AA on all four surfaces (16.0 / 8.9 / 5.6 down to 13.2 / 7.3 / 4.6),
    /// keeping the light theme's discipline that hierarchy comes from the gap between tiers.
    /// Accents keep their hue, lose ~18% saturation so they do not vibrate against a near-black
    /// ground, and are solved to hold the light theme's *order* of loudness compressed into
    /// 3.4-5.8:1 - matching light's ratios exactly would render the quiet ones muddy on dark.
    /// Borders (1.28 / 1.75 on Surface) and the card lift (1.10) track light's 1.26 / 1.53 / 1.09.
    /// </summary>
    private static readonly (string Key, uint Argb)[] DarkPalette =
    [
        // Surfaces: warm charcoal, R>G>B like the light theme's warm paper. Never blue-black.
        ("IdeaBoard.Canvas.Brush", 0xFF171612),
        ("IdeaBoard.CanvasRaised.Brush", 0xFF1D1B16),
        ("IdeaBoard.Surface.Brush", 0xFF221F1A),
        ("IdeaBoard.SurfaceSubtle.Brush", 0xFF2A2721),

        ("IdeaBoard.Ink.Brush", 0xFFF3F1E9),
        ("IdeaBoard.InkSecondary.Brush", 0xFFBAB6AA),
        ("IdeaBoard.InkMuted.Brush", 0xFF938F84),

        ("IdeaBoard.Border.Brush", 0xFF35322B),
        ("IdeaBoard.BorderStrong.Brush", 0xFF4A463C),
        // Deeper than light's 30%: a dark panel needs more separation from a dark ground.
        ("IdeaBoard.Scrim.Brush", 0x99000000),

        ("IdeaBoard.Accent.Blue.Brush", 0xFF6F8FB3),
        ("IdeaBoard.Accent.Rust.Brush", 0xFFBA6E58),
        ("IdeaBoard.Accent.Sage.Brush", 0xFF69835F),
        ("IdeaBoard.Accent.Sun.Brush", 0xFF906D31),
        ("IdeaBoard.Accent.Neutral.Brush", 0xFF6D6B63),
        // The ink chip inverts: a near-white pill on dark, carrying dark text.
        ("IdeaBoard.Accent.Ink.Brush", 0xFFF3F1E9),
        ("IdeaBoard.OnAccentInk.Brush", 0xFF171612),

        ("IdeaBoard.Success.Brush", 0xFF659561),
        ("IdeaBoard.Warning.Brush", 0xFFAD7E33),
        ("IdeaBoard.Error.Brush", 0xFFCB7D73),

        // Separate brush instances seeded from the token *Colors*, so they need their own entries.
        ("ContentDialogSmokeFill", 0xB3000000),
        ("ContentDialogBackground", 0xFF221F1A),
        ("ContentDialogForeground", 0xFFF3F1E9),
        ("ContentDialogBorderBrush", 0xFF4A463C),
    ];

    private Dictionary<string, Color>? _lightPalette;

    /// <summary>Shared because it owns the captured light palette; both App startup and the
    /// shell's toggle must act on the same instance.</summary>
    public static ThemeService Instance { get; } = new();

    public AppTheme Current { get; private set; } = AppTheme.Light;

    /// <summary>The theme to start in when the user has never chosen one: whatever Windows uses.</summary>
    public static AppTheme SystemDefault()
    {
        try
        {
            // Windows reports the shell preference through the default foreground colour:
            // a light foreground means the system is running dark.
            var foreground = new Windows.UI.ViewManagement.UISettings()
                .GetColorValue(Windows.UI.ViewManagement.UIColorType.Foreground);
            var isLightForeground = ((5 * foreground.G) + (2 * foreground.R) + foreground.B) > (8 * 128);
            return isLightForeground ? AppTheme.Dark : AppTheme.Light;
        }
        catch
        {
            return AppTheme.Light;
        }
    }

    public static AppTheme Parse(string? value) =>
        string.Equals(value, nameof(AppTheme.Dark), StringComparison.OrdinalIgnoreCase)
            ? AppTheme.Dark
            : AppTheme.Light;

    /// <param name="root">
    /// The visual-tree root to retheme for stock Material controls, or null to repaint only the
    /// token brushes. Startup passes null - it runs before there is a tree, and doing the brush
    /// half early is what avoids a light flash on the first frame in dark mode.
    /// </param>
    public void Apply(AppTheme theme, FrameworkElement? root)
    {
        var resources = Microsoft.UI.Xaml.Application.Current.Resources;

        // Capture the authored light values once, on first use, so Light is a real restore
        // rather than a second hand-maintained copy of the same numbers.
        _lightPalette ??= DarkPalette
            .Where(entry => resources[entry.Key] is SolidColorBrush)
            .ToDictionary(entry => entry.Key, entry => ((SolidColorBrush)resources[entry.Key]).Color);

        foreach (var (key, argb) in DarkPalette)
        {
            if (resources[key] is not SolidColorBrush brush)
            {
                continue;
            }

            brush.Color = theme == AppTheme.Dark
                ? FromArgb(argb)
                : _lightPalette.TryGetValue(key, out var light) ? light : brush.Color;
        }

        if (root is not null)
        {
            root.RequestedTheme = theme == AppTheme.Dark ? ElementTheme.Dark : ElementTheme.Light;
        }

        Current = theme;
    }

    private static Color FromArgb(uint argb) => Color.FromArgb(
        (byte)(argb >> 24),
        (byte)(argb >> 16),
        (byte)(argb >> 8),
        (byte)argb);
}
