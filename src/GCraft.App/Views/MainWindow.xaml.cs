using System.Windows;
using System.Windows.Threading;

namespace GCraft.App.Views;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer themeTimer = new() { Interval = TimeSpan.FromMinutes(1) };
    private ResourceDictionary? theme;
    private bool isDay;

    public MainWindow()
    {
        InitializeComponent();
        UpdateTheme(DateTime.Now);
        themeTimer.Tick += (_, _) => UpdateTheme(DateTime.Now);
        Loaded += (_, _) => themeTimer.Start();
        Closed += (_, _) => themeTimer.Stop();
        // Dejar espacio alrededor de la ventana también en escritorios de poca altura.
        Height = Math.Max(MinHeight, Math.Min(Height, SystemParameters.WorkArea.Height - 96));
        PlayerName.IsEnabledChanged += (_, _) => FocusName();
        PlayerName.IsVisibleChanged += (_, _) => FocusName();
        Loaded += (_, _) => FocusName();
    }

    internal void UpdateTheme(DateTime localTime)
    {
        var day = localTime.Hour is >= 6 and < 18;
        if (theme is not null && day == isDay) return;

        var assembly = typeof(MainWindow).Assembly.GetName().Name;
        var file = day ? "ThemeDay.xaml" : "ThemeNight.xaml";
        var palette = new ResourceDictionary
        {
            Source = new Uri($"/{assembly};component/Views/{file}", UriKind.Relative)
        };
        var dictionaries = Resources.MergedDictionaries;
        if (theme is null) dictionaries.Add(palette);
        else dictionaries[dictionaries.IndexOf(theme)] = palette;
        theme = palette;
        isDay = day;
    }

    private void CloseWindow(object sender, RoutedEventArgs e) => SystemCommands.CloseWindow(this);

    private void MinimizeWindow(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);

    private void ToggleMaximized(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this);
        else SystemCommands.MaximizeWindow(this);
    }

    private void FocusName()
    {
        if (!PlayerName.IsVisible || !PlayerName.IsEnabled) return;
        Dispatcher.InvokeAsync(() =>
        {
            if (!PlayerName.IsVisible || !PlayerName.IsEnabled) return;
            PlayerName.Focus();
            PlayerName.SelectAll();
        }, System.Windows.Threading.DispatcherPriority.Input);
    }
}
