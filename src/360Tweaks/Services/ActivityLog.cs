using System.IO;
using System.Text.Json;

namespace _360Tweaks.Services;

public sealed class ActivityLog
{
    private readonly string _directory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "360Tweaks", "Logs");

    public async Task WriteAsync(string action, string outcome, string details, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, $"activity-{DateTime.Now:yyyy-MM}.jsonl");
        var entry = new
        {
            TimestampUtc = DateTime.UtcNow,
            Action = action,
            Outcome = outcome,
            Details = details
        };
        await File.AppendAllTextAsync(path, JsonSerializer.Serialize(entry) + Environment.NewLine, cancellationToken);
    }

    public string LogDirectory => _directory;
}
