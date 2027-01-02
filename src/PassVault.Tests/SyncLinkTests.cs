using PassVault.Core.Sync;

namespace PassVault.Tests;

/// <summary>Both ends of a link, in memory. What one sends reaches the other in pieces of this many bytes.</summary>
public sealed class Wire : Link
{
    private readonly int _cut;
    private Wire _other = null!;

    /// <summary>Everything this end has sent.</summary>
    public List<byte> Sent { get; } = [];

    /// <summary>The link drops once this end has sent this many bytes.</summary>
    public int DropsAfter { get; set; } = int.MaxValue;

    /// <summary>This byte of all that this end sends is changed on its way.</summary>
    public int Changes { get; set; } = -1;

    private Wire(int cut) => _cut = cut;

    public static (Wire Computer, Wire Phone) Pair(int cut = 20)
    {
        Wire computer = new(cut), phone = new(cut);
        (computer._other, phone._other) = (phone, computer);
        return (computer, phone);
    }

    public override async Task Send(byte[] bytes, CancellationToken stop)
    {
        if (Sent.Count + bytes.Length > DropsAfter)
        {
            await DisposeAsync();
            throw new IOException("The link dropped.");
        }
        int at = Changes - Sent.Count;
        Sent.AddRange(bytes);
        if (at >= 0 && at < bytes.Length) (bytes = [.. bytes])[at]++;
        foreach (var piece in bytes.Chunk(_cut)) _other.Received(piece);
    }

    public override ValueTask DisposeAsync()
    {
        Gone();
        _other.Gone();
        return ValueTask.CompletedTask;
    }
}

public class SyncLinkTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(20)]
    [InlineData(512)]
    [InlineData(5000)]
    public async Task Where_the_pieces_are_cut_means_nothing(int cut)
    {
        var (computer, phone) = Wire.Pair(cut);
        var sent = new byte[3000];
        Random.Shared.NextBytes(sent);
        await computer.Send(sent[..1000], default);
        await computer.Send(sent[1000..], default);

        var got = new List<byte>();
        foreach (int count in new[] { 0, 1, 64, 935, 1, 1999 }) got.AddRange(await phone.Read(count, default));
        Assert.Equal(sent, got);
    }

    [Fact]
    public async Task What_came_in_before_the_other_side_went_can_still_be_read()
    {
        var (computer, phone) = Wire.Pair();
        await computer.Send([1, 2, 3], default);
        await computer.DisposeAsync();
        Assert.Equal([1, 2], await phone.Read(2, default));
        await Assert.ThrowsAsync<IOException>(() => phone.Read(2, default));
    }

    [Fact]
    public async Task Nobody_waits_for_ever()
    {
        var (computer, phone) = Wire.Pair();
        await computer.Send([1], default);
        using var soon = new CancellationTokenSource(100);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => phone.Read(2, soon.Token));
    }
}
