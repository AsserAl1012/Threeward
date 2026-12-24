using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using PassVault.Core.Config;

namespace PassVault.Tests;

/// <summary>What both window apps count on in every unlock drawing. How it looks is for eyes: these are the rules under it.</summary>
public class UnlockDrawingTests
{
    public static TheoryData<string> Names => [.. UnlockDrawing.All.Select(d => d.Name)];

    /// <summary>You wait for "open" with your vault ready behind it, so it is never longer than a second.</summary>
    [Theory]
    [MemberData(nameof(Names))]
    public void It_waits_for_ever_and_opens_or_says_no_within_a_second(string name)
    {
        var drawing = new UnlockDrawing(name, null);
        Assert.InRange(drawing.Length("open").TotalSeconds, 0.1, 1);
        Assert.InRange(drawing.Length("fail").TotalSeconds, 0.1, 1);

        // Round and round: after one and a half times it is where it was after a half.
        var wait = drawing.Length("wait");
        Assert.Equal(drawing.Frame("wait", wait / 2), drawing.Frame("wait", wait * 1.5), 3);

        // Once, and then it stays at its last pose. The parts lie one after the other and never show a frame of another.
        foreach (var part in new[] { "open", "fail" })
        {
            Assert.Equal(drawing.Frame(part, drawing.Length(part)), drawing.Frame(part, TimeSpan.FromHours(1)));
            Assert.True(drawing.Frame(part, TimeSpan.Zero) < drawing.Frame(part, drawing.Length(part) / 2));
        }
        Assert.True(drawing.Frame("wait", wait * 0.999) < drawing.Frame("open", TimeSpan.Zero));
        Assert.True(drawing.Frame("open", TimeSpan.FromHours(1)) < drawing.Frame("fail", TimeSpan.Zero));
    }

    /// <summary>
    /// After "fail" it stands still beside the PIN box, on the first picture of "wait". So it has to end there, or you see it
    /// jump. "wait" is the first part in the file and "fail" the last: every movement ends on the value it began with -
    /// but for what is see-through by then, like the lines of a bark. Nobody sees where that is.
    /// </summary>
    [Theory]
    [MemberData(nameof(Names))]
    public void After_a_no_it_stands_as_it_did_before(string name)
    {
        using var file = JsonDocument.Parse(new UnlockDrawing(name, null).Json);
        var movements = Movements(file.RootElement).ToList();
        Assert.NotEmpty(movements);
        Assert.All(movements, keys => Assert.Equal(keys[0].GetProperty("s").GetRawText(), keys[^1].GetProperty("s").GetRawText()));

        static IEnumerable<List<JsonElement>> Movements(JsonElement part) => part.ValueKind switch
        {
            JsonValueKind.Array => part.EnumerateArray().SelectMany(Movements),
            JsonValueKind.Object when part.TryGetProperty("o", out var seen) && seen.GetRawText().EndsWith("\"s\":[0],\"h\":1}]}") => [],
            JsonValueKind.Object when part.TryGetProperty("a", out var moves) && moves.ToString() == "1" => [[.. part.GetProperty("k").EnumerateArray()]],
            JsonValueKind.Object => part.EnumerateObject().SelectMany(p => Movements(p.Value)),
            _ => [],
        };
    }

    /// <summary>
    /// It stands on the window without an edge, in every scheme: its background is the window's own. And what has a name in a
    /// scheme is gone from it completely - one patch of the dark window left on a light one is what you would see first.
    /// </summary>
    [Theory]
    [MemberData(nameof(Names))]
    public void It_takes_the_colours_of_the_scheme(string name)
    {
        var drawn = Colours(new UnlockDrawing(name, null));
        Assert.Contains("#0E0F12", drawn);

        foreach (var scheme in Look.Schemes)
        {
            var look = Look.For(scheme.Name)!;
            var now = Colours(new UnlockDrawing(name, look));
            Assert.Equal(drawn.Count, now.Count);
            Assert.Equal(drawn.Count(c => c == "#0E0F12"), now.Zip(drawn).Count(c => c.Second == "#0E0F12" && c.First == $"{look.Void}"));
            foreach (var ours in new[] { "#0E0F12", "#15171B", "#1C1F24", "#23272E", "#2A2E35", "#D8A249", "#B8873A", "#8C6729", "#E8EAED" })
                Assert.DoesNotContain(ours, now);
        }
    }

    private static List<string> Colours(UnlockDrawing drawing) => [.. Regex.Matches(drawing.Json, @"\[([\d.]+),([\d.]+),([\d.]+),1\]")
        .Select(m => "#" + string.Concat(m.Groups.Values.Skip(1).Select(g => ((int)Math.Round(double.Parse(g.Value, CultureInfo.InvariantCulture) * 255)).ToString("X2"))))];
}
