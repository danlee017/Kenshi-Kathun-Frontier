// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

// Shared by the .NET Framework bootloader and the .NET 10 client.
// Only the public KFU key can authorize code. It is separate from the FCP data key.
internal sealed class Ticket
{
    internal const int Length=180, Base=1400, Restart=74;
    internal const string Name="Frontier-14.fcu", Active="active.fcu";
    internal readonly int Number, DeltaLength, OutputLength;
    internal readonly string Source, Target, Patch;
    internal static string Label(int number)=>"RC"+(number/100)+(number%100==0?"":"."+(number%100));
    internal string FileName => "Frontier-14-"+Number+".delta";
    internal string Slot => "Client-"+Target.Substring(0,24);
    internal static string Hash(byte[] bytes)
    {
        using(var sha=SHA256.Create()) return Hex(sha.ComputeHash(bytes),0);
    }
    static string Hex(byte[] bytes,int start) => BitConverter.ToString(bytes,start,32).Replace("-","").ToLowerInvariant();
    internal Ticket(byte[] data)
    {
        if(data.Length!=Length || Encoding.ASCII.GetString(data,0,8)!="KFU14.01")
            throw new InvalidDataException("Неверный формат обновления.");
        using(var key=CngKey.Import(ClientIssuer.PublicBlob,CngKeyBlobFormat.EccPublicBlob))
        using(var signer=new ECDsaCng(key))
        using(var sha=SHA256.Create())
            if(!signer.VerifyHash(sha.ComputeHash(data,0,116),data.Skip(116).ToArray()))
                throw new InvalidDataException("Неверная подпись обновления.");
        Number=BitConverter.ToInt32(data,8);
        DeltaLength=BitConverter.ToInt32(data,12);
        OutputLength=BitConverter.ToInt32(data,16);
        Source=Hex(data,20); Target=Hex(data,52); Patch=Hex(data,84);
        if(Number<=Base || Number>999999 || DeltaLength<=0 || DeltaLength>32*1024*1024 ||
            OutputLength<=0 || OutputLength>64*1024*1024 || Target==Source)
            throw new InvalidDataException("Версия или размер обновления вне допустимых границ.");
    }
}
