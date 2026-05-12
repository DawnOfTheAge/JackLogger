using System.Windows.Input;

namespace JackLogger.Helpers;

/// <summary>A lightweight <see cref="ICommand"/> implementation backed by delegates.</summary>
public sealed class RelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Func<object?, bool>? _canExecute;

    /// <summary>Creates a command that always executes.</summary>
    public RelayCommand(Action execute) : this(_ => execute(), null) { }

    /// <summary>Creates a command with an optional can-execute predicate.</summary>
    public RelayCommand(Action execute, Func<bool> canExecute)
        : this(_ => execute(), _ => canExecute()) { }

    /// <summary>Creates a command that receives the command parameter.</summary>
    public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
    {
        _execute    = execute;
        _canExecute = canExecute;
    }

    /// <inheritdoc/>
    public event EventHandler? CanExecuteChanged
    {
        add    => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    /// <inheritdoc/>
    public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;

    /// <inheritdoc/>
    public void Execute(object? parameter) => _execute(parameter);

    /// <summary>Manually invalidates <see cref="CanExecute"/> to force re-evaluation.</summary>
    public void RaiseCanExecuteChanged() => CommandManager.InvalidateRequerySuggested();
}
