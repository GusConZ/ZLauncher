using System.Windows.Input;

namespace GCraft.App.ViewModels;

internal sealed class ActionCommand(Func<bool> enabled, Action execute) : ICommand
{
    public event EventHandler? CanExecuteChanged;
    public bool CanExecute(object? parameter) => enabled();
    public void Execute(object? parameter)
    {
        if (enabled()) execute();
    }
    public void Refresh() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
