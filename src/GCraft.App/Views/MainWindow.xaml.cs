using System.Windows;

namespace GCraft.App.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        PlayerName.IsEnabledChanged += (_, _) => FocusName();
        PlayerName.IsVisibleChanged += (_, _) => FocusName();
        Loaded += (_, _) => FocusName();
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
