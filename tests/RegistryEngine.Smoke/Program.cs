using Microsoft.Win32;
using _360Tweaks.Models;
using _360Tweaks.Services;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var powerPlans = await new PowerPlanService().GetPlansAsync();
Require(powerPlans.Count > 0, "Windows did not return any power plans.");
Require(powerPlans.Count(plan => plan.IsActive) == 1, "Power plan inventory did not identify exactly one active plan.");

var service = new RegistryChangeService();
var testPath = $@"Software\360Tweaks\SelfTest\{Guid.NewGuid():N}";
var existingPath = $@"Software\360Tweaks\SelfTestExisting\{Guid.NewGuid():N}";
var request = new RegistryChangeRequest(
    "Self-test DWORD",
    "Verifies a reversible user-scope registry transaction.",
    RegistryHiveTarget.CurrentUser,
    testPath,
    "TestFlag",
    RegistryValueKind.DWord,
    1);

try
{
    var preview = service.Preview(request);
    Require(preview.IsValid, $"Preview unexpectedly failed: {preview.Message}");
    using (var before = Registry.CurrentUser.OpenSubKey(testPath))
        Require(before is null, "Preview modified the registry.");

    var applied = await service.ApplyAsync(request);
    Require(applied.Success && !string.IsNullOrWhiteSpace(applied.BackupId),
        $"Apply failed: {applied.Message}");

    using (var key = Registry.CurrentUser.OpenSubKey(testPath))
    {
        Require(key is not null, "Apply did not create the test key.");
        Require((int?)key!.GetValue("TestFlag") == 1, "Applied value did not match.");
    }

    var reverted = await service.RevertAsync(applied.BackupId!);
    Require(reverted.Success, $"Revert failed: {reverted.Message}");
    using (var after = Registry.CurrentUser.OpenSubKey(testPath))
        Require(after is null, "Revert did not remove the key created by the transaction.");

    using (var key = Registry.CurrentUser.CreateSubKey(existingPath))
        key!.SetValue("TestFlag", 0, RegistryValueKind.DWord);

    var updateRequest = request with { SubKey = existingPath, DesiredValue = 1 };
    var update = await service.ApplyAsync(updateRequest);
    Require(update.Success, $"Update transaction failed: {update.Message}");

    var updateRevert = await service.RevertAsync(update.BackupId!);
    Require(updateRevert.Success, $"Update revert failed: {updateRevert.Message}");
    using (var restored = Registry.CurrentUser.OpenSubKey(existingPath))
        Require((int?)restored?.GetValue("TestFlag") == 0, "Revert did not restore the previous DWORD.");

    var invalidRequest = request with { DesiredValue = "not-a-dword" };
    Require(!service.Preview(invalidRequest).IsValid, "Mismatched registry data type was not rejected.");

    var protectedRequest = request with
    {
        Hive = RegistryHiveTarget.LocalMachine,
        SubKey = "SAM"
    };
    Require(!service.Preview(protectedRequest).IsValid, "Protected machine registry path was not rejected.");

    Console.WriteLine("Power plan inventory and registry transaction smoke tests passed.");
}
finally
{
    using var root = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Default);
    root.DeleteSubKeyTree(testPath, throwOnMissingSubKey: false);
    root.DeleteSubKeyTree(existingPath, throwOnMissingSubKey: false);
}
