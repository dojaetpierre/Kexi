// Copyright (c) 2026 [Your Name or Organization]
// Licensed under the MIT License. See LICENSE file in the project root.

using Kexi.Core.Interfaces;
using Kexi.Core.Models;

namespace Kexi.Core.Intelligence;

/// <summary>
/// Orchestrates an <see cref="IContextClassifier"/> (rule-based today, AI/ML tomorrow),
/// supports manual profile overrides, and resolves the active <see cref="ProfileDefinition"/>.
/// </summary>
public sealed class AdaptiveIntelligenceEngine
{
    private IContextClassifier _classifier;

    public AdaptiveIntelligenceEngine(IContextClassifier? classifier = null)
    {
        _classifier = classifier ?? new RuleBasedContextClassifier();
    }

    public IContextClassifier ActiveClassifier => _classifier;

    /// <summary>
    /// Hot-swaps the intelligence layer (for example, plugging in an ML/heuristic classifier later).
    /// </summary>
    public void SetClassifier(IContextClassifier classifier)
    {
        _classifier = classifier ?? throw new ArgumentNullException(nameof(classifier));
    }

    public (ActivityEvent Event, ProfileDefinition Profile) Evaluate(
        ActivitySignal signal,
        AppConfig config,
        ActivityType? manualOverride = null)
    {
        if (manualOverride.HasValue)
        {
            var forcedProfile = ResolveProfileByActivity(config, manualOverride.Value);
            var forcedEvent = new ActivityEvent(
                manualOverride.Value,
                signal,
                $"Manual override: {manualOverride.Value}",
                1.0,
                DateTimeOffset.UtcNow);
            return (forcedEvent, forcedProfile);
        }

        var result = _classifier.Classify(signal, config);
        var profile = ResolveProfile(config, result.ProfileId, result.Activity);

        var activityEvent = new ActivityEvent(
            result.Activity,
            signal,
            result.Reason,
            result.Confidence,
            DateTimeOffset.UtcNow);

        return (activityEvent, profile);
    }

    public static ProfileDefinition ResolveProfile(AppConfig config, string? profileId, ActivityType fallbackActivity)
    {
        if (!string.IsNullOrWhiteSpace(profileId))
        {
            var byId = config.Profiles.FirstOrDefault(p =>
                string.Equals(p.Id, profileId, StringComparison.OrdinalIgnoreCase));
            if (byId is not null)
            {
                return byId;
            }
        }

        return ResolveProfileByActivity(config, fallbackActivity);
    }

    public static ProfileDefinition ResolveProfileByActivity(AppConfig config, ActivityType activity)
    {
        return config.Profiles.FirstOrDefault(p => p.Activity == activity)
            ?? config.Profiles.FirstOrDefault(p => p.Activity == ActivityType.Default)
            ?? CreateFallbackDefaultProfile();
    }

    public static ProfileDefinition CreateFallbackDefaultProfile() => new()
    {
        Id = "default",
        DisplayName = "Default",
        Activity = ActivityType.Default,
        AccentColor = "#6B7A99",
        HudDensity = HudDensity.Compact,
        ShowVolumeControl = true,
        ShowPlaybackControl = true,
        ShowBrightnessControl = false,
        Description = "Safe fallback profile with standard keyboard pass-through."
    };
}
