using System.Security.Cryptography;
using System.Text;
using PassVault.Core.Config;

namespace PassVault.Core.Vault;

/// <summary>
/// A vault's crest: a small shield worked out from the vault's id, the same in every app and on every PC and phone. It
/// tells one stick from another. It is a decoration and no protection: whoever copies a window can copy what is in it.
/// DESIGN.md, "The crest", is what every app draws it by.
/// </summary>
public sealed record Crest(string Words, Rgb Metal, Rgb Field, Rgb Other, string Parting, string Figure)
{
    /// <summary>The shield, in a box 40 wide and 48 high, and the part of it inside its edge. Parting is cut off at Inside.</summary>
    public const string Shield = "M1,1H39V24C39,36.5 31.5,43.5 20,47.5C8.5,43.5 1,36.5 1,24Z", Inside = "M3,3H37V24C37,35.3 30.2,41.6 20,45.3C9.8,41.6 3,35.3 3,24Z";

    /// <summary>For the mouse and for a screen reader.</summary>
    public string About => $"This vault's crest: {Words}";

    /// <summary>Any text at all gives a crest, and the same one every time.</summary>
    public static Crest Of(string vaultId)
    {
        var pick = SHA256.HashData(Encoding.UTF8.GetBytes("threeward crest:" + vaultId));
        int field = pick[0] % Colours.Length, other = (field + 1 + pick[1] % (Colours.Length - 1)) % Colours.Length;
        var (metal, parting, figure) = (Metals[pick[2] % Metals.Length], Partings[pick[3] % Partings.Length], Figures[pick[4] % Figures.Length]);
        return new($"a {metal.Name} {figure.Name} on {Colours[field].Name} and {Colours[other].Name}, {parting.Name}",
                   new(metal.Rgb), new(Colours[field].Rgb), new(Colours[other].Rgb), parting.Path, figure.Path);
    }

    // As on real shields: the figure is a metal and what is under it a colour, so it always stands out.
    private static readonly (string Name, int Rgb)[] Metals = [("gold", 0xF6C95B), ("silver", 0xF1F3F6)];

    private static readonly (string Name, int Rgb)[] Colours =
    [
        ("red", 0xB3261E), ("blue", 0x1F5FBF), ("green", 0x1D6B2F), ("purple", 0x5B2A86),
        ("black", 0x1E2126), ("teal", 0x0F7285), ("brown", 0x6B3E17), ("pink", 0xB83280),
    ];

    private static readonly (string Name, string Path)[] Partings =
    [
        ("split down the middle", "M20,0H40V48H20Z"),
        ("split across", "M0,23H40V48H0Z"),
        ("split corner to corner", "M0,0L40,44V48H0Z"),
        ("in quarters", "M20,0H40V23H20ZM0,23H20V48H0Z"),
        ("with a chevron", "M20,12L40,31V43L20,24L0,43V31Z"),
        ("with a cross", "M15,0H25V18H40V28H25V48H15V28H0V18H15Z"),
        ("with a diagonal cross", "M0,0H7L20,16L33,0H40V5L25,23L40,41V48H34L20,30L6,48H0V41L15,23L0,5Z"),
        ("with a stripe down the middle", "M13,0H27V48H13Z"),
        ("with a band across", "M0,15H40V31H0Z"),
        ("with a band from corner to corner", "M0,0H10L40,34V46L0,8Z"),
        ("with bars", "M0,9H40V16H0ZM0,23H40V30H0ZM0,37H40V44H0Z"),
        ("with stripes", "M9,0H15V48H9ZM21,0H27V48H21ZM33,0H40V48H33Z"),
        ("with a wedge", "M3,0H37L20,46Z"),
        ("with a border", "M0,0H40V48H0ZM8,8V24C8,32 12.8,36.9 20,39.8C27.2,36.9 32,32 32,24V8Z"),
        ("in checks", "M0,3H11.3V12H0ZM20,3H28.5V12H20ZM11.3,12H20V21H11.3ZM28.5,12H40V21H28.5ZM0,21H11.3V30H0ZM20,21H28.5V30H20ZM11.3,30H20V39H11.3ZM28.5,30H40V39H28.5ZM20,39H28.5V48H20Z"),
        ("with waves", "M0,12Q5,7 10,12T20,12T30,12T40,12V19Q35,24 30,19T20,19T10,19T0,19ZM0,28Q5,23 10,28T20,28T30,28T40,28V35Q35,40 30,35T20,35T10,35T0,35Z"),
    ];

    private static readonly (string Name, string Path)[] Figures =
    [
        ("star", "M20,14.1L22.2,20.2L28.7,20.4L23.6,24.4L25.4,30.6L20,27L14.6,30.6L16.4,24.4L11.3,20.4L17.8,20.2Z"),
        ("moon", "M22.9,14.2A8.5,8.5 0 1 0 28.3,25.2A7,7 0 0 1 22.9,14.2Z"),
        ("sun", "M15.7,22.5A4.3,4.3 0 1 1 24.3,22.5A4.3,4.3 0 1 1 15.7,22.5ZM25.3,21.3L29.1,22.5L25.3,23.7ZM24.6,25.4L26.4,28.9L22.9,27.1ZM21.2,27.8L20,31.6L18.8,27.8ZM17.1,27.1L13.6,28.9L15.4,25.4ZM14.7,23.7L10.9,22.5L14.7,21.3ZM15.4,19.6L13.6,16.1L17.1,17.9ZM18.8,17.2L20,13.4L21.2,17.2ZM22.9,17.9L26.4,16.1L24.6,19.6Z"),
        ("heart", "M20,30.2C14.1,25.2 11.5,22.3 11.5,19.2C11.5,16.7 13.4,15 15.8,15C17.6,15 19.2,15.9 20,17.5C20.8,15.9 22.4,15 24.2,15C26.6,15 28.5,16.7 28.5,19.2C28.5,22.3 25.9,25.2 20,30.2Z"),
        ("key", "M15.7,17.9A4.3,4.3 0 1 1 24.3,17.9A4.3,4.3 0 1 1 15.7,17.9ZM18.2,17.9A1.8,1.8 0 1 0 21.8,17.9A1.8,1.8 0 1 0 18.2,17.9ZM18.7,21.7H21.3V24.9H24.8V27H21.3V28.6H24V30.8H18.7Z"),
        ("crown", "M13.1,27L11.4,17.9L16.2,21.7L20,15.1L23.8,21.7L28.6,17.9L26.9,27ZM13.1,28.1H26.9V30.3H13.1Z"),
        ("tower", "M13.6,14.8H16.5V16.9H18.6V14.8H21.4V16.9H23.5V14.8H26.4V20.4H24.8V30.5H22.1V26.5A2.1,2.1 0 0 0 17.9,26.5V30.5H15.2V20.4H13.6Z"),
        ("tree", "M20,13.9L24.5,19.8H22.4L26.1,24.4H23.7L27.7,28.9H21.4V31.3H18.6V28.9H12.3L16.3,24.4H13.9L17.6,19.8H15.5Z"),
        ("leaf", "M27.7,14.8C18.1,14.8 13.1,18.5 13.1,24.1C13.1,25.4 13.4,26.5 13.8,27.5L11.8,30L13.4,31.3L15.4,28.8C16.5,29.4 17.8,29.6 19,29.6C25,29.6 27.7,23.6 27.7,14.8Z"),
        ("anchor", "M17.5,16.3A2.5,2.5 0 1 1 22.5,16.3A2.5,2.5 0 1 1 17.5,16.3ZM19,16.3A1,1 0 1 0 21,16.3A1,1 0 1 0 19,16.3ZM19,18.5H21V19.8H24.3V21.7H21V28.3C23.4,27.9 25,26.4 25.4,24.6L23.9,25.1L26.9,21.2L28.5,25.7L27.2,25.1C26.6,28.4 23.7,30.8 20,30.8C16.3,30.8 13.4,28.4 12.8,25.1L11.5,25.7L13.1,21.2L16.1,25.1L14.6,24.6C15,26.4 16.6,27.9 19,28.3V21.7H15.7V19.8H19Z"),
        ("bell", "M20,14A1.6,1.6 0 0 1 21.5,16.1C24.3,16.9 25.8,19.3 25.8,22.2C25.8,24.9 26.4,26.2 27.8,27.6H12.2C13.6,26.2 14.2,24.9 14.2,22.2C14.2,19.3 15.7,16.9 18.5,16.1A1.6,1.6 0 0 1 20,14ZM17.6,28.7H22.4A2.4,2.4 0 0 1 17.6,28.7Z"),
        ("fish", "M11.5,22.5C14.1,17.4 20.2,16.9 23.7,20.9L28.5,17.4V27.6L23.7,24.1C20.2,28.1 14.1,27.6 11.5,22.5ZM14.5,21.5A1,1 0 1 0 16.5,21.5A1,1 0 1 0 14.5,21.5Z"),
        ("mountain", "M11,29.4L17.8,16.6L21.1,22.8L23.2,19.8L29,29.4Z"),
        ("clover", "M16.1,18.5A3.9,3.9 0 1 1 23.9,18.5A3.9,3.9 0 1 1 16.1,18.5ZM11.8,24.1A3.9,3.9 0 1 1 19.7,24.1A3.9,3.9 0 1 1 11.8,24.1ZM20.3,24.1A3.9,3.9 0 1 1 28.2,24.1A3.9,3.9 0 1 1 20.3,24.1ZM18.9,20.1H21.1L22.7,31.1H17.3Z"),
        ("bolt", "M22.1,13.7L13.6,23.8H18.9L17.1,31.3L26.4,20.7H21Z"),
        ("paw", "M20,21.7C23,21.7 25.8,25.4 25.8,27.8C25.8,29.9 23.9,30.7 22.4,30.2C20.9,29.7 19.1,29.7 17.6,30.2C16.1,30.7 14.2,29.9 14.2,27.8C14.2,25.4 17,21.7 20,21.7ZM11.6,21.9A1.7,2.3 0 1 1 15,21.9A1.7,2.3 0 1 1 11.6,21.9ZM15.4,17.1A1.8,2.6 0 1 1 19.1,17.1A1.8,2.6 0 1 1 15.4,17.1ZM20.9,17.1A1.8,2.6 0 1 1 24.6,17.1A1.8,2.6 0 1 1 20.9,17.1ZM25,21.9A1.7,2.3 0 1 1 28.4,21.9A1.7,2.3 0 1 1 25,21.9Z"),
        ("flower", "M16.6,17.8A3.4,3.4 0 1 1 23.4,17.8A3.4,3.4 0 1 1 16.6,17.8ZM21.6,21.4A3.4,3.4 0 1 1 28.3,21.4A3.4,3.4 0 1 1 21.6,21.4ZM19.7,27.2A3.4,3.4 0 1 1 26.4,27.2A3.4,3.4 0 1 1 19.7,27.2ZM13.6,27.2A3.4,3.4 0 1 1 20.3,27.2A3.4,3.4 0 1 1 13.6,27.2ZM11.7,21.4A3.4,3.4 0 1 1 18.4,21.4A3.4,3.4 0 1 1 11.7,21.4Z"),
        ("book", "M11.4,16.4C14.4,15.3 17.6,15.8 19.4,17.4V29.4C17.6,27.9 14.4,27.5 11.4,28.4ZM28.6,16.4C25.6,15.3 22.4,15.8 20.6,17.4V29.4C22.4,27.9 25.6,27.5 28.6,28.4Z"),
        ("ship", "M11.5,26H28.5L25.6,30.5H14.4ZM19.4,14.2V24.6H12.8ZM20.8,16.6L26.6,24.6H20.8Z"),
        ("mushroom", "M20,14.5C25.1,14.5 28.6,18.3 28.6,22.8H11.4C11.4,18.3 14.9,14.5 20,14.5ZM17.3,23.9H22.7C22.7,26.5 23.2,28.4 24,30.5H16C16.8,28.4 17.3,26.5 17.3,23.9Z"),
        ("cat", "M13,14.3L17.4,17.7C19,17.3 21,17.3 22.6,17.7L27,14.3C27.5,17.4 27.7,20.4 27.5,23C27.2,27.6 24,30.7 20,30.7C16,30.7 12.8,27.6 12.5,23C12.3,20.4 12.5,17.4 13,14.3ZM15.6,22.8A1.2,1.2 0 1 0 18,22.8A1.2,1.2 0 1 0 15.6,22.8ZM22,22.8A1.2,1.2 0 1 0 24.4,22.8A1.2,1.2 0 1 0 22,22.8ZM18.7,25.9L20,27.3L21.3,25.9Z"),
        ("gem", "M15.5,15.3H24.5L28.6,20.4L20,30.5L11.4,20.4Z"),
        ("flame", "M20.8,13.5C21.1,17.7 26.1,19.8 26.1,25.2A6.1,5.9 0 0 1 13.9,25.2C13.9,22.5 15.2,20.7 16.6,18.8C17,20.6 17.8,21.5 18.7,21.9C18.2,18.8 19.2,15.8 20.8,13.5Z"),
        ("drop", "M20,13.7C23.7,18.8 26.2,21.9 26.2,25.2A6.2,6.1 0 0 1 13.8,25.2C13.8,21.9 16.3,18.8 20,13.7Z"),
    ];
}
