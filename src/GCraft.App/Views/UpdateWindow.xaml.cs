using System.ComponentModel;
using System.Windows;

namespace GCraft.App.Views;

internal partial class UpdateWindow : Window
{
    private bool finished;

    internal UpdateWindow() => InitializeComponent();

    internal void SetProgress(int percent)
    {
        if (finished) return;
        UpdateProgress.IsIndeterminate = false;
        UpdateProgress.Value = Math.Clamp(percent, 0, 100);
        UpdateLabel.Text = $"Actualizando… {UpdateProgress.Value:0} %";
    }

    internal void Complete()
    {
        finished = true;
        Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        e.Cancel = !finished;
        base.OnClosing(e);
    }
}
