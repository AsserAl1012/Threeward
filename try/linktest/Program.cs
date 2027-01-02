// Throwaway: the Linux app's own sync without its window. <master key in hex> <vault file> [seconds] [no: do not allow it]
using System.Diagnostics;
using PassVault.Core.Model;
using PassVault.Core.Sync;
using PassVault.Core.Vault;
using PassVault.Linux;

if (args[0] == "key") { Console.WriteLine(Convert.ToHexString(VaultFile.UnlockWithPhrase(File.ReadAllBytes(args[1]), args[2]))); return; }   // <vault file> <its 12 words>
if (args[0] == "make")   // <master key> <vault file> <new file> <a number it is later than> [credentials on top]
{
    var (master, old) = (Convert.FromHexString(args[1]), File.ReadAllBytes(args[2]));
    var made = VaultFile.Save(old, master, [.. VaultFile.ReadEntries(old, master), .. args[5..].Select(n => new Entry { Name = n })], long.Parse(args[4]));
    File.WriteAllBytes(args[3], made); Console.WriteLine($"{Path.GetFileName(args[3])} is number {VaultFile.ReadHeader(made).Revision}, the stick's is {VaultFile.ReadHeader(old).Revision}"); return;
}
var (key, vault) = (Convert.FromHexString(args[0]), File.ReadAllBytes(args[1]));
var watch = Stopwatch.StartNew();
void Say(string words) => Console.WriteLine($"{watch.Elapsed.TotalSeconds,5:0.0} s  {words}");
using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(args.Length > 2 ? int.Parse(args[2]) : 60));
try
{
    if (await BluetoothLink.Problem() is { } problem) { Say("PROBLEM " + problem); return; }
    var done = await new PhoneSync(BluetoothLink.Phones(), key).Run(Say, name => { Say($"ASKED {name}"); return Task.FromResult(args.Length < 4); }, () => vault, stop.Token);
    Say(done is null ? "NOT ALLOWED" : "DONE " + done);
}
catch (IOException ex) { Say("FAILED " + ex.Message + (ex.InnerException is { } why ? $"   [{why.GetType().Name}: {why.Message}]" : "")); }
catch (OperationCanceledException) { Say("CANCELLED"); }
