using System.ComponentModel;
using System.Windows;

namespace GCraft.App.Views;

internal partial class UpdateWindow : Window
{
    private const string ProgressLabel = "Descargando actualización…";
    private bool finished;

    internal UpdateWindow()
    {
        InitializeComponent();
        UpdateLabel.Text = ProgressLabel;
    }

    internal void SetProgress(int percent)
    {
        if (finished) return;
        UpdateProgress.IsIndeterminate = false;
        UpdateProgress.Value = Math.Clamp(percent, 0, 100);
        UpdateLabel.Text = $"{ProgressLabel} {UpdateProgress.Value:0} %";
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
