// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

internal static partial class Prepare
{
    static readonly string Updates=Path.Combine(App,"Updates");
    static readonly string Active=Path.Combine(Updates,Ticket.Active);
    static readonly string BaseDir=Path.Combine(App,"Launcher");
    static readonly string Session=Guid.NewGuid().ToString("N");
    static readonly Dictionary<string,string> Pins=new Dictionary<string,string>(StringComparer.Ordinal);
    const string Dll="KenshiViewer.dll";

    static FileStream LockUpdates()
    {
        if(App.StartsWith(@"\\") || new DriveInfo(Path.GetPathRoot(App)).DriveType!=DriveType.Fixed)
            throw new IOException("Нужен локальный диск.");
        for(var d=new DirectoryInfo(App);d!=null;d=d.Parent) Plain(d.FullName);
        Directory.CreateDirectory(Updates);
        Plain(Updates);
        string gate=Path.Combine(Updates,"session.lock");
        if(File.Exists(gate)) Plain(gate);
        try { return File.Open(gate,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None); }
        catch(IOException) { throw new IOException("Закройте другой экземпляр Frontier Client."); }
    }
    static byte[] ReadExact(string file,int length)
    {
        Plain(file);
        using(var input=File.OpenRead(file))
        {
            if(input.Length!=length) throw new InvalidDataException("Неверная длина "+Path.GetFileName(file));
            byte[] data=new byte[length];
            for(int offset=0;offset<length;)
            {
                int n=input.Read(data,offset,length-offset);
                if(n==0) throw new EndOfStreamException();
                offset+=n;
            }
            return data;
        }
    }
    static void WriteNew(string path,byte[] data)
    {
        using(var file=File.Open(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        {
            file.Write(data,0,data.Length);
            file.Flush(true);
        }
    }
    static Ticket Current()
    {
        try { return new Ticket(ReadExact(Active,Ticket.Length)); }
        catch(FileNotFoundException) { return null; }
    }
    static string ResolveClient(Ticket ticket)
    {
        if(ticket==null) return Path.Combine(BaseDir,"KenshiViewer.exe");
        if(ticket.Source!=Pins[Dll]) throw new InvalidDataException("Другая базовая версия клиента.");
        string dir=Path.Combine(App,ticket.Slot);
        Plain(dir);
        if(Directory.GetFileSystemEntries(dir).Length!=Pins.Count) throw new InvalidDataException("Изменён состав клиента.");
        foreach(var pin in Pins)
        {
            string path=Path.Combine(dir,pin.Key);
            int size=pin.Key==Dll?ticket.OutputLength:checked((int)new FileInfo(Path.Combine(BaseDir,pin.Key)).Length);
            if(Ticket.Hash(ReadExact(path,size))!=(pin.Key==Dll?ticket.Target:pin.Value))
                throw new InvalidDataException("SHA-256 не совпадает • "+pin.Key);
        }
        return Path.Combine(dir,"KenshiViewer.exe");
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Input {
        internal IntPtr Start;
        internal UIntPtr Size;
        internal int Editable;
    }
    [DllImport("msdelta.dll",ExactSpelling=true,SetLastError=true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    static extern bool ApplyDeltaProvidedB(long flags,Input source,Input delta,IntPtr output,UIntPtr length);
    static byte[] Apply(byte[] source,byte[] delta,int targetSize)
    {
        byte[] target=new byte[targetSize];
        var handles=new GCHandle[3];
        try
        {
            handles[0]=GCHandle.Alloc(source,GCHandleType.Pinned);
            handles[1]=GCHandle.Alloc(delta,GCHandleType.Pinned);
            handles[2]=GCHandle.Alloc(target,GCHandleType.Pinned);
            if(!ApplyDeltaProvidedB(0,
                new Input{Start=handles[0].AddrOfPinnedObject(),Size=(UIntPtr)source.Length},
                new Input{Start=handles[1].AddrOfPinnedObject(),Size=(UIntPtr)delta.Length},
                handles[2].AddrOfPinnedObject(),(UIntPtr)target.Length))
                throw new IOException("Не удалось применить пакет обновления. Код "+Marshal.GetLastWin32Error());
            return target;
        }
        finally { foreach(var handle in handles) if(handle.IsAllocated) handle.Free(); }
    }

    static void Activate(string runtime,Ticket previous)
    {
        var pending=Path.Combine(Updates,"pending-"+Session);
        Plain(pending);
        var bytes=ReadExact(Path.Combine(pending,Ticket.Name),Ticket.Length);
        var next=new Ticket(bytes);
        if(next.Number<=(previous==null?Ticket.Base:previous.Number) || next.Source!=Pins[Dll])
            throw new InvalidDataException("Версия или база обновления не подходит.");
        var delta=ReadExact(Path.Combine(pending,next.FileName),next.DeltaLength);
        var source=File.ReadAllBytes(Path.Combine(BaseDir,Dll));
        if(Ticket.Hash(delta)!=next.Patch || Ticket.Hash(source)!=next.Source)
            throw new InvalidDataException("Изменились файлы обновления.");
        var target=Apply(source,delta,next.OutputLength);
        if(Ticket.Hash(target)!=next.Target) throw new InvalidDataException("Неверный результат обновления.");
        var slot=Path.Combine(App,next.Slot);
        if(!Directory.Exists(slot))
        {
            var stage=Path.Combine(pending,"build");
            Directory.CreateDirectory(stage);
            Plain(stage);
            foreach(string name in Pins.Keys)
                WriteNew(Path.Combine(stage,name),name==Dll?target:File.ReadAllBytes(Path.Combine(BaseDir,name)));
            Directory.Move(stage,slot);
        }
        Launcher=ResolveClient(next);
        var pointer=Path.Combine(pending,"next");
        var backup=Path.Combine(pending,"previous");
        WriteNew(pointer,bytes);
        // Only this signed pointer switches. The base and previous client remain intact.
        if(previous==null) File.Move(pointer,Active);
        else File.Replace(pointer,Active,backup);
        try
        {
            if(RunClient(runtime,"--probe "+next.Number)!=0) throw new IOException("Самопроверка "+Ticket.Label(next.Number)+" не пройдена.");
        }
        catch(Exception ex)
        {
            if(previous==null) File.Move(Active,Path.Combine(pending,"failed"));
            else File.Replace(backup,Active,null);
            Launcher=ResolveClient(previous);
            throw new IOException("Выполнен откат. "+ex.Message,ex);
        }
        Report("Установлен "+Ticket.Label(next.Number)+" • пакет "+next.DeltaLength+" байт.",100);
        foreach(var name in new[]{Ticket.Name,next.FileName,"previous"})
            try { File.Delete(Path.Combine(pending,name)); } catch(IOException) {} catch(UnauthorizedAccessException) {}
        try { Directory.Delete(pending); } catch(IOException) {} catch(UnauthorizedAccessException) {}
    }
    static int SessionRun(string runtime,string command)
    {
        while(true)
        {
            Ticket current=Current();
            Launcher=ResolveClient(current);
            int result=RunClient(runtime,command);
            if(result!=Ticket.Restart || (command!="" && command!="--update")) return result;
            Activate(runtime,current);
            if(command!="") return 0;
        }
    }
}
