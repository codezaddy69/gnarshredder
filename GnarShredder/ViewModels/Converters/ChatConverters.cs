using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using GnarShredder.Models.Core;
using System.Windows.Markup;

namespace GnarShredder.ViewModels.Converters;

public class RoleToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var config = parameter as AppConfig;
        if (config == null) return new SolidColorBrush(System.Windows.Media.Color.FromRgb(45, 45, 45));

        return value?.ToString() switch
        {
            "User" => new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(config.UserBubbleColor)),
            "Assistant" => new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(config.AiBubbleColor)),
            "System" => new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 68, 68)), // Red for errors
            _ => new SolidColorBrush(System.Windows.Media.Color.FromRgb(45, 45, 45))
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class RoleToTextBrushConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length < 2)
        {
            System.Diagnostics.Debug.WriteLine($"RoleToTextBrushConverter: Not enough values ({values.Length})");
            return new SolidColorBrush(System.Windows.Media.Colors.White);
        }

        var role = values[0]?.ToString();
        var config = values[1] as AppConfig;

        System.Diagnostics.Debug.WriteLine($"RoleToTextBrushConverter: role='{role}', config={config != null}");

        if (config == null)
        {
            System.Diagnostics.Debug.WriteLine("RoleToTextBrushConverter: Config is null");
            return new SolidColorBrush(System.Windows.Media.Colors.White);
        }

        try
        {
            var color = role switch
            {
                "User" => new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(config.UserTextColor)),
                "Assistant" => new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(config.AiTextColor)),
                "System" => new SolidColorBrush(System.Windows.Media.Colors.White),
                _ => new SolidColorBrush(System.Windows.Media.Colors.White)
            };

            System.Diagnostics.Debug.WriteLine($"RoleToTextBrushConverter: Returning color for role '{role}'");
            return color;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"RoleToTextBrushConverter: Error converting color: {ex.Message}");
            return new SolidColorBrush(System.Windows.Media.Colors.White);
        }
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class SystemMessageSummaryConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var content = value?.ToString() ?? "";
        // Extract summary from tool call format
        if (content.StartsWith("⚙️ Tool:"))
        {
            var parts = content.Split('|');
            if (parts.Length > 0)
            {
                var toolName = parts[0].Replace("⚙️ Tool:", "").Trim();
                return $"⚙️ {toolName}";
            }
        }
        // For other system messages, truncate if too long
        return content.Length > 50 ? content.Substring(0, 47) + "..." : content;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class RoleDisplayConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length < 3) return "Unknown";

        var role = values[0]?.ToString();
        var engine = values[1]?.ToString();
        var model = values[2]?.ToString();

        if (role == "Assistant" && !string.IsNullOrEmpty(engine) && !string.IsNullOrEmpty(model))
        {
            return $"{engine} {model} Assistant";
        }

        return role ?? "Unknown";
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
