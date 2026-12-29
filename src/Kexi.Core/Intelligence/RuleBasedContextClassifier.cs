// Copyright (c) 2026 [Your Name or Organization]
// Licensed under the MIT License. See LICENSE file in the project root.

using System.Text.RegularExpressions;
using Kexi.Core.Interfaces;
using Kexi.Core.Models;

namespace Kexi.Core.Intelligence;

/// <summary>
/// Deterministic priority rule-based classifier (v1).
/// Evaluates enabled rules ordered by descending <see cref="RuleDefinition.Priority"/>
/// and returns the first match or the default fallback profile.
/// </summary>
public sealed class RuleBasedContextClassifier : IContextClassifier
{
    public string Name => "RuleBasedClassifier v1";

    public ClassificationResult Classify(ActivitySignal signal, AppConfig config)
    {
        var processName = NormalizeProcessName(signal.ProcessName);
        var title = signal.WindowTitle ?? string.Empty;

        var orderedRules = config.Rules
            .Where(r => r.Enabled)
            .OrderByDescending(r => r.Priority)
            .ToList();

        foreach (var rule in orderedRules)
        {
            if (rule.RequireFullscreen.HasValue && rule.RequireFullscreen.Value != signal.IsFullscreen)
            {
                continue;
            }

            bool hasProcessCriteria = rule.ProcessNames.Count > 0;
            bool hasTitleContainsCriteria = rule.TitleContains.Count > 0;
            bool hasRegexCriteria = !string.IsNullOrWhiteSpace(rule.TitleRegex);

            if (!hasProcessCriteria && !hasTitleContainsCriteria && !hasRegexCriteria)
            {
                continue;
            }

            bool processMatched = false;
            if (hasProcessCriteria)
            {
                processMatched = rule.ProcessNames.Any(p =>
                    string.Equals(NormalizeProcessName(p), processName, StringComparison.OrdinalIgnoreCase));
            }

            bool titleMatched = false;
            if (hasTitleContainsCriteria)
            {
                titleMatched = rule.TitleContains.Any(fragment =>
                    !string.IsNullOrWhiteSpace(fragment) &&
                    title.Contains(fragment, StringComparison.OrdinalIgnoreCase));
            }

            bool regexMatched = false;
            if (hasRegexCriteria)
            {
                try
                {
                    regexMatched = Regex.IsMatch(title, rule.TitleRegex!, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                }
                catch (ArgumentException)
                {
                    regexMatched = false;
                }
            }

            // If both process AND title criteria are specified, require process match AND (title OR regex) match.
            // If only process is specified, process match wins.
            // If only title/regex is specified, title/regex match wins.
            bool matched = (hasProcessCriteria, hasTitleContainsCriteria || hasRegexCriteria) switch
            {
                (true, true) => processMatched && (titleMatched || regexMatched),
                (true, false) => processMatched,
                (false, true) => titleMatched || regexMatched,
                _ => false
            };

            if (matched)
            {
                var confidence = (hasProcessCriteria, hasTitleContainsCriteria || hasRegexCriteria) switch
                {
                    (true, true) => 0.98,
                    (true, false) => 0.92,
                    _ => 0.85
                };

                var reason = string.IsNullOrWhiteSpace(rule.Description)
                    ? $"Matched rule '{rule.Id}' (priority {rule.Priority})"
                    : rule.Description;

                return new ClassificationResult(rule.Activity, rule.TargetProfile, reason, confidence);
            }
        }

        // Heuristic fallback: fullscreen unknown app stays Default unless a rule matches,
        // keeping behavior deterministic and predictable.
        return new ClassificationResult(
            ActivityType.Default,
            "default",
            "No rule matched; using Default fallback profile.",
            1.0);
    }

    public static string NormalizeProcessName(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        var trimmed = raw.Trim();
        return trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? trimmed[..^4]
            : trimmed;
    }
}
