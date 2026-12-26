// SPDX-License-Identifier: GPL-3.0-or-later
// Frontier RU2, 2026-12-26. Localise only a staged copy of the exact 0.47.1 frontend.
// Use the Cecil reader bundled with this release. No process or game is started.
using System;
using System.IO;
using System.Collections;
using System.Linq;
using System.Runtime.Loader;
using System.Text.Json;
using System.Security.Cryptography;
using System.Collections.Generic;
internal static class UI
{
    static object? Get(object o,string prop)=>o.GetType().GetProperties().First(p=>p.Name==prop).GetValue(o);
    static IEnumerable<object> List(object o,string prop)=>((IEnumerable)Get(o,prop)!).Cast<object>();
    static IEnumerable<object> Types(object module, string prop="Types")
    {
        foreach (var t in List(module,prop))
        {
            yield return t;
            foreach(var sub in Types(t,"NestedTypes")) yield return sub;
        }
    }
    static string Hash(string file) {using var s=File.OpenRead(file);return Convert.ToHexString(SHA256.HashData(s));}
    static void Check(bool good,string msg) { if(!good)throw new InvalidDataException(msg); }
    sealed record Row(int token,string name,int pos,string value,string ru);

    static int Main()
    {
        try
        {
            Localize();
            return 0;
        }
        catch(Exception ex)
        {
            Console.Error.WriteLine(ex.GetBaseException().Message);
            return 1;
        }
    }

    static void Localize()
    {
        var path = AppContext.BaseDirectory;
        var bin = new DirectoryInfo(path);
        Check(bin.Name == "Meitou-0.47.1-frontier-ru2" && bin.Parent?.Name == "Play", "RU2 staging");
        string tool=Path.Combine(path,"0Harmony.dll"), source=Path.Combine(path,"MeitouClient.dll");
        Check(Hash(tool)=="8C91FCA602D5D5B98BB6002B5092FCD6CD0A64DC5E91F267FEC58BC6C9D2BA88","tool");
        Check(Hash(source)=="D61AC13AE3CCC588706EE7CBBDA22B9DC1F0BCCA9D5EA4BE5A2331F0B08B545F","source");
        var asm=AssemblyLoadContext.Default.LoadFromAssemblyPath(tool);
        var type=asm.GetType("Mono.Cecil.ModuleDefinition")!;
        Directory.SetCurrentDirectory(path); // resolve the shipped assembly references
        IDisposable Read(string file)=>(IDisposable)type.GetMethod("ReadModule",[typeof(string)])!.Invoke(null,[file])!;
        using var module=Read(source);
        using var table=typeof(UI).Assembly.GetManifestResourceStream("Frontier.ClientText")!;
        var rows=JsonSerializer.Deserialize<Row[]>(table)!;
        Check(rows.Length==187 && rows.DistinctBy(z=>(z.token,z.pos)).Count()==rows.Length,"table");
        var lookup=type.GetMethod("LookupToken",[typeof(int)])!;
        foreach(var row in rows)
        {
            var m=lookup.Invoke(module,[row.token])!;
            var name=Get(Get(m,"DeclaringType")!,"FullName")!.ToString()!.Replace('/','.')+"::"+Get(m,"Name");
            Check(name==row.name,name);
            var ins=List(Get(m,"Body")!,"Instructions").Single(o=>(int)Get(o,"Offset")! == row.pos);
            Check(Get(ins,"OpCode")!.ToString()=="ldstr" && row.value==(string)Get(ins,"Operand")! && (row.ru.Length>0 || name.EndsWith("PresetNamingDialog::LookSummary", StringComparison.Ordinal)),name);
            ins.GetType().GetProperty("Operand")!.SetValue(ins,row.ru);
        }
        // The small bitmap overlay on the loading screen bakes codes 32..183.
        // Include through U+0451. Both its array and its two bounds tests use the same size.
        // Leave the numeric values in game data, simulation and GPU texture limits alone.
        var overlay=Types(module).Single(t=>Get(t,"FullName")!.ToString()=="Meitou.Game.Rendering.Overlays.DebugOverlay");
        var glyphs = new List<string>();
        const int atlasCount = 0x451-32+1;
        foreach(var m in List(overlay,"Methods"))
        {
            if(Get(m,"Body") is not { } body)continue;
            var method=Get(m,"Name")!.ToString();
            if(method is not (".ctor" or "Step" or "TextScaled")) continue;
            foreach(var instruction in List(body,"Instructions"))
            {
                if(Get(instruction,"OpCode")!.ToString()!="ldc.i4" || Get(instruction,"Operand") is not int count || count!=152)continue;
                int offset=(int)Get(instruction,"Offset")!;
                Check((method,offset) is (".ctor",0x17) or (".ctor",0xe5) or ("Step",0x3b) or ("TextScaled",0x142),"unexpected font range");
                glyphs.Add(m.ToString()+" +"+offset.ToString("X4"));
                instruction.GetType().GetProperty("Operand")!.SetValue(instruction,atlasCount);
            }
        }
        Check(glyphs.Distinct().Count()==5,"bitmap overlay");
        // The reviewed build materialized every method before writing. Without this Cecil
        // preserves raw method bodies selectively, giving a different binary layout.
        foreach (var t in Types(module))
            foreach (var method in List(t,"Methods")) _ = Get(method,"Body");
        using var output=new FileStream(Path.Combine(path,"FrontierRU2.tmp"),FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None);
        type.GetMethod("Write",[typeof(Stream)])!.Invoke(module,[output]);
    }
}
