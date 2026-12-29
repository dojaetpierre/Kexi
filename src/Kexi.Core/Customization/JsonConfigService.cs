// Copyright (c) 2026 [Your Name or Organization]
// Licensed under the MIT License. See LICENSE file in the project root.

using System.Text.Json;
using System.Text.Json.Serialization;
using Kexi.Core.Interfaces;
using Kexi.Core.Models;

namespace Kexi.Core.Customization;

/// <summary>
/// Loads, validates, saves, and hot-reloads JSON user configuration (<c>profiles.json</c>).
/// </summary>
public sealed class JsonConfigService : IConfigService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly object _gate = new();
    private FileSystemWatcher? _watcher;
    private Timer? _reloadDebounceTimer;

    public JsonConfigService(string configPath)
    {
        ConfigPath = Path.GetFullPath(configPath);
        CurrentConfig = new AppConfig();
    }

    public string ConfigPath { get; }
    public AppConfig CurrentConfig { get; private set; }
    public string? LastError { get; private set; }

    public event EventHandler<AppConfig>? ConfigReloaded;
    public event EventHandler<string>? ConfigError;

    public AppConfig Load()
    {
        try
        {
            if (!File.Exists(ConfigPath))
            {
                throw new FileNotFoundException($"Configuration file not found: {ConfigPath}", ConfigPath);
            }

            var json = File.ReadAllText(ConfigPath);
            var parsed = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions)
                ?? throw new InvalidDataException("Configuration file deserialized to null.");

            var errors = Validate(parsed);
            if (errors.Count > 0)
            {
                var summary = string.Join("; ", errors);
                LastError = summary;
                ConfigError?.Invoke(this, summary);
                throw new InvalidDataException($"Configuration validation failed: {summary}");
            }

            lock (_gate)
            {
                CurrentConfig = parsed;
                LastError = null;
            }

            return parsed;
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            ConfigError?.Invoke(this, ex.Message);
            throw;
        }
    }

    public IReadOnlyList<string> Validate(AppConfig config)
    {
        var errors = new List<string>();

        if (config.Settings.PollIntervalMs < 50)
        {
            errors.Add("settings.pollIntervalMs must be >= 50");
        }

        if (config.Settings.DebounceMs < 0)
        {
            errors.Add("settings.debounceMs must be >= 0");
        }

        if (!string.IsNullOrWhiteSpace(config.Settings.EmergencyBypassHotkey) &&
            !KeyCombo.TryParse(config.Settings.EmergencyBypassHotkey, out _))
        {
            errors.Add($"settings.emergencyBypassHotkey '{config.Settings.EmergencyBypassHotkey}' is not a valid key combo");
        }

        if (config.Profiles.Count == 0)
        {
            errors.Add("At least one profile must be defined in profiles[]");
        }

        var profileIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var profile in config.Profiles)
        {
            if (string.IsNullOrWhiteSpace(profile.Id))
            {
                errors.Add("Every profile must have a non-empty id");
                continue;
            }

            if (!profileIds.Add(profile.Id))
            {
                errors.Add($"Duplicate profile id '{profile.Id}'");
            }

            foreach (var mapping in profile.KeyMappings)
            {
                if (mapping.Enabled && !KeyCombo.TryParse(mapping.Trigger, out _))
                {
                    errors.Add($"Profile '{profile.Id}' has invalid key trigger '{mapping.Trigger}'");
                }
            }
        }

        foreach (var rule in config.Rules)
        {
            if (string.IsNullOrWhiteSpace(rule.TargetProfile))
            {
                errors.Add($"Rule '{rule.Id}' is missing targetProfile");
            }
            else if (profileIds.Count > 0 && !profileIds.Contains(rule.TargetProfile))
            {
                errors.Add($"Rule '{rule.Id}' references unknown profile '{rule.TargetProfile}'");
            }
        }

        return errors;
    }

    public void Save(AppConfig config)
    {
        var errors = Validate(config);
        if (errors.Count > 0)
        {
            throw new InvalidDataException($"Cannot save invalid config: {string.Join("; ", errors)}");
        }

        var dir = Path.GetDirectoryName(ConfigPath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var json = JsonSerializer.Serialize(config, JsonOptions);
        File.WriteAllText(ConfigPath, json);

        lock (_gate)
        {
            CurrentConfig = config;
            LastError = null;
        }
    }

    public void StartWatching()
    {
        lock (_gate)
        {
            if (_watcher is not null)
            {
                return;
            }

            var directory = Path.GetDirectoryName(ConfigPath);
            var fileName = Path.GetFileName(ConfigPath);
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            {
                return;
            }

            _watcher = new FileSystemWatcher(directory, fileName)
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
                EnableRaisingEvents = true
            };

            _watcher.Changed += OnConfigFileChanged;
            _watcher.Created += OnConfigFileChanged;
            _watcher.Renamed += OnConfigFileChanged;
        }
    }

    public void StopWatching()
    {
        lock (_gate)
        {
            _reloadDebounceTimer?.Dispose();
            _reloadDebounceTimer = null;

            if (_watcher is not null)
            {
                _watcher.EnableRaisingEvents = false;
                _watcher.Changed -= OnConfigFileChanged;
                _watcher.Created -= OnConfigFileChanged;
                _watcher.Renamed -= OnConfigFileChanged;
                _watcher.Dispose();
                _watcher = null;
            }
        }
    }

    private void OnConfigFileChanged(object sender, FileSystemEventArgs e)
    {
        lock (_gate)
        {
            _reloadDebounceTimer?.Dispose();
            _reloadDebounceTimer = new Timer(_ => TryReload(), null, 250, Timeout.Infinite);
        }
    }

    private void TryReload()
    {
        try
        {
            var reloaded = Load();
            ConfigReloaded?.Invoke(this, reloaded);
        }
        catch
        {
            // LastError and ConfigError were already raised inside Load().
            // Keep running on the last known valid configuration.
        }
    }

    public void Dispose()
    {
        StopWatching();
    }
}
