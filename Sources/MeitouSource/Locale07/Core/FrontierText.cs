// SPDX-License-Identifier: GPL-3.0-or-later
// Private Frontier RU2. Only shown strings. Never assign to a character, save, group or database record.
using System.Text.Json;
namespace Meitou.Localisation;

internal static class FrontierText
{
    static readonly object Host = new();
    static readonly Dictionary<string,string> Names = Read<Dictionary<string,string>>("display");
    static readonly Dictionary<string,string> Roles = Read<Dictionary<string,string>>("role_names");
    static readonly Dictionary<string,string> Messages = Read<Dictionary<string,string>>("messages");
    static readonly Dictionary<string,Dictionary<string,string[]>> Groups =
        Read<Dictionary<string,Dictionary<string,string[]>>>("groups");

    static T Read<T>(string name)
    {
        using var s=typeof(FrontierText).Assembly.GetManifestResourceStream("Frontier."+name+".json")
           ?? throw new InvalidDataException(name);
        return JsonSerializer.Deserialize<T>(s) ?? throw new InvalidDataException(name);
    }

    internal static void Use(bool enabled)
    {
        ShownText.Remove(Host);
        if (!enabled) return;
        ShownText.Add(Host,"Kathun Frontier RU2",Show);
        Console.WriteLine($"Frontier RU2: {Names.Count} names, {Roles.Count} roles, {Messages.Count} UI messages, {Groups.Count} category records");
    }

    static string? Show(ShownTextContext c)
    {
        if (c.Kind == ShownTextKind.Message)
            return c.Text == c.Key ? Messages.GetValueOrDefault(c.Key) : null;
        if (c.Kind == ShownTextKind.Record)
            return Groups.TryGetValue(c.Key,out var group) && group.TryGetValue(c.Field,out var pair) &&
                pair[0] == c.Text ? pair[1] : null;
        if (c.Kind != ShownTextKind.Name || c.Field != "character") return null;
        if (Names.TryGetValue(c.Text, out var exact)) return exact;
        var sep = c.Text.LastIndexOf(" (", StringComparison.Ordinal);
        if (sep <= 0 || !c.Text.EndsWith(')')) return null;
        var who = c.Text[..sep];
        var role = c.Text[(sep+2)..^1];
        var person = Names.GetValueOrDefault(who,who);
        var job = Roles.GetValueOrDefault(role,role);
        if (person == who && job == role) return null;
        string label = $"{person} ({job})";
        return label.Length <= ShownText.MaxName ? label : null;
    }
}
