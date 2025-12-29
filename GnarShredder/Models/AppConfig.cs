using System;
using System.IO;

namespace GnarShredder.Models;

public class AppConfig
{
    public string GeminiCliPath { get; set; } = "gemini";
    public string ProjectDirectory { get; set; } = string.Empty;
    public string SelectedModel { get; set; } = "gemini-2.5-flash";
    public string OutputFormat { get; set; } = "stream-json";
    public bool AutoApproveTools { get; set; } = false;

    private const string ConfigFileName = "gnarshredder-config.json";

    public static string GetConfigPath()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "GnarShredder",
            ConfigFileName);
    }

    public void Save()
    {
        try
        {
            var directory = Path.GetDirectoryName(GetConfigPath());
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var configDir = Path.GetDirectoryName(GetConfigPath());
            if (!string.IsNullOrEmpty(configDir) && !Directory.Exists(configDir))
            {
                Directory.CreateDirectory(configDir);
            }

            var json = System.Text.Json.JsonSerializer.Serialize(this, new System.Text.Json.JsonSerializerOptions
            {
                WriteIndented = true
            });
            File.WriteAllText(GetConfigPath(), json);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Failed to save config: {ex.Message}", ex);
        }
    }

    public static AppConfig Load()
    {
        try
        {
            var configPath = GetConfigPath();
            if (!File.Exists(configPath))
            {
                return new AppConfig();
            }

            var json = File.ReadAllText(configPath);
            var config = System.Text.Json.JsonSerializer.Deserialize<AppConfig>(json);
            return config ?? new AppConfig();
        }
        catch (Exception ex)
        {
            return new AppConfig();
        }
    }

    public static string FindGeminiCliExecutable()
    {
        var potentialPaths = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "npm", "gemini-cli.cmd"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "npm", "gemini-cli.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm", "gemini-cli.cmd"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm", "gemini-cli.exe"),
            Environment.ExpandEnvironmentVariables("%APPDATA%\\npm\\gemini-cli.cmd").Replace("%APPDATA%", Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData) ?? ""),
            Environment.ExpandEnvironmentVariables("%APPDATA%\\npm\\gemini-cli.exe").Replace("%APPDATA%", Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData) ?? ""),
            Environment.ExpandEnvironmentVariables("%LOCALAPPDATA%\\npm\\gemini-cli.cmd").Replace("%LOCALAPPDATA%", Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) ?? ""),
            Environment.ExpandEnvironmentVariables("%LOCALAPPDATA%\\npm\\gemini-cli.exe").Replace("%LOCALAPPDATA%", Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) ?? "")
        };

        foreach (var path in potentialPaths)
        {
            if (File.Exists(path))
            {
                return path;
            }
        }

        return "gemini";
    }
}
