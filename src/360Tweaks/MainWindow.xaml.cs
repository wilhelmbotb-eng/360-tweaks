using System.Windows;
using System.Windows.Controls;
using _360Tweaks.Models;
using _360Tweaks.Services;
namespace _360Tweaks;
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        TweakCount.Text = TweakCatalog.All.Count.ToString();
        RefreshTweaks();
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
        PlaceholderPage.Visibility = page is "Overview" or "Tweaks" ? Visibility.Collapsed : Visibility.Visible;
        PageTitle.Text = page switch { "Overview"=>"Overview", "Tweaks"=>"Tweak catalogue", "System"=>"System information", "Restore"=>"Restore & history", "Settings"=>"Settings", _=>page };
        PlaceholderTitle.Text = PageTitle.Text;
        PlaceholderDescription.Text = page switch
        {
            "System"=>"Hardware and Windows details will be detected locally. Values will come from the device, not sample data.",
            "Restore"=>"Review restore points, backups and the history of changes made by 360 Tweaks.",
            "Settings"=>"Application preferences, update settings and diagnostics.",
            _=>"This workspace is being built."
        };
    }
    private void CategoryFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsInitialized) RefreshTweaks();
    }
    private void RefreshTweaks()
    {
        var selected = (CategoryFilter.SelectedItem as ComboBoxItem)?.Content?.ToString();
        var category = selected == "All categories" || string.IsNullOrWhiteSpace(selected) ? "All" : selected;
        IEnumerable<TweakDefinition> items = TweakCatalog.ForCategory(category);
        TweakList.ItemsSource = items.ToList();
    }
}
