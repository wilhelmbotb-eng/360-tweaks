namespace _360Tweaks.Models;
public enum TweakRisk { Low, Moderate, Advanced }
public sealed record TweakDefinition(string Id, string Name, string Category, string Description, string Benefit, TweakRisk Risk, bool RequiresAdministrator, bool IsImplemented, string StatusNote);
