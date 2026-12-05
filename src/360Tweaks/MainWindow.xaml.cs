using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using _360Tweaks.Models;
using _360Tweaks.Services;

namespace _360Tweaks;

public partial class MainWindow : Window
{
    private readonly ActivityLog _activityLog = new();
    private readonly PowerPlanService _powerPlanService;
    private string? _lastPowerPlanBackupId;

    public MainWindow()
    {
        InitializeComponent();
        _powerPlanService = new PowerPlanService(_activityLog);
        TweakCount.Text = TweakCatalog.All.Count.ToString();
        RefreshTweaks();
        _ = _activityLog.WriteAsync("ApplicationStarted", "Success", $"Version 0.3.0 on {Environment.OSVersion}");
    }

    private void Navigate_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string page }) ShowPage(page);
    }

    private void OpenTweaks_Click(object sender, RoutedEventArgs e) => ShowPage("Tweaks");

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
            "Restore" => "Restore & history", "Settings" => "Settings", _ => page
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
