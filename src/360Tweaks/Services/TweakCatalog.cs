using _360Tweaks.Models;
namespace _360Tweaks.Services;
public static class TweakCatalog
{
    // An entry stays unavailable until apply, verification and rollback are implemented and tested.
    public static IReadOnlyList<TweakDefinition> All { get; } =
    [
        new("windows-game-mode","Windows Game Mode","Gaming","Enable automatic Windows Game Mode for supported games.","Lets Windows apply its built-in Game Mode behaviour when supported.",TweakRisk.Low,false,true,"Ready • HKCU registry value with backup and rollback."),
        new("power-plan","Power plan","Power","Inspect and switch Windows power plans.","Select a plan appropriate for the device and workload.",TweakRisk.Low,false,true,"Ready • use the Power plans workspace with previous-plan rollback."),
        new("startup-apps","Startup applications","System","Review and manage current-user startup entries.","Can reduce unnecessary background startup activity.",TweakRisk.Moderate,false,true,"Ready • current-user entries only; each disabled item is backed up."),
        new("temporary-files","Temporary files","Storage","Preview and clean old files in your user temp folder.","May recover storage space after review.",TweakRisk.Moderate,false,true,"Ready • only top-level files older than 24 hours are eligible."),
        new("network-adapter","Network adapter overview","Network","Inspect network adapter configuration and link information.","Helps diagnose connection and latency problems.",TweakRisk.Low,false,false,"Read-only diagnostics are planned."),
        new("visual-effects","Windows visual effects","System","Set Windows visual effects to the performance preset.","May reduce some visual effects; animations and appearance can change.",TweakRisk.Moderate,false,true,"Ready • HKCU preset with original value backup and rollback."),
        new("delivery-optimization","Delivery Optimization","Network","Review Windows peer-to-peer update delivery settings.","May reduce unwanted background network use in some setups.",TweakRisk.Moderate,false,false,"Windows-version-aware implementation is planned."),
        new("game-bar","Xbox Game Bar capture","Gaming","Disable the current-user Game DVR capture setting.","Stops this Windows capture setting; Xbox Game Bar features may change.",TweakRisk.Low,false,true,"Ready • HKCU value with original value backup and rollback.")
    ];
    public static IEnumerable<TweakDefinition> ForCategory(string category) => category == "All" ? All : All.Where(t => t.Category == category);
}
