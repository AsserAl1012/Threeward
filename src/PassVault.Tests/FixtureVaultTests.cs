using System.Text;
using System.Text.Json;
using PassVault.Core.Model;
using PassVault.Core.Vault;

namespace PassVault.Tests;

/// <summary>
/// Opens tests/fixture-vault.pv and tests/fixture-vault-2.pv - the same real vault files the Swift
/// and Kotlin tests open. If the apps ever disagree about a byte of the format, these go red.
/// The second one's JSON is full of what .NET escapes: \u002B for '+' in its header, accents and an
/// emoji in its credentials.
///
/// The data in them is made up and their phrases are public on purpose.
/// </summary>
public class FixtureVaultTests
{
    private static JsonElement Info(string fixture)
        => JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, fixture))).RootElement.Clone();

    private static byte[] Vault(JsonElement info)
        => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, info.GetProperty("file").GetString()!));

    private static List<Entry> Entries(JsonElement info)
    {
        var vault = Vault(info);
        return VaultFile.ReadEntries(vault, VaultFile.UnlockWithPhrase(vault, info.GetProperty("phrase").GetString()!));
    }

    [Theory]
    [InlineData("fixture.json")]
    [InlineData("fixture-2.json")]
    public void The_header_says_what_the_fixture_file_says_it_should(string fixture)
    {
        var info = Info(fixture);
        var header = VaultFile.ReadHeader(Vault(info));

        Assert.Equal(VaultFile.Format, header.FormatVersion);
        Assert.Equal(info.GetProperty("vaultId").GetString(), header.VaultId);
        Assert.Equal(info.GetProperty("epoch").GetInt32(), header.Epoch);
        Assert.Equal(info.GetProperty("revision").GetInt64(), header.Revision);
    }

    [Theory]
    [InlineData("fixture.json")]
    [InlineData("fixture-2.json")]
    public void Every_credential_comes_back_exactly(string fixture)
    {
        var info = Info(fixture);
        var entries = Entries(info);
        var expected = info.GetProperty("entries").EnumerateArray().ToList();

        Assert.Equal(expected.Count, entries.Count);

        for (int i = 0; i < entries.Count; i++)
        {
            Assert.Equal(expected[i].GetProperty("id").GetString(), entries[i].Id);
            Assert.Equal(expected[i].GetProperty("name").GetString(), entries[i].Name);
            Assert.Equal(Text(expected[i], "username"), entries[i].Username);
            Assert.Equal(Text(expected[i], "email"), entries[i].Email);
            Assert.Equal(Text(expected[i], "password"), entries[i].Password);
            Assert.Equal(Text(expected[i], "notes"), entries[i].Notes);
            Assert.Equal(expected[i].GetProperty("updatedAt").GetInt64(), entries[i].UpdatedAt);
            Assert.Equal(expected[i].GetProperty("deleted").GetBoolean(), entries[i].Deleted);
        }
    }

    [Fact]
    public void A_newline_inside_a_field_survives()
    {
        var withNotes = Entries(Info("fixture.json")).Single(e => e.Name == "bank.example");

        Assert.Equal("second line\nwith a newline", withNotes.Notes);
    }

    [Fact]
    public void Deleted_entries_are_kept_as_tombstones()
    {
        var entries = Entries(Info("fixture.json"));

        Assert.Single(entries, e => e.Deleted);
        Assert.Equal(2, entries.Count(e => !e.Deleted));
    }

    /// <summary>Without this the second fixture would not test what it is there for.</summary>
    [Fact]
    public void The_second_fixture_holds_escaped_json()
    {
        var vault = Vault(Info("fixture-2.json"));
        var header = Encoding.UTF8.GetString(vault, 10, BitConverter.ToInt32(vault, 6));

        Assert.Contains("\\u002B", header);
        Assert.Contains('+', VaultFile.ReadHeader(vault).Slot("recovery").Salt);
    }

    private static string? Text(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null
            ? value.GetString()
            : null;
}
