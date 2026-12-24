using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PassVault.Core.Config;
using PassVault.Core.Machine;
using PassVault.Core.Usb;
using PassVault.Core.Vault;

namespace PassVault.Tests;

public class CrestTests
{
    [Fact]
    public void The_shared_answers()
    {
        var vectors = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "vectors.json"))).RootElement;
        foreach (var v in vectors.GetProperty("crest").GetProperty("vaults").EnumerateArray())
        {
            string Text(string name) => v.GetProperty(name).GetString()!;
            Rgb Colour(string name) => Rgb.Parse(Text(name))!.Value;
            Assert.Equal(new Crest(Text("words"), Colour("metal"), Colour("field"), Colour("other"), Text("parting"), Text("figure")),
                         Crest.Of(Text("vaultId")));
        }
    }

    /// <summary>5000 vaults meet every colour, parting and figure. Another answer here means that people's crests have changed.</summary>
    [Fact]
    public void Nobodys_crest_ever_changes()
    {
        var all = Enumerable.Range(0, 5000).Select(i => Crest.Of($"vault {i}"))
                            .Select(c => $"{c.Words}|{c.Metal}|{c.Field}|{c.Other}|{c.Parting}|{c.Figure}");
        Assert.Equal("CE2198D582C5EF77593C828AF4FDCA8CE31A2EAB3575612BA6DA5576C1C63921",
                     Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', all)))));
    }

    [Fact]
    public void A_stick_shows_the_crest_of_its_vault_also_after_a_rekey()
    {
        var stick = Directory.CreateTempSubdirectory("crest-").FullName;
        try
        {
            Assert.Null(Unlocker.CrestOn(stick));   // nothing on it yet

            var (phrase, _) = VaultStorage.Initialise(stick);
            var vault = VaultStorage.ReadVault(stick);
            var crest = Unlocker.CrestOn(stick);
            Assert.Equal(Crest.Of(VaultFile.ReadHeader(vault).VaultId), crest);

            VaultStorage.WriteVault(stick, VaultFile.ReKey(vault, VaultFile.UnlockWithPhrase(vault, phrase)).File);
            Assert.Equal(crest, Unlocker.CrestOn(stick));

            File.WriteAllText(VaultStorage.VaultPathOn(stick), "not a vault");
            Assert.Null(Unlocker.CrestOn(stick));
        }
        finally
        {
            Directory.Delete(stick, recursive: true);
        }
    }
}
