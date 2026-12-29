// Copyright (c) 2026 [Your Name or Organization]
// Licensed under the MIT License. See LICENSE file in the project root.

using Kexi.Core.ActivityDetector;
using Kexi.Core.Customization;
using Kexi.Core.Intelligence;
using Kexi.Core.Interfaces;
using Kexi.Core.Keyboard;
using Kexi.Core.Models;

int passed = 0;
int failed = 0;

void RunTest(string name, Action body)
{
    try
    {
        body();
        Console.WriteLine($"[PASS] {name}");
        passed++;
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[FAIL] {name}: {ex.Message}");
        failed++;
    }
}

void Assert(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}

// 1. ActivityDetector debouncing suppresses brief flickers
RunTest("ActivityDetector suppresses flicker shorter than debounceMs", () =>
{
    var t0 = DateTimeOffset.UtcNow;
    var detector = new ActivityDetectorService(new FakeContextProvider(), pollIntervalMs: 100, debounceMs: 500);
    int emitted = 0;
    detector.SignalChanged += (_, _) => emitted++;

    Assert(!detector.ProcessSignal(new ActivitySignal("Code", "app.cs", "", false, t0)), "Initial pending should not emit immediately");
    Assert(!detector.ProcessSignal(new ActivitySignal("Code", "app.cs", "", false, t0.AddMilliseconds(300))), "Before debounce elapsed should not emit");
    Assert(detector.ProcessSignal(new ActivitySignal("Code", "app.cs", "", false, t0.AddMilliseconds(600))), "After debounce elapsed should emit");
    Assert(emitted == 1, $"Expected 1 emission, got {emitted}");

    // Brief flicker to Chrome and back to Code should NOT emit.
    Assert(!detector.ProcessSignal(new ActivitySignal("chrome", "docs", "", false, t0.AddMilliseconds(700))), "Flicker start");
    Assert(!detector.ProcessSignal(new ActivitySignal("Code", "app.cs", "", false, t0.AddMilliseconds(900))), "Return to stable");
    Assert(emitted == 1, $"Flicker should not trigger emission; got {emitted}");
});

// 2. RuleBasedContextClassifier priority & scenarios
RunTest("RuleBasedContextClassifier matches Gaming, Music, Coding, Movie, and Default", () =>
{
    var config = LoadSampleConfig();
    var classifier = new RuleBasedContextClassifier();
    var now = DateTimeOffset.UtcNow;

    Assert(classifier.Classify(new ActivitySignal("cs2.exe", "Counter-Strike 2", "", true, now), config).Activity == ActivityType.Gaming, "cs2 -> Gaming");
    Assert(classifier.Classify(new ActivitySignal("Spotify", "Focus Flow", "", false, now), config).Activity == ActivityType.Music, "Spotify -> Music");
    Assert(classifier.Classify(new ActivitySignal("Code", "Program.cs - Kexi", "", false, now), config).Activity == ActivityType.Coding, "VS Code -> Coding");
    Assert(classifier.Classify(new ActivitySignal("vlc", "movie.mkv - VLC", "", true, now), config).Activity == ActivityType.Movie, "VLC -> Movie");
    Assert(classifier.Classify(new ActivitySignal("chrome", "Netflix - Watch", "", true, now), config).Activity == ActivityType.Movie, "Fullscreen Netflix -> Movie");
    Assert(classifier.Classify(new ActivitySignal("chrome", "Netflix - Browse", "", false, now), config).Activity == ActivityType.Default, "Non-fullscreen Netflix -> Default");
    Assert(classifier.Classify(new ActivitySignal("notepad", "Untitled", "", false, now), config).Activity == ActivityType.Default, "Notepad -> Default");
});

// 3. AdaptiveIntelligenceEngine supports manual override & pluggable classifier swap
RunTest("AdaptiveIntelligenceEngine supports manual override and pluggable IContextClassifier", () =>
{
    var config = LoadSampleConfig();
    var engine = new AdaptiveIntelligenceEngine();
    var codingSignal = new ActivitySignal("Code", "main.cs", "", false, DateTimeOffset.UtcNow);

    var (manualEvt, manualProfile) = engine.Evaluate(codingSignal, config, ActivityType.Movie);
    Assert(manualEvt.Activity == ActivityType.Movie && manualProfile.Id == "movie", "Manual override should force Movie profile");

    engine.SetClassifier(new ConstantClassifier(ActivityType.Gaming, "gaming"));
    var (customEvt, customProfile) = engine.Evaluate(codingSignal, config, manualOverride: null);
    Assert(customEvt.Activity == ActivityType.Gaming && customProfile.Id == "gaming", "Swapped classifier should dictate active profile");
});

// 4. KeyboardManager Music mode maps W/S/A/D and respects pass-through / bypass
RunTest("KeyboardManager remaps Music W/S/A/D, preserves Gaming WASD, and honors emergency bypass", () =>
{
    var config = LoadSampleConfig();
    var hook = new FakeHookAdapter();
    var exec = new FakeActionExecutor();
    var musicProfile = config.Profiles.First(p => p.Id == "music");
    var gamingProfile = config.Profiles.First(p => p.Id == "gaming");
    var mgr = new KeyboardManager(hook, exec, musicProfile, config.Settings);

    mgr.UpdateState(adaptiveEnabled: true, emergencyBypass: false, musicProfile, config.Settings);
    Assert(hook.IsInstalled, "Hook should install when Adaptive Mode ON");

    // Music W should suppress & execute VolumeUp
    Assert(mgr.HandleKeyEvent(new HookKeyEvent('W', "W", KeyModifiers.None, true, false)), "Music W should be suppressed");
    // Self-injected keystroke must never be intercepted
    Assert(!mgr.HandleKeyEvent(new HookKeyEvent('W', "W", KeyModifiers.None, true, true)), "Self-injected key must pass through");
    // Critical OS shortcuts must always pass through
    Assert(!mgr.HandleKeyEvent(new HookKeyEvent(0x09, "Tab", KeyModifiers.Alt, true, false)), "Alt+Tab must never be blocked");
    Assert(!mgr.HandleKeyEvent(new HookKeyEvent('R', "R", KeyModifiers.Win, true, false)), "Win+R must never be blocked");

    // Emergency bypass hotkey toggles event and passes normal keys through afterward
    bool bypassFired = false;
    mgr.EmergencyBypassToggled += (_, _) => bypassFired = true;
    Assert(mgr.HandleKeyEvent(new HookKeyEvent('B', "B", KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift, true, false)), "Bypass hotkey should be consumed");
    Assert(bypassFired, "Bypass event should fire");

    mgr.UpdateState(adaptiveEnabled: true, emergencyBypass: true, musicProfile, config.Settings);
    Assert(!mgr.HandleKeyEvent(new HookKeyEvent('W', "W", KeyModifiers.None, true, false)), "Bypass active: W must pass through");

    // Gaming preserves WASD untouched
    mgr.UpdateState(adaptiveEnabled: true, emergencyBypass: false, gamingProfile, config.Settings);
    Assert(!mgr.HandleKeyEvent(new HookKeyEvent('W', "W", KeyModifiers.None, true, false)), "Gaming W must pass through");
    Assert(!mgr.HandleKeyEvent(new HookKeyEvent('A', "A", KeyModifiers.None, true, false)), "Gaming A must pass through");
    Assert(!mgr.HandleKeyEvent(new HookKeyEvent('S', "S", KeyModifiers.None, true, false)), "Gaming S must pass through");
    Assert(!mgr.HandleKeyEvent(new HookKeyEvent('D', "D", KeyModifiers.None, true, false)), "Gaming D must pass through");

    // Turning Adaptive OFF uninstalls hook
    mgr.UpdateState(adaptiveEnabled: false, emergencyBypass: false, musicProfile, config.Settings);
    Assert(!hook.IsInstalled, "Hook should uninstall when Adaptive Mode OFF");
});

// 5. JsonConfigService validates invalid configs cleanly
RunTest("JsonConfigService loads sample config and catches validation errors", () =>
{
    var samplePath = FindSampleConfigPath();
    var service = new JsonConfigService(samplePath);
    var cfg = service.Load();
    Assert(cfg.Profiles.Count >= 5, "Sample config should contain all 5 profiles");
    Assert(service.Validate(cfg).Count == 0, "Sample config should pass validation with 0 errors");

    var broken = new AppConfig
    {
        Settings = new GlobalSettings { PollIntervalMs = 10, EmergencyBypassHotkey = "Ctrl+Alt+A+B" },
        Profiles = [new ProfileDefinition { Id = "p1" }, new ProfileDefinition { Id = "p1" }],
        Rules = [new RuleDefinition { Id = "r1", TargetProfile = "missing" }]
    };
    var errors = service.Validate(broken);
    Assert(errors.Count >= 4, $"Expected >= 4 validation errors, got {errors.Count}");
});

Console.WriteLine();
Console.WriteLine($"Summary: {passed} passed, {failed} failed.");
return failed == 0 ? 0 : 1;

AppConfig LoadSampleConfig()
{
    var svc = new JsonConfigService(FindSampleConfigPath());
    return svc.Load();
}

string FindSampleConfigPath()
{
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir is not null)
    {
        var candidate = Path.Combine(dir.FullName, "config", "profiles.json");
        if (File.Exists(candidate))
        {
            return candidate;
        }
        dir = dir.Parent;
    }

    throw new FileNotFoundException("Could not locate config/profiles.json");
}

sealed class FakeContextProvider : IWindowContextProvider
{
    public ActivitySignal CaptureCurrentSignal() => ActivitySignal.Empty;
}

sealed class ConstantClassifier(ActivityType activity, string profileId) : IContextClassifier
{
    public string Name => "ConstantFake";
    public ClassificationResult Classify(ActivitySignal signal, AppConfig config)
        => new(activity, profileId, "Constant test classifier", 0.99);
}

sealed class FakeHookAdapter : IKeyboardHookAdapter
{
    public bool IsInstalled { get; private set; }
    public event Func<HookKeyEvent, bool>? KeyIntercepted;
    public bool Install() { IsInstalled = true; return true; }
    public void Uninstall() { IsInstalled = false; }
    public void Dispose() => Uninstall();
    public bool Raise(HookKeyEvent e) => KeyIntercepted?.Invoke(e) ?? false;
}

sealed class FakeActionExecutor : ISystemActionExecutor
{
    public List<ActionType> ExecutedActions { get; } = [];
    public bool IsBrightnessSupported => true;
    public int GetVolumePercent() => 50;
    public bool IsMuted() => false;
    public int AdjustVolume(int deltaPercent) => Math.Clamp(50 + deltaPercent, 0, 100);
    public bool ToggleMute() => true;
    public void MediaPlayPause() { }
    public void MediaNext() { }
    public void MediaPrevious() { }
    public int GetBrightnessPercent() => 80;
    public int AdjustBrightness(int deltaPercent) => Math.Clamp(80 + deltaPercent, 0, 100);
    public bool SendShortcut(string shortcut) => true;
    public bool LaunchProcess(string commandOrPath) => true;
    public bool CopyText(string text) => true;
    public string Execute(ActionType action, string? value, GlobalSettings settings)
    {
        ExecutedActions.Add(action);
        return action.ToString();
    }
}
