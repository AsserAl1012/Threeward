using PassVault.Core.Sync;

namespace PassVault.Tests;

/// <summary>Both ends of a link, in memory. What one sends reaches the other in pieces of this many bytes.</summary>
public sealed class Wire : Link
{
    private readonly int _cut;
    private Wire _other = null!;

    private Wire(int cut) => _cut = cut;

    public static (Wire Computer, Wire Phone) Pair(int cut = 20)
    {
        Wire computer = new(cut), phone = new(cut);
        (computer._other, phone._other) = (phone, computer);
        return (computer, phone);
    }

    public override Task Send(byte[] bytes, CancellationToken stop)
    {
        foreach (var piece in bytes.Chunk(_cut)) _other.Received(piece);
        return Task.CompletedTask;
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
    private static readonly TimeSpan Soon = TimeSpan.FromMilliseconds(100);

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
        foreach (int count in new[] { 0, 1, 64, 935, 1, 1999 }) got.AddRange(await phone.Read(count, Soon, default));
        Assert.Equal(sent, got);
    }

    [Fact]
    public async Task What_came_in_before_the_other_side_went_can_still_be_read()
    {
        var (computer, phone) = Wire.Pair();
        await computer.Send([1, 2, 3], default);
        await computer.DisposeAsync();
        Assert.Equal([1, 2], await phone.Read(2, Soon, default));
        await Assert.ThrowsAsync<IOException>(() => phone.Read(2, Soon, default));
    }

    [Fact]
    public async Task Silence_ends_the_waiting()
    {
        var (computer, phone) = Wire.Pair();
        await computer.Send([1], default);
        await Assert.ThrowsAsync<TimeoutException>(() => phone.Read(2, Soon, default));
    }
}
