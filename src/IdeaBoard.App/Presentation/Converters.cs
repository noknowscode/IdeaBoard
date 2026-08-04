using Microsoft.UI.Xaml.Data;

namespace IdeaBoard.App.Presentation;

public sealed partial class BoolToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }

    public object Convert(object value, Type targetType, object parameter, string language)
    {
        var visible = value is true;
        if (Invert)
        {
            visible = !visible;
        }
        return visible ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException();
}

public sealed partial class StringToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language) =>
        value is string { Length: > 0 } ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException();
}

public static class AccentBrushes
{
    public static Microsoft.UI.Xaml.Media.Brush For(string accentKey) =>
        (Microsoft.UI.Xaml.Media.Brush)Microsoft.UI.Xaml.Application.Current.Resources[$"IdeaBoard.Accent.{accentKey}.Brush"];
}

/// <summary>
/// Builds a card thumbnail from a file URI, decoding at roughly the display width so a 4000px
/// source never costs full-size memory on the board (arch brief §16: defer reference previews).
/// </summary>
public sealed partial class PreviewUriToThumbnailConverter : IValueConverter
{
    public int DecodeWidth { get; set; } = 320;

    public object? Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is not string { Length: > 0 } uri)
        {
            return null;
        }
        try
        {
            return new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri(uri))
            {
                DecodePixelWidth = DecodeWidth,
            };
        }
        catch
        {
            return null; // an unreadable image degrades to a text-only card
        }
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException();
}

public sealed partial class AccentKeyToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language) =>
        AccentBrushes.For(value as string ?? "Blue");

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException();
}
