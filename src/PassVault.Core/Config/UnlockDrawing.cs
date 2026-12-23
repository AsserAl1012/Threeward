using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PassVault.Core.Config;

/// <summary>
/// An unlock drawing: a Lottie file with "wait", "open" and "fail" one after the other on one timeline. This is all
/// both window apps need to know of it: the file in the right colours, and which frame belongs to which moment.
/// Turning a frame into a picture is Skottie's work, in the apps. Nothing here needs it.
/// </summary>
public sealed partial class UnlockDrawing
{
    /// <summary>The names look.unlock knows, and what the settings screens call them.</summary>
    public static readonly (string Name, string Title)[] All =
    [
        ("bunny", "Bunny"), ("cat", "Cat"), ("dog", "Dog"), ("owl", "Owl"),
        ("dial", "Safe dial"), ("clockwork", "Clockwork vault"), ("lantern", "Ramadan lantern"), ("envelope", "Red envelope"),
    ];

    private readonly double _fps;
    private readonly Dictionary<string, (double Start, double Length)> _parts;

    /// <summary>The Lottie file, in the colours asked for.</summary>
    public string Json { get; }

    /// <param name="look">
    /// The drawings are made in the colours of the default look. In another look each of those becomes the one that has
    /// its name there, so that a drawing stands on the window's own background. Fur, glass and flames keep their colour.
    /// Null leaves all of it as it was drawn.
    /// </param>
    public UnlockDrawing(string name, Look? look)
    {
        using var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream($"PassVault.Core.Resources.drawings.{name}.json")!);
        Json = reader.ReadToEnd();
        using (var file = JsonDocument.Parse(Json))
        {
            _fps = file.RootElement.GetProperty("fr").GetDouble();
            _parts = file.RootElement.GetProperty("markers").EnumerateArray().ToDictionary(
                m => m.GetProperty("cm").GetString()!, m => (m.GetProperty("tm").GetDouble(), m.GetProperty("dr").GetDouble()));
        }
        if (look is null) return;

        Dictionary<Rgb, Rgb> swap = new()
        {
            [new(0x0E0F12)] = look.Void, [new(0x15171B)] = look.Surface, [new(0x1C1F24)] = look.Raised, [new(0x23272E)] = look.Active,
            [new(0x2A2E35)] = look.Hairline, [new(0x343941)] = look.HairStrong, [new(0x3E444D)] = look.Bevel,
            [new(0xE8EAED)] = look.TextPrimary, [new(0x9AA1AB)] = look.TextSecondary, [new(0x5D646E)] = look.TextDisabled,
            [new(0xD8A249)] = look.Accent, [new(0xE6BA6E)] = look.AccentBevel, [new(0xB8873A)] = look.AccentPress,
            // Two that no look has a name for: brass in the shade, and marks cut into brass.
            [new(0x8C6729)] = look.AccentPress.Mix(Rgb.Black, 0.24), [new(0x4A3615)] = look.AccentPress.Mix(look.Void, 0.7),
            [new(0xEC6A60)] = look.Danger, [new(0x4FB286)] = look.Success,
        };
        Json = Colour().Replace(Json, m => swap.TryGetValue(new(Byte(m, 1), Byte(m, 2), Byte(m, 3)), out var c)
            ? string.Create(CultureInfo.InvariantCulture, $"[{c.R / 255.0:0.####},{c.G / 255.0:0.####},{c.B / 255.0:0.####},1]") : m.Value);
        static byte Byte(Match m, int part) => (byte)Math.Round(double.Parse(m.Groups[part].ValueSpan, CultureInfo.InvariantCulture) * 255);
    }

    /// <summary>A colour, the way these files have it: red, green and blue from 0 to 1, and a 1. Nothing else in them is four numbers.</summary>
    [GeneratedRegex(@"\[([\d.]+),([\d.]+),([\d.]+),1\]")]
    private static partial Regex Colour();

    /// <summary>How long a part takes, once.</summary>
    public TimeSpan Length(string part) => TimeSpan.FromSeconds(_parts[part].Length / _fps);

    /// <summary>The frame to show this long after a part began. "wait" goes round and round, the others stay at their last pose.</summary>
    public double Frame(string part, TimeSpan since)
    {
        var (start, length) = _parts[part];
        var gone = since.TotalSeconds * _fps;
        return start + (part == "wait" ? gone % length : Math.Min(gone, length));
    }
}
