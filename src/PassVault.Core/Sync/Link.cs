using System.Threading.Channels;

namespace PassVault.Core.Sync;

/// <summary>
/// The other device, as two plain streams of bytes, one each way: over Bluetooth in the apps, through memory
/// in the tests. The bytes come in as pieces cut anywhere, and are read as if they had never been cut.
/// Nothing is checked here, so nothing that comes in is to be trusted: DESIGN.md, "Sync".
/// </summary>
public abstract class Link : IAsyncDisposable
{
    private readonly Channel<byte[]> _pieces = Channel.CreateUnbounded<byte[]>();
    private byte[] _piece = [];
    private int _used;

    /// <summary>A piece came in. Called by whatever carries the bytes.</summary>
    protected void Received(byte[] piece) => _pieces.Writer.TryWrite(piece);

    /// <summary>No more will come. What came in before can still be read.</summary>
    protected void Gone() => _pieces.Writer.TryComplete(new IOException("The other device is gone."));

    /// <summary>Fails with that IOException as soon as the other device is gone.</summary>
    protected Task UntilGone => _pieces.Reader.Completion;

    /// <summary>
    /// The next bytes, this many. Waits for them until stop. Throws IOException when the other device goes
    /// before it has sent them.
    /// </summary>
    public async Task<byte[]> Read(int count, CancellationToken stop)
    {
        var bytes = new byte[count];
        for (int have = 0; have < count;)
        {
            if (_used == _piece.Length)
            {
                await _pieces.Reader.WaitToReadAsync(stop);
                _pieces.Reader.TryRead(out var next);
                (_piece, _used) = (next!, 0);
            }
            int fits = Math.Min(count - have, _piece.Length - _used);
            Array.Copy(_piece, _used, bytes, have, fits);
            _used += fits;
            have += fits;
        }
        return bytes;
    }

    /// <summary>For a computer, which finds the phone first. Throws IOException when the phone cannot be reached.</summary>
    public virtual Task Connect(CancellationToken stop) => Task.CompletedTask;

    /// <summary>Done when the other device has the bytes. Throws IOException when it is gone.</summary>
    public abstract Task Send(byte[] bytes, CancellationToken stop);

    /// <summary>Ends it, for both sides.</summary>
    public abstract ValueTask DisposeAsync();
}
