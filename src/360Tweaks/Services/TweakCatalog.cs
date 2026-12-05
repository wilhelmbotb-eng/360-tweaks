using _360Tweaks.Models;
namespace _360Tweaks.Services;
public static class TweakCatalog
{
    // An entry stays unavailable until apply, verification and rollback are implemented and tested.
    public static IReadOnlyList<TweakDefinition> All { get; } =
    [
        new("windows-game-mode","Windows Game Mode","Gaming","Review the Windows Game Mode setting before changing it.","May help Windows prioritise the active game on supported systems.",TweakRisk.Low,false,false,"Detection and reversible apply are planned."),
        new("power-plan","Power plan","Power","Inspect the active Windows power plan and available plans.","Helps select a plan appropriate for the device.",TweakRisk.Low,false,false,"Read-only power-plan detection is planned."),
        new("startup-apps","Startup applications","System","Review applications configured to launch when you sign in.","Can reduce unnecessary background startup activity.",TweakRisk.Moderate,false,false,"Inventory is planned; apps will never be disabled automatically."),
        new("temporary-files","Temporary files","Storage","Identify eligible temporary files before cleanup.","May recover storage space after review.",TweakRisk.Moderate,false,false,"Scan and selective cleanup are planned."),
        new("network-adapter","Network adapter overview","Network","Inspect network adapter configuration and link information.","Helps diagnose connection and latency problems.",TweakRisk.Low,false,false,"Read-only diagnostics are planned."),
        new("visual-effects","Windows visual effects","System","Review selected visual effects and accessibility implications.","Can reduce animation overhead on some systems.",TweakRisk.Moderate,false,false,"Per-setting backup and rollback are required."),
        new("delivery-optimization","Delivery Optimization","Network","Review Windows peer-to-peer update delivery settings.","May reduce unwanted background network use in some setups.",TweakRisk.Moderate,false,false,"Windows-version-aware implementation is planned."),
        new("game-bar","Xbox Game Bar","Gaming","Review Game Bar capture and overlay settings.","Lets users control background capture features.",TweakRisk.Low,false,false,"Detection and exact setting rollback are planned.")
    ];
    public static IEnumerable<TweakDefinition> ForCategory(string category) => category == "All" ? All : All.Where(t => t.Category == category);
}
