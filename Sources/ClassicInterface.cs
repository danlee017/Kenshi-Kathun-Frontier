// SPDX-License-Identifier: GPL-3.0-or-later
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Viewer;

// Build the native resources from the player's verified files, in the last local mod.
// The game's own locale and the Workshop folders are never edited.
internal static class ClassicInterface
{
    const string Mod = @"mods\LocalTurretNormal\";
    const string Russian = @"locale\ru_RU\";
    const string Messages = Russian + @"LC_MESSAGES\main.mo";
    const string Fonts = @"gui\fonts\";
    const string StatsLayout = @"gui\layout\Kenshi_StatsWindow.layout";
    const string StatsHash = "28993508FA7775DFBC5B72A1F8F41C42DEFEE8594C99D1F1B4F62CF9F843619B";
    internal const string Catalog = Mod + Messages;
    internal const string CatalogHash = "22B6EE4FDC9F5C9877873DBB91E91AB4EA1ADEE5095A2CB5BE19F7FA84ED3BE4";
    const string TipsHash = "18EC581250C06558C065973CCB8A0809D4F023F451909C90EBBAA651814E841C";
    const string FontsHash = "050961244D6DD6C35F27BD39BDF9F3CD03B7498FFE8A0D586BACD683DE143483";
    static readonly (string Name,string Hash)[] Faces = [
        ("Mount.ttf","A4F614A2EA9D13140EFBE4B091E44222566A8F1045FADE54A6A8B1B0EC8D7861"),
        ("pollock2ctt.ttf","49C018AF897A6E0A5862545F16305DBD6DCFA7954799CDBB48A99395E5A95C73")
    ];

    internal static void Install(string root,IProgress<string> progress,CancellationToken token)
    {
        void Write(string relative,byte[] bytes)
        {
            token.ThrowIfCancellationRequested();
            var file = Guard.Local(Path.Combine(root,relative));
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            using var output = new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None);
            output.Write(bytes);
        }

        token.ThrowIfCancellationRequested();
        progress.Report("Classic RU2 • перевожу навыки, подсказки и интерфейс…");
        var source = File.ReadAllBytes(Guard.Local(Path.Combine(root,Messages)));
        if(Convert.ToHexString(SHA256.HashData(source))!="ED21B6078A28708160FCED17508F5B7E149DBF6D5D3E678306D2569D9D61C683")
            throw new InvalidDataException("Для Classic нужен штатный русский каталог Kenshi — "+Messages);
        var catalog = ReadCatalog(source);
        Translate(catalog);
        Write(Catalog,Compile(catalog));

        var tips = Pairs("RU2Interface");
        var original = File.ReadAllLines(Guard.Local(Path.Combine(root,@"mods\UnknownRegionsAdventures\tips.txt")));
        if(original.Length!=64 || original.Any(s=>!tips.ContainsKey(s.TrimEnd())))
            throw new InvalidDataException("Не совпадают подсказки Project Kathun. Проверьте версию мода.");
        Write(Mod+"tips.txt",Encoding.UTF8.GetBytes(string.Join("\r\n",original.Select(s=>tips[s.TrimEnd()]))));

        // The Russian atlas skips the punctuation used in RU2. Reuse local fonts,
        // including the two faces otherwise available only with a Russian Steam locale.
        const string cyrillic = "<Code range=\"1025 1105\"/>";
        int[] punctuation = [171,187,215,8212,8217,8220,8222,8230];
        var xml = File.ReadAllText(Guard.Local(Path.Combine(root,Russian+Fonts+"kenshi_fonts.xml")));
        var resources = xml.Split("</Resource>");
        for(int i=0;i<resources.Length;i++)
        {
            // In Pollock both × and Ч use glyph 157. Register it only for Ч.
            bool pollock = resources[i].Contains("pollock2ctt.ttf",StringComparison.Ordinal);
            string codes = string.Concat(punctuation.Where(c=>!pollock || c!=215)
                .Select(c=>$"\r\n         <Code range=\"{c} {c}\"/>"));
            resources[i] = resources[i].Replace(cyrillic,cyrillic+codes,StringComparison.Ordinal);
        }
        Write(Mod+Fonts+"kenshi_fonts.xml",Encoding.UTF8.GetBytes(string.Join("</Resource>",resources)));
        foreach(var face in Faces)
            Write(Mod+Fonts+face.Name,File.ReadAllBytes(Guard.Local(Path.Combine(root,Russian+Fonts+face.Name))));

        // Reserve room for Russian skill names and three-digit values at 1280 px.
        // Only horizontal geometry changes. Preserve BOM, captions and widget IDs.
        var layout = File.ReadAllBytes(Guard.Local(Path.Combine(root,"data",StatsLayout)));
        if(Convert.ToHexString(SHA256.HashData(layout))!="F13E283920F85B1B80BB33A2F2ABEDCC0FF6E2D7C653820F532CB0BE2C39BE94")
            throw new InvalidDataException("Для Classic нужен штатный макет Kenshi — "+StatsLayout);
        var wide = Encoding.UTF8.GetString(layout)
            .Replace("0.661458 0.606481","0.875 0.606481")
            .Replace("0.0118671 0.0163934 0.185918","0.0118671 0.0163934 0.138089")
            .Replace("0.213608 0.0163934 0.549842","0.165956 0.0163934 0.597494")
            .Replace("0.209652 0.0409836 0.557753","0.162 0.0409836 0.605405")
            .Replace("0.0283688 0.0483871 0.219858","0.024 0.0483871 0.223")
            .Replace("0.269504 0.0483871 0.219858","0.269 0.0483871 0.251")
            .Replace("0.510638 0.0483871 0.219858","0.542 0.0483871 0.177")
            .Replace("0.751773 0.0483871 0.219858","0.741 0.0483871 0.235")
            .Replace("0.00791139 0.0409836 0.193829","0.00791139 0.0409836 0.146");
        Write(Mod+StatsLayout,Encoding.UTF8.GetBytes(wide));
    }

    internal static void Check(string root,CancellationToken token)
    {
        void Verify(string relative,string hash)
        {
            token.ThrowIfCancellationRequested();
            string path = Guard.Local(Path.Combine(root,relative));
            if(!File.Exists(path) || Guard.Hash(path)!=hash)
                throw new InvalidDataException("Classic RU2 • восстановите файл интерфейса — "+relative);
        }
        Verify(Catalog,CatalogHash);
        Verify(Mod+"tips.txt",TipsHash);
        Verify(Mod+Fonts+"kenshi_fonts.xml",FontsHash);
        Verify(Mod+StatsLayout,StatsHash);
        foreach(var face in Faces) Verify(Mod+Fonts+face.Name,face.Hash);
    }

    // Both bundled RU2 files use single-line msgid/msgstr pairs with JSON quoting.
    static Dictionary<string,string> Pairs(string resource)
    {
        var result = new Dictionary<string,string>(StringComparer.Ordinal);
        using var reader = new StringReader(Encoding.UTF8.GetString(Guard.Embedded(resource)));
        while(reader.ReadLine() is { } id)
        {
            if(id.Length==0) continue;
            if(!id.StartsWith("msgid ",StringComparison.Ordinal) || reader.ReadLine() is not { } value ||
               !value.StartsWith("msgstr ",StringComparison.Ordinal))
                throw new InvalidDataException("Неверная запись RU2 — "+resource);
            result.Add(JsonSerializer.Deserialize<string>(id[6..])!,JsonSerializer.Deserialize<string>(value[7..])!);
        }
        return result;
    }

    static SortedDictionary<string,string> ReadCatalog(byte[] bytes)
    {
        // This SHA-pinned revision has little-endian v0 tables and ASCII source
        // strings. Keep the header and the full NUL-delimited plural entries.
        var rows = new SortedDictionary<string,string>(StringComparer.Ordinal);
        int Read(int offset) => BitConverter.ToInt32(bytes,offset);
        string Text(int at) => Encoding.UTF8.GetString(bytes,Read(at+4),Read(at));
        int count = Read(8), ids = Read(12), translations = Read(16);
        for(int i=0;i<count;i++) rows.Add(Text(ids+8*i),Text(translations+8*i));
        return rows;
    }

    static void Translate(SortedDictionary<string,string> rows)
    {
        // The other seven keys (uppercase classes and "Bow smith") are Meitou-only.
        foreach(var (id,value) in Pairs("RU2Skills"))
            if(rows.ContainsKey(id)) rows[id] = value;
        // Use the native training condition, without assuming Meitou XP rules.
        void LongText(string prefix,string value) =>
            rows[rows.Keys.Single(s=>s.StartsWith(prefix,StringComparison.Ordinal))] = value;
        LongText("When using ranged weapons, this is","Снижает риск задеть союзника на линии огня. Ранения мешают контролировать выстрел.");
        rows["Accidentally shooting your friends"] = "Случайные попадания по союзникам";

        // Kathun-specific UI outside Skills.ru.po, including armour and droid wear.
        rows["Harpoon resistance"] = "Защита от выстрелов";
        rows["Damage vs robots"] = "Урон по дроидам";
        rows["Martial arts"] = "Бой без оружия";
        rows["Martial Arts:"] = "Бой без оружия:";
        rows["Martial arts damage"] = "Урон без оружия";
        rows["Martial arts bonus"] = "Бой без оружия";
        rows["ROBOTICS"] = "РОБОТОТЕХНИКА";
        rows["Skeletons don't need to eat."] = "Дроидам не нужна еда.";
        rows["{1,num} cats added."] = "Получено кредитов: {1,num}.";
        LongText("A rare skill in this day","Безоружному бойцу трудно противостоять вооружённому противнику. Но опытный мастер рукопашного боя, например терас-каси, и сам может стать грозным оружием.");
        LongText("This is your ability to perceive and defend","Чем выше навык, тем чаще боец блокирует удары оружием ближнего боя. Тренируйте защиту наравне с атакой.");
        LongText("HOLD POSITION means","В режиме «Держать позицию» боец остаётся на месте, даже если на союзников напали. Он бьёт врагов в пределах досягаемости и стреляет со своей позиции, но не обходит препятствия ради выстрела.");
        LongText("This limb is severely damaged","Конечность сильно повреждена и нуждается в ремонте. У дроидов такое повреждение со временем не усугубляется.");
        LongText("You have {1} points of wear damage,","Износ снизил максимальное здоровье на {1}. Восстановить его можно на ремонтной койке для дроидов.");
        LongText("You have {1} points of wear damage.","Износ: {1}. Пора пройти обслуживание на ремонтной койке для дроидов.");
        LongText("You appear to be missing a limb.","Вы потеряли конечность.\n\nВместо неё можно установить протез.\n\nИщите протезы у торговцев робототехникой.");
        LongText("Install new limbs using","Откройте окно робототехники в инвентаре персонажа, чтобы установить протез.\n\nДля починки нужен ремкомплект.\nИзнос снижает максимальное здоровье протеза. Восстановить его можно на ремонтной койке для дроидов.");
        LongText("Load game error! Your squad","Ошибка загрузки игры. Компенсация за отряд — 10 000 кредитов.");

        // Only keys in Classic's main.pot. Leave unrelated vanilla translations untouched.
        var messages = JsonSerializer.Deserialize<Dictionary<string,string>>(Guard.Embedded("RU2Messages"))!;
        rows["Ranged"] = messages["Ranged"];
        foreach(string id in new[]{"Downgrade To:","Move","Recovery rate: {1}x","Upgrades To:",
            "You cannot hire any more characters","Hidden","Revert","Roll"}) rows.Add(id,messages[id]);
        const string hire = "You can only hire {1} more character";
        rows.Add(hire+"\0"+hire+"s",messages[hire]+"\0Для найма осталось {1} места.\0Для найма осталось {1} мест.");
        rows.Add("Character Limit Reached","Достигнут лимит персонажей");
        rows.Add("you","ты");
        rows.Add("You will die at {2}","Порог смерти: {2}");
        rows.Add("User Save Location","Запасная папка сохранений");
        rows.Add("Save games to user directory instead of the kenshi install path.\nCurrent location: {1}",
            "Для Classic оставьте флажок снятым. Сохранения хранятся в папке save этого профиля.\nТекущая папка: {1}");
        rows.Add("Toggle hold mode","Держать позицию");
        rows.Add("Terrain Feature Range","Дальность прорисовки рельефа");
        rows.Add("Distant Towns Range","Дальность прорисовки городов");
        rows.Add("Generate Distant Towns","Создавать модели дальних городов");
        rows.Add("Generate distant town meshes for towns that do not yet have them, such as player built towns and modded towns.\nThis may cause issues on some hardware.",
            "Создавать недостающие модели для показа городов вдали, в том числе городов игрока и модов.\nНа некоторых компьютерах возможны сбои.");
        rows.Add("Mega-high (danger!)","Сверхвысокое (осторожно!)");
        rows.Add("HeatHaze","Тепловая дымка");
    }

    // GNU MO revision 0. Keep Kenshi's prime bucket count and one-based double
    // hashing used by Boost.Locale. The lookup key stops before the plural suffix.
    static byte[] Compile(SortedDictionary<string,string> rows)
    {
        const int slots = 2833, header = 28;
        int count = rows.Count;
        if(count>=slots) throw new InvalidDataException("Переполнен каталог Classic.");
        var strings = rows.Keys.Concat(rows.Values).Select(Encoding.UTF8.GetBytes).ToArray();
        int[] table = new int[slots];
        for(int i=0;i<count;i++)
        {
            uint hash = 0;
            foreach(byte c in strings[i])
            {
                if(c==0) break;
                hash = (hash<<4)+c;
                hash = (hash&0x0FFFFFFF)^((hash>>24)&0xF0);
            }
            int slot = (int)(hash%slots), step = 1+(int)(hash%(slots-2));
            while(table[slot]!=0) slot = (slot+step)%slots;
            table[slot] = i+1;
        }
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        writer.Write(0x950412DEu);
        writer.Write(0);
        writer.Write(count);
        writer.Write(header);
        writer.Write(header+8*count);
        writer.Write(slots);
        writer.Write(header+16*count);
        int offset = header+16*count+4*slots;
        foreach(byte[] s in strings)
        {
            writer.Write(s.Length);
            writer.Write(offset);
            offset += s.Length+1;
        }
        foreach(int slot in table) writer.Write(slot);
        foreach(byte[] s in strings) { writer.Write(s); writer.Write((byte)0); }
        return buffer.ToArray();
    }
}
