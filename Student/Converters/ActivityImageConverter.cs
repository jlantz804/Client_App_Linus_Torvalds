using System.Globalization;

namespace APEStudentAI.App.Converters;

public sealed class ActivityImageConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var activityName = value?.ToString()?.ToLowerInvariant() ?? string.Empty;
        var imageName = activityName switch
        {
            var name when name.Contains("soccer") || name.Contains("football") => "soccer.png",
            var name when name.Contains("softball") || name.Contains("baseball") => "softball.png",
            var name when name.Contains("basketball") => "modified_basketball.png",
            _ => "fitness.png"
        };

        return ImageSource.FromFile(imageName);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
