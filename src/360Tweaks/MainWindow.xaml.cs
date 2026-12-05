using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Text.Json;
using Microsoft.Win32;
using _360Tweaks.Models;
using _360Tweaks.Services;

namespace _360Tweaks;

public partial class MainWindow : Window
{
    private readonly ActivityLog _activityLog = new();
    private readonly PowerPlanService _powerPlanService;
    private readonly MaintenanceService _maintenanceService = new();
    private readonly RegistryChangeService _registryChangeService;
    private readonly Dictionary<string, string> _registryBackups = new(StringComparer.OrdinalIgnoreCase);
    private TextBlock? _toolOutput;
    private string? _lastPowerPlanBackupId;

    public MainWindow()
    {
        InitializeComponent();
        _powerPlanService = new PowerPlanService(_activityLog);
        _registryChangeService = new RegistryChangeService(_activityLog);
        TweakCount.Text = TweakCatalog.All.Count.ToString();
        RefreshTweaks();
        _ = _activityLog.WriteAsync("ApplicationStarted", "Success", $"Version 0.3.0 on {Environment.OSVersion}");
    }

    private void Navigate_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string page }) ShowPage(page);
    }

    private void OpenTweaks_Click(object sender, RoutedEventArgs e) => ShowPage("Tweaks");


    private async void ReviewTweak_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string id }) return;
        var tweak = TweakCatalog.All.FirstOrDefault(item => item.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
        if (tweak is null) return;

        if (id == "power-plan") { ShowPage("Power"); return; }
        if (id == "startup-apps") { ShowPage("Startup"); return; }
        if (id == "temporary-files") { ShowPage("Cleaner"); return; }

        var request = id switch
        {
            "windows-game-mode" => new RegistryChangeRequest(
                tweak.Name, tweak.Description, RegistryHiveTarget.CurrentUser,
                @"Software\Microsoft\GameBar", "AutoGameModeEnabled", RegistryValueKind.DWord, 1),
            "visual-effects" => new RegistryChangeRequest(
                tweak.Name, tweak.Description, RegistryHiveTarget.CurrentUser,
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting", RegistryValueKind.DWord, 2),
            "game-bar" => new RegistryChangeRequest(
                tweak.Name, tweak.Description, RegistryHiveTarget.CurrentUser,
                @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", RegistryValueKind.DWord, 0),
            "transparency-effects" => new RegistryChangeRequest(
                tweak.Name, tweak.Description, RegistryHiveTarget.CurrentUser,
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", RegistryValueKind.DWord, 0),
            "window-animations" => new RegistryChangeRequest(
                tweak.Name, tweak.Description, RegistryHiveTarget.CurrentUser,
                @"Control Panel\Desktop\WindowMetrics", "MinAnimate", RegistryValueKind.String, "0"),
            "file-extensions" => new RegistryChangeRequest(
                tweak.Name, tweak.Description, RegistryHiveTarget.CurrentUser,
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideFileExt", RegistryValueKind.DWord, 0),
            "hidden-files" => new RegistryChangeRequest(
                tweak.Name, tweak.Description, RegistryHiveTarget.CurrentUser,
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Hidden", RegistryValueKind.DWord, 1),
            "mouse-acceleration" => new RegistryChangeRequest(
                tweak.Name, tweak.Description, RegistryHiveTarget.CurrentUser,
                @"Control Panel\Mouse", "MouseSpeed", RegistryValueKind.String, "0"),
            "dark-mode" => new RegistryChangeRequest(
                tweak.Name, tweak.Description, RegistryHiveTarget.CurrentUser,
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", RegistryValueKind.DWord, 0),
            "taskbar-widgets" => new RegistryChangeRequest(
                tweak.Name, tweak.Description, RegistryHiveTarget.CurrentUser,
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarDa", RegistryValueKind.DWord, 0),
            "suggested-content" => new RegistryChangeRequest(
                tweak.Name, tweak.Description, RegistryHiveTarget.CurrentUser,
                @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SystemPaneSuggestionsEnabled", RegistryValueKind.DWord, 0),
            _ => null
        };

        if (request is null)
        {
            MessageBox.Show("This entry is not connected to an apply action yet.", "360 Tweaks", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (_registryBackups.TryGetValue(id, out var existingBackup))
        {
            var revert = MessageBox.Show($"A backup exists for '{tweak.Name}'. Restore the original setting now?", "Revert tweak", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (revert != MessageBoxResult.Yes) return;
            var restored = await _registryChangeService.RevertAsync(existingBackup);
            MessageBox.Show(restored.Message, "360 Tweaks", MessageBoxButton.OK,
                restored.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
            if (restored.Success) _registryBackups.Remove(id);
            return;
        }

        var preview = _registryChangeService.Preview(request);
        if (!preview.IsValid)
        {
            MessageBox.Show(preview.Message, "Tweak unavailable", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var confirm = MessageBox.Show(
            $"{tweak.Description}\n\nCurrent value: {preview.CurrentValue}\nProposed value: {preview.ProposedValue}\nRisk: {tweak.Risk}\n\nNo change has been made yet. Apply this setting and save the original value for rollback?",
            $"Review {tweak.Name}", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes) return;

        var result = await _registryChangeService.ApplyAsync(request);
        if (result.Success && result.BackupId is not null)
            _registryBackups[id] = result.BackupId;
        MessageBox.Show(result.Message, "360 Tweaks", MessageBoxButton.OK,
            result.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private void ShowPage(string page)
    {
        OverviewPage.Visibility = page == "Overview" ? Visibility.Visible : Visibility.Collapsed;
        TweaksPage.Visibility = page == "Tweaks" ? Visibility.Visible : Visibility.Collapsed;
        PowerPage.Visibility = page == "Power" ? Visibility.Visible : Visibility.Collapsed;
        PlaceholderPage.Visibility = page is "Overview" or "Tweaks" or "Power" ? Visibility.Collapsed : Visibility.Visible;
        PageTitle.Text = page switch
        {
            "Overview" => "Overview", "Tweaks" => "Tweak catalogue",
            "System" => "System information", "Power" => "Power plans",
            "Restore" => "Restore & history", "Startup" => "Startup manager", "Cleaner" => "System cleaner",
            "Network" => "Network tools", "Services" => "Service manager", "Debloat" => "Debloat",
            "Drivers" => "Driver centre", "Gaming" => "Gaming profiles", "Benchmark" => "Benchmark",
            "Repair" => "Windows repair", "Settings" => "Settings", _ => page
        };

        if (page == "Power")
        {
            _ = LoadPowerPlansAsync();
            return;
        }

        PlaceholderTitle.Text = PageTitle.Text;
        PlaceholderBody.Children.Clear();

        if (page == "System")
        {
            PlaceholderDescription.Text = "Live information captured directly from this Windows device. No sample readings are used.";
            try
            {
                var snapshot = SystemInfoService.Capture();
                AddInfoCard("PROCESSOR", snapshot.Processor, $"{snapshot.LogicalProcessors} logical processors");
                AddInfoCard("MEMORY", snapshot.TotalMemoryGb > 0 ? $"{snapshot.TotalMemoryGb:N1} GB installed" : "Unavailable",
                    snapshot.TotalMemoryGb > 0 ? $"{snapshot.AvailableMemoryGb:N1} GB currently available" : "Windows memory query did not return data");
                AddInfoCard("SYSTEM DRIVE", snapshot.SystemDrive,
                    $"{snapshot.DriveFreeGb:N1} GB free of {snapshot.DriveTotalGb:N1} GB");
                AddInfoCard("WINDOWS", snapshot.OperatingSystem, $"{(snapshot.Is64Bit ? "64-bit" : "32-bit")} operating system");
                AddInfoCard("DEVICE", snapshot.DeviceName, $"Captured {snapshot.CapturedAt:dd MMM yyyy, HH:mm:ss}");
                _ = _activityLog.WriteAsync("SystemSnapshot", "Success", $"Captured system details for {snapshot.DeviceName}");
            }
            catch (Exception ex)
            {
                PlaceholderBody.Children.Add(new TextBlock
                {
                    Text = $"System information could not be read: {ex.Message}",
                    Foreground = Brushes.Salmon,
                    TextWrapping = TextWrapping.Wrap
                });
                _ = _activityLog.WriteAsync("SystemSnapshot", "Failed", ex.Message);
            }
        }
        else if (page is "Startup" or "Cleaner" or "Network" or "Services" or "Debloat" or "Drivers" or "Gaming" or "Benchmark" or "Repair" or "Restore")
        {
            BuildToolPage(page);
        }
        else
        {
            PlaceholderDescription.Text = page switch
            {
                "Restore" => "Review restore points, backups and the history of changes made by 360 Tweaks.",
                "Settings" => "Application preferences, update settings and diagnostics.",
                _ => "This workspace is being built."
            };
            PlaceholderBody.Children.Add(new Border
            {
                Background = (Brush)FindResource("PanelBrush"),
                BorderBrush = (Brush)FindResource("LineBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(20),
                Child = new TextBlock
                {
                    Text = "This section is not connected to system-changing operations yet. No fake controls or sample system readings are shown.",
                    Foreground = new SolidColorBrush(Color.FromRgb(184, 192, 199)),
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap
                }
            });
        }
    }

    private async Task LoadPowerPlansAsync()
    {
        PowerPlanStatus.Text = "Detecting power plans on this device...";
        try
        {
            var plans = await _powerPlanService.GetPlansAsync();
            PowerPlanSelector.ItemsSource = plans;
            PowerPlanSelector.SelectedItem = plans.FirstOrDefault(plan => plan.IsActive);
            var active = plans.FirstOrDefault(plan => plan.IsActive);
            PowerPlanStatus.Text = active is null
                ? "Windows did not identify an active plan."
                : $"Active plan: {active.Name}";
            if (plans.Count == 0)
                PowerPlanOperationMessage.Text = "No power schemes were returned by Windows.";
        }
        catch (Exception ex)
        {
            PowerPlanStatus.Text = $"Power plans could not be read: {ex.Message}";
        }
    }

    private async void ActivatePowerPlan_Click(object sender, RoutedEventArgs e)
    {
        if (PowerPlanSelector.SelectedItem is not PowerPlanOption plan)
        {
            PowerPlanOperationMessage.Text = "Select a power plan first.";
            return;
        }

        var confirm = MessageBox.Show(
            $"Switch Windows to '{plan.Name}'? This can affect power use, temperatures, fan noise and battery runtime. The previous plan will be saved for rollback.",
            "Confirm power plan change",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes)
            return;

        PowerPlanOperationMessage.Text = "Applying and verifying the selected power plan...";
        var result = await _powerPlanService.SetActivePlanAsync(plan.Id);
        PowerPlanOperationMessage.Text = result.Message;
        if (result.Success && result.BackupId is not null)
        {
            _lastPowerPlanBackupId = result.BackupId;
            RevertPowerPlanButton.IsEnabled = true;
        }
        await LoadPowerPlansAsync();
    }

    private async void RevertPowerPlan_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_lastPowerPlanBackupId))
            return;

        PowerPlanOperationMessage.Text = "Restoring the previous power plan...";
        var result = await _powerPlanService.RestorePreviousPlanAsync(_lastPowerPlanBackupId);
        PowerPlanOperationMessage.Text = result.Message;
        if (result.Success)
        {
            _lastPowerPlanBackupId = null;
            RevertPowerPlanButton.IsEnabled = false;
        }
        await LoadPowerPlansAsync();
    }

    private async void RefreshPowerPlans_Click(object sender, RoutedEventArgs e) => await LoadPowerPlansAsync();

    private void BuildToolPage(string page)
    {
        PlaceholderBody.Children.Clear();
        _toolOutput = null;
        PlaceholderDescription.Text = page switch
        {
            "Startup" => "Review applications that launch for your Windows account. Disabling an entry saves a backup so it can be restored.",
            "Cleaner" => "Review old files in your user temporary folder. Files younger than 24 hours and files outside this folder are never selected.",
            "Network" => "Run low-risk network diagnostics and refresh the Windows DNS resolver cache.",
            "Services" => "Inspect Windows services and their current state. This inventory is read-only; no services are disabled automatically.",
            "Debloat" => "Inspect installed Microsoft Store app packages. Removal is not automatic; review each package before deciding what to do.",
            "Drivers" => "Detect devices Windows reports with problems and open Device Manager. Driver downloads should come from Windows Update or the hardware manufacturer.",
            "Gaming" => "Open Windows Game Mode settings and choose a power plan suited to your device. 360 does not promise a fixed FPS increase.",
            "Benchmark" => "Run the built-in Windows CPU compression assessment. Close heavy applications first and compare results on the same PC.",
            "Repair" => "Run built-in Windows integrity checks. These tools can take time and require administrator approval.",
            "Restore" => "Create a Windows restore point before making major system changes and review 360 Tweaks activity records.",
            _ => "Windows maintenance tools."
        };

        switch (page)
        {
            case "Startup":
                AddToolButton("Refresh startup entries", () => { ShowPage("Startup"); return Task.CompletedTask; });
                RenderStartupEntries();
                break;
            case "Cleaner":
                var preview = _maintenanceService.PreviewUserTempCleanup();
                AddInfoCard("USER TEMP FOLDER", preview.Folder, $"{preview.FileCount:N0} files older than 24 hours • {FormatBytes(preview.Bytes)} eligible");
                AddToolButton("Scan again", () =>
                {
                    var p = _maintenanceService.PreviewUserTempCleanup();
                    SetToolOutput($"Scan complete: {p.FileCount:N0} files, {FormatBytes(p.Bytes)} eligible in {p.Folder}");
                    return Task.CompletedTask;
                });
                AddToolButton("Clean selected temporary files", () =>
                {
                    var confirm = MessageBox.Show("Delete files older than 24 hours from your user temporary folder? Files in use will be skipped.", "Confirm temporary file cleanup", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                    if (confirm != MessageBoxResult.Yes) return Task.CompletedTask;
                    var result = _maintenanceService.CleanUserTempFiles();
                    SetToolOutput(result.Message);
                    return Task.CompletedTask;
                });
                break;
            case "Network":
                AddToolButton("Flush DNS cache", async () => ShowToolResult(await _maintenanceService.FlushDnsAsync()));
                AddToolButton("Open Windows network settings", () => OpenUri("ms-settings:network-status"));
                break;
            case "Services":
                AddToolButton("Scan Windows services", async () =>
                {
                    var result = await _maintenanceService.GetServiceInventoryAsync();
                    ShowToolResult(result);
                });
                break;
            case "Debloat":
                AddToolButton("Scan installed Store apps", async () =>
                {
                    var result = await _maintenanceService.GetInstalledAppsAsync();
                    ShowToolResult(result);
                    if (result.Success) RenderInstalledApps(result.Output);
                });
                break;
            case "Drivers":
                AddToolButton("Scan devices with problems", async () => ShowToolResult(await _maintenanceService.GetProblemDevicesAsync()));
                AddToolButton("Open Device Manager", () => { ShowToolResult(_maintenanceService.OpenDeviceManager()); return Task.CompletedTask; });
                break;
            case "Gaming":
                AddToolButton("Open Windows Game Mode settings", () => { ShowToolResult(_maintenanceService.OpenWindowsGameMode()); return Task.CompletedTask; });
                AddToolButton("Manage Windows power plans", () => { ShowPage("Power"); return Task.CompletedTask; });
                break;
            case "Benchmark":
                AddToolButton("Run CPU compression assessment", async () =>
                {
                    SetToolOutput("Running WinSAT CPU compression assessment. This may take up to two minutes...");
                    ShowToolResult(await _maintenanceService.RunCpuBenchmarkAsync());
                });
                break;
            case "Restore":
                AddToolButton("Create Windows restore point", () =>
                {
                    var confirm = MessageBox.Show("Create a Windows restore point now? Windows may require administrator approval and System Protection must be enabled.", "Create restore point", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                    if (confirm == MessageBoxResult.Yes) ShowToolResult(_maintenanceService.CreateSystemRestorePoint());
                    return Task.CompletedTask;
                });
                AddToolButton("Open System Protection settings", () => { ShowToolResult(_maintenanceService.OpenSystemProtection()); return Task.CompletedTask; });
                AddInfoCard("ACTIVITY LOGS", _activityLog.LogDirectory, "Local JSONL records of operations performed by 360 Tweaks.");
                try
                {
                    foreach (var log in Directory.Exists(_activityLog.LogDirectory)
                        ? Directory.GetFiles(_activityLog.LogDirectory, "activity-*.jsonl").OrderByDescending(x => x).Take(6)
                        : Array.Empty<string>())
                        AddInfoCard("ACTIVITY FILE", Path.GetFileName(log), new FileInfo(log).Length.ToString("N0") + " bytes");
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    AddInfoCard("ACTIVITY LOGS", "Unavailable", ex.Message);
                }
                break;
            case "Repair":
                AddToolButton("Run System File Checker (SFC)", () =>
                {
                    var confirm = MessageBox.Show("SFC scans protected Windows system files and attempts repairs. It may take several minutes. Continue?", "Confirm SFC scan", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                    if (confirm == MessageBoxResult.Yes) ShowToolResult(_maintenanceService.LaunchElevatedRepair(" /scannow"));
                    return Task.CompletedTask;
                });
                AddToolButton("Run DISM component repair", () =>
                {
                    var confirm = MessageBox.Show("DISM checks and repairs the Windows component store and may use Windows Update. It can take a long time. Continue?", "Confirm DISM repair", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                    if (confirm == MessageBoxResult.Yes) ShowToolResult(_maintenanceService.LaunchElevatedRepair(" /Online /Cleanup-Image /RestoreHealth"));
                    return Task.CompletedTask;
                });
                break;
        }
        var outputCard = new Border
        {
            Background = (Brush)FindResource("PanelBrush"), BorderBrush = (Brush)FindResource("LineBrush"),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9),
            Padding = new Thickness(16), Margin = new Thickness(0, 16, 0, 0)
        };
        var outputStack = new StackPanel();
        outputStack.Children.Add(new TextBlock { Text = "ACTIVITY / RESULTS", FontSize = 10, Foreground = (Brush)FindResource("MutedBrush") });
        _toolOutput = new TextBlock { Text = "Ready. Choose an action above.", FontSize = 12, Foreground = Brushes.Gainsboro, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
        outputStack.Children.Add(_toolOutput);
        outputCard.Child = outputStack;
        PlaceholderBody.Children.Add(outputCard);
    }

    private void RenderStartupEntries()
    {
        if (_toolOutput is not null) _toolOutput.Text = "Startup entries are listed below. Only current-user Run entries can be disabled.";
        var entries = _maintenanceService.GetStartupEntries();
        foreach (var entry in entries)
        {
            var card = new Border
            {
                Background = (Brush)FindResource("PanelBrush"), BorderBrush = (Brush)FindResource("LineBrush"),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14), Margin = new Thickness(0, 0, 0, 8)
            };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var stack = new StackPanel();
            stack.Children.Add(new TextBlock { Text = entry.Name, FontSize = 13, FontWeight = FontWeights.SemiBold });
            stack.Children.Add(new TextBlock { Text = entry.Command, FontSize = 10, Foreground = (Brush)FindResource("MutedBrush"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 12, 0) });
            grid.Children.Add(stack);
            var button = new Button { Content = "Disable", VerticalAlignment = VerticalAlignment.Center, IsEnabled = entry.CanManage, Margin = new Thickness(8, 0, 0, 0) };
            button.Click += (_, _) =>
            {
                var confirm = MessageBox.Show($"Disable '{entry.Name}' from starting automatically? A backup will be saved.", "Confirm startup change", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (confirm != MessageBoxResult.Yes) return;
                var result = _maintenanceService.DisableStartupEntry(entry);
                SetToolOutput(result.Message);
                ShowPage("Startup");
            };
            Grid.SetColumn(button, 1);
            grid.Children.Add(button);
            card.Child = grid;
            PlaceholderBody.Children.Add(card);
        }
        if (entries.Count == 0)
            AddInfoCard("STARTUP ENTRIES", "No current-user Run entries found", "This does not include every startup mechanism in Windows.");
        var backups = _maintenanceService.GetDisabledStartupEntries();
        if (backups.Count > 0)
        {
            AddInfoCard("SAVED STARTUP BACKUPS", string.Join(", ", backups), "Restore a previously disabled entry using the button below.");
            foreach (var name in backups)
                AddToolButton($"Restore {name}", () =>
                {
                    var result = _maintenanceService.RestoreStartupEntry(name);
                    SetToolOutput(result.Message);
                    ShowPage("Startup");
                    return Task.CompletedTask;
                });
        }
    }


    private void RenderInstalledApps(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            IEnumerable<JsonElement> packages = document.RootElement.ValueKind == JsonValueKind.Array
                ? document.RootElement.EnumerateArray().ToArray()
                : document.RootElement.ValueKind == JsonValueKind.Object ? new[] { document.RootElement } : Enumerable.Empty<JsonElement>();
            var count = 0;
            foreach (var package in packages)
            {
                if (!package.TryGetProperty("Name", out var nameElement) ||
                    !package.TryGetProperty("PackageFullName", out var fullNameElement)) continue;
                var name = nameElement.GetString() ?? "Unknown app";
                var fullName = fullNameElement.GetString() ?? "";
                if (string.IsNullOrWhiteSpace(fullName)) continue;
                count++;
                var card = new Border
                {
                    Background = (Brush)FindResource("PanelBrush"), BorderBrush = (Brush)FindResource("LineBrush"),
                    BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(14), Margin = new Thickness(0, 0, 0, 8)
                };
                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition());
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var stack = new StackPanel();
                stack.Children.Add(new TextBlock { Text = name, FontSize = 13, FontWeight = FontWeights.SemiBold });
                stack.Children.Add(new TextBlock { Text = fullName, FontSize = 9, Foreground = (Brush)FindResource("MutedBrush"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 10, 0) });
                grid.Children.Add(stack);
                var remove = new Button { Content = "Uninstall", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
                remove.Click += async (_, _) =>
                {
                    var confirm = MessageBox.Show($"Uninstall '{name}' for the current Windows user? This may remove app data and cannot always be undone.", "Confirm app removal", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                    if (confirm != MessageBoxResult.Yes) return;
                    remove.IsEnabled = false;
                    var result = await _maintenanceService.RemoveInstalledAppAsync(fullName);
                    ShowToolResult(result);
                    if (result.Success) ShowPage("Debloat");
                    else remove.IsEnabled = true;
                };
                Grid.SetColumn(remove, 1);
                grid.Children.Add(remove);
                card.Child = grid;
                PlaceholderBody.Children.Insert(Math.Max(0, PlaceholderBody.Children.Count - 1), card);
            }
            SetToolOutput($"Found {count} installed app package(s) for the current user. Review carefully before uninstalling.");
        }
        catch (JsonException ex)
        {
            SetToolOutput($"The installed-app scan returned data that could not be read: {ex.Message}");
        }
    }

    private void AddToolButton(string label, Func<Task> action)
    {
        var button = new Button { Content = label, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 9), MinWidth = 210 };
        button.Click += async (_, _) =>
        {
            button.IsEnabled = false;
            try { await action(); }
            catch (Exception ex) { SetToolOutput(ex.Message); }
            finally { button.IsEnabled = true; }
        };
        PlaceholderBody.Children.Add(button);
    }

    private void ShowToolResult(ToolResult result)
    {
        SetToolOutput(result.Message + (string.IsNullOrWhiteSpace(result.Output) ? "" : Environment.NewLine + Environment.NewLine + result.Output));
        _ = _activityLog.WriteAsync("MaintenanceTool", result.Success ? "Success" : "Failed", result.Message);
    }

    private void SetToolOutput(string message)
    {
        if (_toolOutput is not null) _toolOutput.Text = message;
    }

    private static string FormatBytes(long bytes) => bytes >= 1024L * 1024 * 1024
        ? $"{bytes / 1024d / 1024 / 1024:N2} GB"
        : bytes >= 1024L * 1024 ? $"{bytes / 1024d / 1024:N1} MB" : $"{bytes:N0} bytes";

    private static Task OpenUri(string uri)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { MessageBox.Show(ex.Message); }
        return Task.CompletedTask;
    }

    private void AddInfoCard(string label, string value, string detail)
    {
        var card = new Border
        {
            Background = (Brush)FindResource("PanelBrush"),
            BorderBrush = (Brush)FindResource("LineBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(18),
            Margin = new Thickness(0, 0, 0, 10)
        };
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = label, FontSize = 10, Foreground = (Brush)FindResource("MutedBrush") });
        stack.Children.Add(new TextBlock { Text = value, FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 7, 0, 3), TextWrapping = TextWrapping.Wrap });
        stack.Children.Add(new TextBlock { Text = detail, FontSize = 11, Foreground = (Brush)FindResource("MutedBrush"), TextWrapping = TextWrapping.Wrap });
        card.Child = stack;
        PlaceholderBody.Children.Add(card);
    }

    private void CategoryFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsInitialized) RefreshTweaks();
    }

    private void RefreshTweaks()
    {
        var selected = (CategoryFilter.SelectedItem as ComboBoxItem)?.Content?.ToString();
        var category = selected == "All categories" || string.IsNullOrWhiteSpace(selected) ? "All" : selected;
        TweakList.ItemsSource = TweakCatalog.ForCategory(category).ToList();
    }
}
