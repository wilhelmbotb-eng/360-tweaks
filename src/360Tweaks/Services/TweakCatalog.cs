using _360Tweaks.Models;

namespace _360Tweaks.Services;

public static class TweakCatalog
{
    // Only entries with a concrete, reviewed implementation are marked available.
    // Registry-backed entries are current-user settings and use RegistryChangeService
    // for preview, backup, verification and rollback.
    public static IReadOnlyList<TweakDefinition> All { get; } =
    [
        new("windows-game-mode","Windows Game Mode","Gaming","Enable automatic Windows Game Mode for supported games.","Lets Windows apply its built-in Game Mode behaviour when supported.",TweakRisk.Low,false,true,"Ready • current-user setting with backup and rollback."),
        new("game-bar","Xbox Game DVR capture","Gaming","Disable the current-user Game DVR capture setting.","Stops this Windows capture setting; Xbox capture features may change.",TweakRisk.Low,false,true,"Ready • current-user setting with backup and rollback."),
        new("power-plan","Power plan","Power","Inspect and switch Windows power plans.","Choose a plan appropriate for the device and workload.",TweakRisk.Low,false,true,"Ready • use the Power plans workspace with previous-plan rollback."),
        new("startup-apps","Startup applications","System","Review and manage current-user startup entries.","Can reduce unnecessary background startup activity.",TweakRisk.Moderate,false,true,"Ready • current-user entries only; each disabled item is backed up."),
        new("temporary-files","Temporary files","Storage","Preview and clean old files in your user temp folder.","May recover storage space after review.",TweakRisk.Moderate,false,true,"Ready • only top-level files older than 24 hours are eligible."),
        new("visual-effects","Windows visual effects","System","Set Windows visual effects to the performance preset.","May reduce some visual effects; animations and appearance can change.",TweakRisk.Moderate,false,true,"Ready • current-user preset with original value backup and rollback."),
        new("transparency-effects","Transparency effects","Appearance","Turn off Windows transparency effects for the current user.","Removes translucent surfaces; may suit users who prefer a simpler appearance.",TweakRisk.Low,false,true,"Ready • current-user setting with backup and rollback."),
        new("window-animations","Window animations","Appearance","Turn off the classic minimize and maximize animation.","Changes window appearance; sign out or restart Explorer may be needed.",TweakRisk.Low,false,true,"Ready • current-user setting with backup and rollback."),
        new("file-extensions","Show file extensions","File Explorer","Show extensions for known file types in File Explorer.","Makes file types easier to identify and helps avoid misleading filenames.",TweakRisk.Low,false,true,"Ready • current-user Explorer setting with backup and rollback."),
        new("hidden-files","Show hidden files","File Explorer","Show regular hidden files in File Explorer.","Useful for troubleshooting; protected operating-system files remain hidden unless separately enabled.",TweakRisk.Moderate,false,true,"Ready • current-user Explorer setting with backup and rollback."),
        new("mouse-acceleration","Disable mouse acceleration","Input","Turn off Windows pointer acceleration for the current user.","Makes pointer movement less affected by movement speed; personal preference varies.",TweakRisk.Low,false,true,"Ready • current-user mouse settings with backup and rollback."),
        new("dark-mode","Dark mode for apps","Appearance","Enable dark mode for supported apps for the current user.","Changes the colour scheme in supported apps; Windows system surfaces may remain light.",TweakRisk.Low,false,true,"Ready • two current-user settings; each value is backed up individually."),
        new("taskbar-widgets","Taskbar widgets button","Appearance","Hide the Windows taskbar Widgets button.","Removes the Widgets button; the Widgets feature itself remains installed.",TweakRisk.Low,false,true,"Ready • current-user taskbar setting with backup and rollback."),
        new("suggested-content","Windows suggestions","Privacy","Turn off selected Windows tips and suggested-content prompts.","Reduces selected promotional tips and suggestions; not a complete privacy setting.",TweakRisk.Low,false,true,"Ready • current-user content-delivery setting with backup and rollback."),
        new("network-adapter","Network adapter overview","Network","Inspect network adapter configuration and link information.","Helps diagnose connection and latency problems.",TweakRisk.Low,false,false,"Read-only diagnostics are planned."),
        new("delivery-optimization","Delivery Optimization","Network","Review Windows peer-to-peer update delivery settings.","May reduce unwanted background network use in some setups.",TweakRisk.Moderate,false,false,"Windows-version-aware implementation is planned.")
    ];

    public static IEnumerable<TweakDefinition> ForCategory(string category) =>
        category == "All" ? All : All.Where(t => t.Category == category);
}