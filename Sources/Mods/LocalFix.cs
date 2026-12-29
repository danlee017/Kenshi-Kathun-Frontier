using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Viewer;

// Only the known local revisions are supported. No file system or Workshop access.
internal static class LocalFix
{
    const string Kathun = "UnknownRegionsAdventures.mod";

    static byte[] Verify(byte[] data, int length, string digest, string name)
    {
        if (data is null || data.Length != length || Convert.ToHexString(SHA256.HashData(data)) != digest)
            throw new InvalidDataException($"Не совпали размер или SHA-256 файла {name}.");
        return data;
    }

    // FCS strings use a 32-bit byte count, unlike BinaryWriter.Write(string).
    static void Text(BinaryWriter writer, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        writer.Write(bytes.Length);
        writer.Write(bytes);
    }

    public static byte[] ComDroid(byte[] original)
    {
        Verify(original, 8738, "4793140527C821ECA3F77B883126DCAD7637D38D91E89582FB510EF4C264FAE1", "ComDroid v4");
        // Source offsets are specific to the pinned v4. Reworked v124 removes both
        // DodgeRight links in "animation files". Preserve all other bytes and flags.
        using var buffer = new MemoryStream(8646);
        using var writer = new BinaryWriter(buffer);
        writer.Write(original.AsSpan(0, 4));
        writer.Write(704); // v17 header length after removing the DodgeStrafe reference
        writer.Write(original.AsSpan(8, 686 - 8));
        Text(writer, "gamedata.base");
        writer.Write(original.AsSpan(719, 3302 - 719));
        writer.Write(6); // race 10, remove first of seven
        writer.Write(original.AsSpan(3344, 8090 - 3344));
        writer.Write(5); // race 12, remove last of six
        writer.Write(original.AsSpan(8094, 8339 - 8094));
        writer.Write(original.AsSpan(8377));
        return Verify(buffer.ToArray(), 8646,
            "FF01D50A9054A31EEDB66561EFC6E52F4ECC423A0F74E23395E82E89C5ECCB3A", "ComDroid Classic");
    }

    public static byte[] Layout(byte[] vanilla)
    {
        Verify(vanilla, 1939, "FAC58BE2E0354828E1FFBB50987E0C5A887E29F4AB6CFB458B2604993BE590A1",
            "Kenshi_InventoryAnimalWindow.layout");
        // Use the player's existing slot and caption styles. The reference layout
        // drops the BOM and uses LF only inside the new armour block.
        var lines = Encoding.UTF8.GetString(vanilla.AsSpan(3)).Split("\r\n");
        static string Attribute(string line, string key, string value)
        {
            string marker = key + "=\"";
            int start = line.IndexOf(marker, StringComparison.Ordinal) + marker.Length;
            int end = line.IndexOf('"', start);
            return line[..start] + value + line[end..];
        }

        lines[5] = Attribute(lines[5], "position_real", "0.27551 0.32243 0.255102 0.0700935");
        var armour = lines[8..14];
        armour[0] = Attribute(Attribute(armour[0], "name", "armour"), "position_real", "0.026 0.0630841 0.204082 0.3504675");
        armour[1] = Attribute(Attribute(armour[1], "name", "lbArmor"), "position_real", "0.026 0.0186916 0.204082 0.046729");
        armour[2] = Attribute(armour[2], "value", "ARMOR");
        lines[8] = string.Join('\n', armour) + "\r\n" + lines[8];
        return Verify(Encoding.UTF8.GetBytes(string.Join("\r\n", lines)), 2416,
            "3843CACA7026538D10A6F42F4F8D700F5FCBD98654D5EA756D6F0591FC7C9415", "Meitou Animal Inventory");
    }

    public static byte[] Turret()
    {
        var patch = Delta("Local compatibility test", "Reuse the existing turret normal map. Does not ship textures.",
            Kathun, [(44, 1136, @".\mods\UnknownRegionsAdventures\Weapons\ranged\BlasterRifles_normal.dds")],
            "turret blasters", "normal map", fileField: true);
        return Verify(patch, 356, "F7812959AB6288AC97E76DDA8F6163C30E03CD91CE1E85F217623F8AE007BB39", "LocalTurretNormal");
    }

    public static byte[] Moves()
    {
        var rows = new List<(int, int, string)>(14);
        void Group(string name, int weapon, params int[] techniques)
        {
            rows.Add((2, weapon, "KSW." + name));
            foreach (int id in techniques) rows.Add((17, id, "KSW." + name));
        }

        Group("Rancor", 7636, 7629, 7632, 7631);
        Group("Astromech", 1239, 1273, 1274);
        Group("Protocol", 1259, 1271, 1272);
        Group("Lifter", 3208, 3213);
        Group("Gonk", 6640, 6639);
        var patch = Delta("Kenshi Star Wars Edition local", "Only for this verified local profile.",
            "gamedata.base,Newwworld.mod,Dialogue.mod,rebirth.mod," + Kathun + ",ComDroid.mod,RecruitPrisonersSW.mod",
            rows, "", "meitou class", fileField: false);
        return Verify(patch, 1963, "F32CE497D3D5C71EAA4D6E7638E2C94C0B74755B023969A8CAAE1886CA18EC9D", "LocalMoves");
    }

    // FCS 17 deltas with one changed field per existing record.
    static byte[] Delta(string author, string description, string dependencies,
        List<(int Kind, int Id, string Value)> rows, string label, string field, bool fileField)
    {
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        void Size(long offset, long start)
        {
            long end = buffer.Position;
            buffer.Position = offset;
            writer.Write(checked((int)(end - start)));
            buffer.Position = end;
        }

        writer.Write(17);
        writer.Write(0);
        writer.Write(1);
        Text(writer, author);
        Text(writer, description);
        Text(writer, dependencies);
        Text(writer, "");
        writer.Write(1);
        writer.Write(0);
        writer.Write((ushort)0);
        Size(4, 8);
        writer.Write(1);
        writer.Write(rows.Count);
        foreach (var (kind, id, value) in rows)
        {
            long start = buffer.Position;
            writer.Write(0);
            writer.Write(kind);
            writer.Write(0);
            Text(writer, label);
            Text(writer, FormattableString.Invariant($"{id}-{Kathun}"));
            writer.Write(17);
            // Empty boolean, float, integer, vector and quaternion tables.
            for (int i = 0; i < 5; i++) writer.Write(0);
            if (fileField) writer.Write(0); // empty text table
            writer.Write(1);
            Text(writer, field);
            Text(writer, value);
            if (!fileField) writer.Write(0); // empty file table
            writer.Write(0); // references
            writer.Write(0); // instances
            Size(start, start);
        }
        return buffer.ToArray();
    }
}
