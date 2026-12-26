// SPDX-License-Identifier: GPL-3.0-or-later
using System.Text.Json;
namespace Meitou.Content;
internal static class BankAudit
{
    internal static void Record(List<string> banks)
    {
        string[] names = ["SWGModSounds_Bank.bnk", "SWGModSoundsPART2_Bank.bnk", "MT_Music_Bank.bnk"];
        string dir=Path.Combine(KathunScope.Game,"mods","UnknownRegionsAdventures");
        if(banks.Count != names.Length || banks.Where((path,i) =>
            !KathunScope.Equal(path,Path.Combine(dir,names[i])) || !File.Exists(path)).Any())
            throw new InvalidDataException("Unexpected bank path in private ReworkedPlus profile");
        File.AppendAllText(Path.Combine(KathunScope.Home,"banks.jsonl"),JsonSerializer.Serialize(new {
            pid=Environment.ProcessId, resolved=banks, utc=DateTime.UtcNow})+"\n");
    }
}
