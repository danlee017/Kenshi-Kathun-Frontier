// SPDX-License-Identifier: GPL-3.0-or-later
using System.IO;
using System.Security.Cryptography;

namespace Viewer;

// This format has no strings, paths, flags, download locations or executable slots.
// An absent snapshot denotes exactly the unmodified embedded RC13 catalog.
internal sealed class Compatibility
{
    const string Name="Frontier.fcp", Cache="accepted.fcp";
    const int Payload=200;
    readonly byte[] raw;
    internal readonly uint Version;
    readonly ulong kathunRevision,reworkedRevision;
    internal record Pin(uint Length,string Hash);
    internal readonly Pin Kathun,Reworked,Editor;
    internal readonly string Merged;
    internal string Revision(string id,string original)=>id switch {
        "2840444811"=>kathunRevision.ToString(), "3027579385"=>reworkedRevision.ToString(), _=>original
    };
    Compatibility(byte[] bytes)
    {
        raw=bytes;
        static InvalidDataException Bad()=>new("Неверная подпись или формат Frontier.fcp.");
        using var key=ECDsa.Create(new ECParameters{
            Curve=ECCurve.NamedCurves.nistP256,
            Q=new ECPoint { X=Convert.FromHexString(Issuer.X), Y=Convert.FromHexString(Issuer.Y) }
        });
        if(!key.VerifyData(raw.AsSpan(0,Payload),raw.AsSpan(Payload),HashAlgorithmName.SHA256,
                DSASignatureFormat.IeeeP1363FixedFieldConcatenation)) throw Bad();
        Version=BitConverter.ToUInt32(raw,8);
        kathunRevision=BitConverter.ToUInt64(raw,12);
        reworkedRevision=BitConverter.ToUInt64(raw,20);
        if(!raw.AsSpan(0,8).SequenceEqual("KFR13.01"u8) || Version==0 || kathunRevision==0 || reworkedRevision==0 ||
           !raw.AsSpan(28,32).SequenceEqual(SHA256.HashData(Guard.Embedded("Content")))) throw Bad();
        string Digest(int at)=>Convert.ToHexString(raw,at,32);
        Pin ReadPin(int at,uint max) {
            uint size=BitConverter.ToUInt32(raw,at);
            if(size==0 || size>max) throw Bad();
            return new(size,Digest(at+4));
        }
        Kathun=ReadPin(60,10<<20);
        Reworked=ReadPin(96,10<<20);
        Editor=ReadPin(132,1<<20);
        Merged=Digest(168);
    }
    static Compatibility? Read(string dir,string name)
    {
        var path=Guard.Local(Path.Combine(dir,name));
        try {
            using var file=File.OpenRead(path);
            Guard.SingleLink(file.SafeFileHandle,path);
            byte[] data=new byte[Payload+64];
            if(file.Length!=data.Length) throw new InvalidDataException("Неверная длина Frontier.fcp.");
            file.ReadExactly(data);
            return new(data);
        }
        catch(FileNotFoundException) { return null; }
        catch(DirectoryNotFoundException) { return null; }
    }
    internal static Compatibility? Installed(string root)=>Read(root,Name);
    internal static bool Same(Compatibility? a,Compatibility? b)=>a==null ? b==null :
        b!=null && a.raw.AsSpan(0,Payload).SequenceEqual(b.raw.AsSpan(0,Payload));
    static void CheckOrder(Compatibility? current,Compatibility? next)
    {
        if(current!=null && !Same(current,next) && (next==null || next.Version<=current.Version))
            throw new InvalidDataException("Устаревший или конфликтующий комплект Frontier.fcp.");
    }
    internal static Compatibility? Select(string app,string work)
    {
        var current=Read(work,Cache);
        var next=Read(Path.Combine(app,"Downloads"),Name) ?? current;
        CheckOrder(current,next);
        return next;
    }
    internal static Compatibility? Offer(string app,byte[] bytes)
    {
        if(bytes.Length!=Payload+64) throw new InvalidDataException("Неверная длина Frontier.fcp.");
        var incoming=new Compatibility(bytes);
        var selected=Select(app,Path.Combine(app,"Viewer05","Workspace"));
        CheckOrder(selected,incoming);
        return Same(selected,incoming)?null:incoming;
    }
    internal void Receive(string app)
    {
        string dir=Guard.Local(Path.Combine(app,"Downloads"));
        Directory.CreateDirectory(dir);
        string dest=Guard.Local(Path.Combine(dir,Name));
        if(Offer(app,raw)==null)return;
        string temp=Path.Combine(dir,".profile-"+Guid.NewGuid().ToString("N"));
        using(var file=File.Open(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        {
            file.Write(raw);
            file.Flush(true);
        }
        File.Move(temp,dest,true);
    }
    internal void Snapshot(string stage)
    {
        using var file=File.Open(Path.Combine(stage,Name),FileMode.CreateNew,FileAccess.Write,FileShare.None);
        file.Write(raw);
        file.Flush(true);
    }
    // Serialize the last order check and promotion across both editions. A crash
    // after caching still leaves the previous profile usable with its own snapshot.
    internal static void Promote(string work,string stage,Compatibility? plan,Action commit)
    {
        using var gate=File.Open(Guard.Local(Path.Combine(work,"compat.lock")),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        var current=Read(work,Cache);
        CheckOrder(current,plan);
        if(!Same(Installed(stage),plan)) throw new InvalidDataException("Изменился комплект Frontier.fcp.");
        if(plan!=null && !Same(current,plan))
        {
            string temp=Path.Combine(stage,"accepted-"+Guid.NewGuid().ToString("N"));
            using(var file=File.Open(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                file.Write(plan.raw);
                file.Flush(true);
            }
            File.Move(temp,Guard.Local(Path.Combine(work,Cache)),true);
        }
        commit();
    }
}
