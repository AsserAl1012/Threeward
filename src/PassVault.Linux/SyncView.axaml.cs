using Avalonia.Controls;
using Avalonia.Interactivity;
using PassVault.Core.Vault;

namespace PassVault.Linux;

/// <summary>
/// Finds the phone, asks whether it may have the vault, and says how it went. Taking this off the screen ends
/// the sync, and a lock does that too. What goes over the air, and who checks what: DESIGN.md, "Sync".
/// </summary>
public partial class SyncView : UserControl
{
    private readonly CancellationTokenSource _stop = new();
    private readonly TaskCompletionSource<bool> _allowed = new();

    public event Action? Closed;

    /// <summary>For Avalonia's loader and designer only.</summary>
    public SyncView() => InitializeComponent();

    public SyncView(OpenVault vault) : this()
    {
        DetachedFromVisualTree += (_, _) =>
        {
            _stop.Cancel();
            _allowed.TrySetResult(false);
        };
        Run(vault);
    }

    private async void Run(OpenVault vault)
    {
        try
        {
            if (await BluetoothLink.Problem() is { } problem) throw new IOException(problem);
            if (await vault.Sync(BluetoothLink.Phones(), words => Words.Text = words, Allow, _stop.Token) is { } done) End(done);
        }
        catch (IOException ex)
        {
            End(ex.Message, bad: true);
        }
        catch (OperationCanceledException)
        {
            // This was closed.
        }
    }

    /// <summary>The name is what the phone says about itself. That yours asks for it right now is what tells it from a stolen one.</summary>
    private Task<bool> Allow(string name)
    {
        Words.Text = $"{name} wants to sync. Allow it only if your phone says so now.";
        AllowButton.IsVisible = true;
        return _allowed.Task;
    }

    private void OnAllow(object? sender, RoutedEventArgs e)
    {
        AllowButton.IsVisible = false;
        Words.Focus();   // the button had the keyboard, and it is gone
        _allowed.TrySetResult(true);
    }

    private void End(string words, bool bad = false)
    {
        AllowButton.IsVisible = false;
        CloseButton.Content = "Close";
        Words.Text = words;
        Words.Classes.Set("Bad", bad);
    }

    private void OnClose(object? sender, RoutedEventArgs e) => Closed?.Invoke();
}
