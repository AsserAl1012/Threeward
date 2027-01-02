using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using PassVault.Core.Sync;

namespace PassVault.App;

/// <summary>
/// Finds the phone, asks whether it may have the vault, and says how it went. Closing this ends the sync.
/// What goes over the air, and who checks what: DESIGN.md, "Sync".
/// </summary>
public partial class SyncWindow : Window
{
    private readonly byte[] _masterKey;
    private readonly Func<byte[]> _vault;
    private readonly CancellationTokenSource _stop = new();
    private readonly TaskCompletionSource<bool> _allowed = new();

    /// <param name="vault">Reads the vault to send, once that is allowed.</param>
    public SyncWindow(byte[] masterKey, Func<byte[]> vault)
    {
        InitializeComponent();
        TextSize.Apply(this);
        ScreenGuard.Protect(this);
        (_masterKey, _vault) = (masterKey, vault);
        Closed += (_, _) =>
        {
            _stop.Cancel();
            _allowed.TrySetResult(false);
        };
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        DarkTitleBar.Apply(this);
        try
        {
            if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
                throw new IOException("This needs Windows 10 version 2004, or a newer Windows.");
            if (await PretendPhone.Problem() is { } problem) throw new IOException(problem);
            if (await new PhoneSync(PretendPhone.Phones(_masterKey), _masterKey).Run(Say, Allow, _vault, _stop.Token) is { } done)
                End(done, Mood.Good);
        }
        catch (IOException ex)
        {
            End(ex.Message, Mood.Bad);
        }
        catch (OperationCanceledException)
        {
            // This window was closed.
        }
    }

    private void Say(string words)
    {
        Words.Text = words;
        UIElementAutomationPeer.CreatePeerForElement(Words).RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    /// <summary>The name is what the phone says about itself. That yours asks for it right now is what tells it from a stolen one.</summary>
    private Task<bool> Allow(string name)
    {
        Say($"{name} wants to sync. Allow it only if your phone says so now.");
        AllowButton.Visibility = Visibility.Visible;
        Activate();
        return _allowed.Task;
    }

    private void OnAllow(object sender, RoutedEventArgs e)
    {
        AllowButton.Visibility = Visibility.Collapsed;
        _allowed.TrySetResult(true);
    }

    private void End(string words, Mood mood)
    {
        AllowButton.Visibility = Visibility.Collapsed;
        CloseButton.Content = "Close";
        Band.Mood = mood;
        Say(words);
    }
}
