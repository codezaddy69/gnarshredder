using System;
using System.IO;
using System.Text.Json;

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
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var options = new JsonSerializerOptions
            {
                WriteIndented = true
            };

            var json = JsonSerializer.Serialize(this, options);
            File.WriteAllText(GetConfigPath(), json);
        }
        catch (Exception saveEx)
        {
            throw new InvalidOperationException($"Failed to save config: {saveEx.Message}", saveEx);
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
            var config = JsonSerializer.Deserialize<AppConfig>(json);
            return config ?? new AppConfig();
        }
        catch
        {
            return new AppConfig();
        }
    }

    public static string FindGeminiCliExecutable()
    {
        var appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var applicationDataPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        if (!string.IsNullOrEmpty(applicationDataPath))
        {
            var npmAppDataPath = Path.Combine(applicationDataPath, "npm", "gemini-cli.exe");
            if (File.Exists(npmAppDataPath))
            {
                return npmAppDataPath;
            }

            var npmAppDataCmd = Path.Combine(applicationDataPath, "npm", "gemini-cli.cmd");
            if (File.Exists(npmAppDataCmd))
            {
                return npmAppDataCmd;
            }
        }

        if (!string.IsNullOrEmpty(appDataPath))
        {
            var npmLocalAppDataPath = Path.Combine(appDataPath, "npm", "gemini-cli.exe");
            if (File.Exists(npmLocalAppDataPath))
            {
                return npmLocalAppDataPath;
            }

            var npmLocalAppDataCmd = Path.Combine(appDataPath, "npm", "gemini-cli.cmd");
            if (File.Exists(npmLocalAppDataCmd))
            {
                return npmLocalAppDataCmd;
            }
        }

        return "gemini";
    }
}
