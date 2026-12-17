using System.Collections.Generic;
using UnityEngine;

namespace Otuken
{
    public enum KitId { Tank = 0, Wolf = 1, Archer = 2, Healer = 3 }

    public sealed class Kit
    {
        public KitId Id;
        public string Role, RoleTr;
        public float Hp, Speed, Radius, SkillCd, Aura;
        public bool Melee;
        public float FireCd, Damage, Range, Arc, ProjSpeed, ProjRadius;
        public string WeaponText, SkillText, UltText;
        public string WeaponTextTr, SkillTextTr, UltTextTr;

        public Kit Clone() => (Kit)MemberwiseClone();
        public string GetRole() => Loc.Lang == "tr" ? RoleTr : Role;
    }

    public sealed class Hero
    {
        public string Key, Name, Mark;
        public string Model;   // GLB under Resources/Heroes/ when the hero borrows another's model (null: Key)
        public int Side;
        public KitId Kit;
        public Color Color;
        public string Title, Weapon, Skill, Ult, Lore;
        public string TitleTr, WeaponTr, SkillTr, UltTr, LoreTr;

        public string GetTitle() => Loc.Lang == "tr" ? TitleTr : Title;
        public string GetLore() => Loc.Lang == "tr" ? LoreTr : Lore;
    }

    /// <summary>Heroes, kits, six-slot abilities, lore stories, matchups, and Turkic bot names.</summary>
    public static class HeroDb
    {
        public const float M = 1.85f; // world scale in metres relative to prototype units

        // Turquoise for ally team (0), red-orange for enemy teams (1..7 in FFA)
        public static readonly Color[] TeamColor =
        {
            new Color(0.25f, 0.85f, 0.80f),
            new Color(1.00f, 0.36f, 0.28f),
            new Color(1.00f, 0.36f, 0.28f),
            new Color(1.00f, 0.36f, 0.28f),
            new Color(1.00f, 0.36f, 0.28f),
            new Color(1.00f, 0.36f, 0.28f),
            new Color(1.00f, 0.36f, 0.28f),
            new Color(1.00f, 0.36f, 0.28f),
        };

        public static readonly string[] TeamNameEn = { "Tengri's Host", "Erlik's Horde" };
        public static readonly string[] TeamNameTr = { "Tengri'nin Ordusu", "Erlik'in Ordası" };
        public static readonly string[] TeamTaglineEn = { "Heroes of the Blue Sky", "Spirits of the underworld" };
        public static readonly string[] TeamTaglineTr = { "Gök kubbenin kahramanları", "Yeraltının ruhları" };
        public static readonly string[] DifficultyNameEn = { "Easy", "Normal", "Hard" };
        public static readonly string[] DifficultyNameTr = { "Kolay", "Normal", "Zor" };

        // x = damage multiplier, y = aim jitter (radians), z = reaction time (s)
        public static readonly Vector3[] Difficulty =
        {
            new Vector3(0.55f, 0.26f, 0.70f),
            new Vector3(0.80f, 0.14f, 0.40f),
            new Vector3(1.00f, 0.06f, 0.20f),
        };
        public static readonly Vector3 AllySkill = new Vector3(0.80f, 0.13f, 0.35f);

        public static string GetTeamName(int t)
        {
            t = Mathf.Clamp(t, 0, 1);
            return Loc.Lang == "tr" ? TeamNameTr[t] : TeamNameEn[t];
        }

        public static string GetDifficultyName(int d)
        {
            d = Mathf.Clamp(d, 0, 2);
            return Loc.Lang == "tr" ? DifficultyNameTr[d] : DifficultyNameEn[d];
        }

        public static readonly Kit[] BaseKits =
        {
            new Kit { Id = KitId.Tank, Role = "Tank", RoleTr = "Tank", Hp = 525f, Speed = 1.5f * M, Radius = 0.32f * M, SkillCd = 9f,
                Melee = true, FireCd = 0.55f, Damage = 42f, Range = 0.7f * M, Arc = 1.7f,
                WeaponText = "Wide melee sweep, 42 damage.", WeaponTextTr = "Geniş yakın dövüş savuruşu, 42 hasar.",
                SkillText = "Raise a guard for 3 s. Blocks 85% of damage from the front.", SkillTextTr = "3 sn kalkan kaldır. Önden gelen hasarın %85'ini engeller.",
                UltText = "Slam the ground: a crater opens, every enemy close by is stunned for 1.6 s and takes 70 damage.", UltTextTr = "Yere vur: bir krater açılır, yakındaki her düşman 1,6 sn sersemler ve 70 hasar alır." },
            new Kit { Id = KitId.Wolf, Role = "Damage", RoleTr = "Hasar", Hp = 262f, Speed = 2.1f * M, Radius = 0.25f * M, SkillCd = 6f,
                Melee = true, FireCd = 0.28f, Damage = 22f, Range = 0.5f * M, Arc = 1.4f,
                WeaponText = "Fast claw strikes, 22 damage.", WeaponTextTr = "Hızlı pençe darbeleri, 22 hasar.",
                SkillText = "Leap forward. 55 damage to everyone in the path.", SkillTextTr = "İleri atıl; yolundaki herkese 55 hasar ver.",
                UltText = "Call three spirit wolves that hunt for 7 s.", UltTextTr = "7 sn boyunca avlanan üç ruh kurdu çağır." },
            new Kit { Id = KitId.Archer, Role = "Damage", RoleTr = "Hasar", Hp = 225f, Speed = 1.75f * M, Radius = 0.24f * M, SkillCd = 7f,
                Melee = false, FireCd = 0.42f, Damage = 30f, Range = 6.4f * M, ProjSpeed = 9.5f * M, ProjRadius = 0.08f * M,
                WeaponText = "Long-range shots, 30 damage. Hills block them.", WeaponTextTr = "Uzun menzilli atışlar, 30 hasar. Tepeler okları keser.",
                SkillText = "Loose a fan of five shots.", SkillTextTr = "Yelpaze biçiminde beş ok fırlat.",
                UltText = "One shot that crosses the whole field, ploughing a trench through the ground, 170 damage.", UltTextTr = "Tüm alanı geçip yere hendek açan tek bir atış, 170 hasar." },
            new Kit { Id = KitId.Healer, Role = "Support", RoleTr = "Destek", Hp = 250f, Speed = 1.82f * M, Radius = 0.24f * M, SkillCd = 8f, Aura = 13f,
                Melee = false, FireCd = 0.30f, Damage = 15f, Range = 4.3f * M, ProjSpeed = 7.2f * M, ProjRadius = 0.10f * M,
                WeaponText = "Light bolts, 15 damage. Nearby allies heal over time.", WeaponTextTr = "Işık okları, 15 hasar. Yakındaki dostlar zamanla iyileşir.",
                SkillText = "Heal every ally around you for 90.", SkillTextTr = "Etrafındaki tüm dostlarını 90 can iyileştir.",
                UltText = "Fully heal allies around you and make them untouchable for 3 s.", UltTextTr = "Etrafındaki dostları tamamen iyileştir ve 3 sn dokunulmaz yap." },
        };

        static Color Hex(int h) => new Color(((h >> 16) & 255) / 255f, ((h >> 8) & 255) / 255f, (h & 255) / 255f);

        public static readonly Hero[] Heroes =
        {
            new Hero { Key = "alp", Name = "Alp Er Tunga", Side = 0, Kit = KitId.Tank, Color = Hex(0xE8B54A), Mark = "helm",
                Title = "King of the Saka", TitleTr = "Sakaların Hükümdarı", Weapon = "Khagan's Blade", WeaponTr = "Kağan Kılıcı", Skill = "Felt Shield", SkillTr = "Keçe Kalkan", Ult = "Lament of the Brave", UltTr = "Yiğitlerin Ağıdı",
                Lore = "The Saka king of the old laments, mourned in the Divanü Lügati't-Türk. He holds the line so the clans can ride.",
                LoreTr = "Divanü Lügati't-Türk'teki sagularda yası tutulan Saka hükümdarı. Boylar atlarını sürebilsin diye safı o tutar." },
            new Hero { Key = "asena", Name = "Asena", Side = 0, Kit = KitId.Wolf, Color = Hex(0xC3CCD6), Mark = "",
                Title = "The Gray She-Wolf", TitleTr = "Boz Dişi Kurt", Weapon = "Fangs of Ergenekon", WeaponTr = "Ergenekon Dişleri", Skill = "Sirius", SkillTr = "Akyıldız", Ult = "Leader of the Pack", UltTr = "Sürünün Başı",
                Lore = "She nursed the last child of a slaughtered tribe. Her sons became the Ashina, the khans of the Göktürks.",
                LoreTr = "Katledilen bir boyun hayatta kalan son çocuğunu emzirdi. Soyundan Göktürk kağanlarının soyu Aşina doğdu." },
            new Hero { Key = "mergen", Name = "Mergen", Side = 0, Kit = KitId.Archer, Color = Hex(0x9BE37A), Mark = "",
                Title = "God of the Hunt", TitleTr = "Av Tanrısı", Weapon = "Bow of the Seventh Sky", WeaponTr = "Yedinci Kat Yayı", Skill = "Judgment", SkillTr = "Sağduyu", Ult = "Arrow of Tengri", UltTr = "Tengri'nin Oku",
                Lore = "Altai god of the hunt and of sound judgment. His arrow never misses what it was meant for.",
                LoreTr = "Altay inanışında avın ve sağduyunun tanrısı. Oku, hedeflendiği şeyi asla ıskalamaz." },
            new Hero { Key = "umay", Name = "Umay", Side = 0, Kit = KitId.Healer, Color = Hex(0xF6E6B8), Mark = "",
                Title = "Mother of the Hearth", TitleTr = "Ocağın Anası", Weapon = "Tresses of Light", WeaponTr = "Işık Saçları", Skill = "Cradle String", SkillTr = "Beşik İpi", Ult = "Return of the Soul", UltTr = "Ruhun Dönüşü",
                Lore = "Goddess who guards mothers and newborns. Where she spreads her wings the hearth fire stays lit.",
                LoreTr = "Anaları ve yeni doğanları koruyan tanrıça. Kanatlarını gerdiği yerde ocak sönmez." },
            new Hero { Key = "tepegoz", Name = "Tepegöz", Side = 1, Kit = KitId.Tank, Color = Hex(0xB5834F), Mark = "eye",
                Title = "The One-Eyed Giant", TitleTr = "Tek Gözlü Dev", Weapon = "Shepherd's Club", WeaponTr = "Çoban Sopası", Skill = "The Peri's Ring", SkillTr = "Peri'nin Yüzüğü", Ult = "Earthshaker", UltTr = "Yer Sarsan",
                Lore = "Giant of the Book of Dede Korkut, born to a shepherd and a fairy. Only Basat ever found his blind side.",
                LoreTr = "Dede Korkut Kitabı'nın devi; bir çobanla bir periden doğdu. Kör noktasını yalnızca Basat buldu." },
            new Hero { Key = "albasti", Name = "Albastı", Side = 1, Kit = KitId.Wolf, Color = Hex(0xFF9A6A), Mark = "hair",
                Title = "The Red Night Spirit", TitleTr = "Kızıl Gece Ruhu", Weapon = "Night Claws", WeaponTr = "Gece Pençeleri", Skill = "Ride the Chest", SkillTr = "Göğse Binme", Ult = "Nightmare", UltTr = "Karabasan",
                Lore = "A red-haired spirit that comes in the night. Fast and cruel, and still afraid of cold iron.",
                LoreTr = "Geceleri gelen kızıl saçlı bir ruh. Hızlı ve acımasız; soğuk demirden hâlâ korkar." },
            new Hero { Key = "sulmus", Name = "Şulmus", Side = 1, Kit = KitId.Archer, Color = Hex(0xB98AFF), Mark = "horns",
                Title = "Erlik's Tempters", TitleTr = "Erlik'in Ayartıcıları", Weapon = "Curse Bolts", WeaponTr = "Lanet Okları", Skill = "Lead Astray", SkillTr = "Yoldan Çıkarma", Ult = "Black Comet", UltTr = "Kara Kuyruklu Yıldız",
                Lore = "Demons Erlik sends up from below to lead people off the true path.",
                LoreTr = "Erlik'in, insanları doğru yoldan saptırmak için yeryüzüne gönderdiği iblisler." },
            new Hero { Key = "erlik", Name = "Erlik", Side = 1, Kit = KitId.Healer, Color = Hex(0xE0566E), Mark = "horns",
                Title = "Lord of Tamag", TitleTr = "Tamu'nun Efendisi", Weapon = "Tamu Fire", WeaponTr = "Tamu Ateşi", Skill = "Judge of the Dead", SkillTr = "Ölülerin Yargıcı", Ult = "Copper Palace", UltTr = "Bakır Saray",
                Lore = "Brother and rival of Ülgen, ruler of the underworld. He keeps the dead and mends his own with black fire.",
                LoreTr = "Ülgen'in kardeşi ve rakibi, yeraltının hükümdarı. Ölüleri tutar, kendi adamlarını kara ateşle iyileştirir." },
            new Hero { Key = "bozkurt", Name = "Bozkurt", Side = 0, Kit = KitId.Wolf, Color = Hex(0x8FA9BC), Mark = "", Model = "asena",
                Title = "Guide of Ergenekon", TitleTr = "Ergenekon'un Kılavuzu",
                Lore = "The grey wolf who led the Turks out of Ergenekon after the iron mountain was melted. He finds the way, and the prey.",
                LoreTr = "Demir dağ eritildikten sonra Türkleri Ergenekon'dan çıkaran boz kurt. Yolu da avı da o bulur." },
            new Hero { Key = "ulgen", Name = "Ülgen", Side = 0, Kit = KitId.Archer, Color = Hex(0x8FD6FF), Mark = "", Model = "mergen",
                Title = "Lord of the Sky", TitleTr = "Göğün Efendisi",
                Lore = "The creator god of the Altai, enthroned on the sixteenth floor of the sky. He strikes Erlik's servants with lightning.",
                LoreTr = "Göğün on altıncı katında oturan Altay'ın yaratıcı tanrısı. Erlik'in hizmetkârlarını yıldırımla çarpar." },
            new Hero { Key = "sahmaran", Name = "Şahmaran", Side = 1, Kit = KitId.Archer, Color = Hex(0x5FD38A), Mark = "hair", Model = "albasti",
                Title = "Queen of Serpents", TitleTr = "Yılanların Şahı",
                Lore = "Half woman, half serpent, queen of the snakes beneath the earth. Her wisdom heals; her venom does not.",
                LoreTr = "Yarı kadın yarı yılan, yer altındaki yılanların şahı. Bilgeliği iyileştirir, zehri iyileştirmez." },
            new Hero { Key = "kam", Name = "Kara Kam", Side = 1, Kit = KitId.Healer, Color = Hex(0xD9A441), Mark = "horns", Model = "umay",
                Title = "Shaman of the Lower World", TitleTr = "Alt Dünyanın Kamı",
                Lore = "A black shaman whose drum carries him down to Erlik's realm. He bargains with spirits for his allies' lives.",
                LoreTr = "Davulu onu Erlik'in diyarına indiren kara kam. Dostlarının canı için ruhlarla pazarlık eder." },
        };

        public static Hero Find(string key)
        {
            for (int i = 0; i < Heroes.Length; i++)
                if (Heroes[i].Key == key) return Heroes[i];
            return Heroes[0];
        }

        public static int IndexOf(Hero h)
        {
            for (int i = 0; i < Heroes.Length; i++)
                if (Heroes[i] == h || (h != null && Heroes[i].Key == h.Key)) return i;
            return 0;
        }

        public static Kit KitFor(Hero h)
        {
            var k = BaseKits[(int)h.Kit].Clone();
            HeroScripts.Get(h.Key)?.TuneKit(k);
            switch (h.Key)
            {
                case "tepegoz": k.Hp = 700f; k.Damage = 48f; k.FireCd = 0.65f; k.Range = 0.8f * M; k.Arc = 1.9f; break;
                case "albasti": k.Damage = 24f; k.FireCd = 0.26f; break;
                case "erlik": k.Aura = 0f; k.ProjSpeed = 8.0f * M; break;
            }
            return k;
        }

        public static Vector2 PoolsFor(string key)
        {
            var hs = HeroScripts.Get(key);
            if (hs != null) return hs.Pools;
            switch (key)
            {
                case "alp": return new Vector2(150f, 0f);
                case "tepegoz": return new Vector2(200f, 0f);
                case "erlik": return new Vector2(75f, 0f);
                case "umay": return new Vector2(0f, 75f);
                case "sulmus": return new Vector2(0f, 75f);
                case "albasti": return new Vector2(0f, 50f);
                default: return Vector2.zero;
            }
        }

        public static List<Hero> Side(int side)
        {
            var list = new List<Hero>(4);
            foreach (var h in Heroes) if (h.Side == side) list.Add(h);
            return list;
        }

        public static readonly string[] BotNames =
        {
            "Bilge", "Kutlug", "Tonyukuk", "Kültigin", "Bumin", "Istemi", "Tardu", "Ilteriş",
            "Köl", "Bögü", "Tegin", "Ayaz", "Toygar", "Kaya", "Tonga", "Oguz", "Kıyan", "Bamsı", "Beyrek", "Kazan", "Uruz",
            "Selcan", "Banuçiçek", "Burla", "Ayhan", "Tomris", "Börte", "Alaca", "Sançar", "Yağmur", "Kunduz", "Çağrı",
            "Arslan", "Böri", "Turna", "Doğan", "Ulaş", "Atilla", "Tuğrul", "Kayra", "Umut"
        };

        public static string BotName(int seat, int seed) => BotNames[Mathf.Abs(seed + seat * 7) % BotNames.Length];

        static readonly string[] BadWords = { "amk", "orospu", "yarrak", "siktir", "sikis", "pic", "fuck", "shit", "bitch", "nigg", "pussy", "whore", "cunt" };

        public static string CleanName(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new System.Text.StringBuilder();
            foreach (char ch in s.Trim())
                if (char.IsLetterOrDigit(ch) || ch == ' ' || ch == '_' || ch == '-') sb.Append(ch);
            string res = sb.ToString().Trim();
            if (res.Length > 16) res = res.Substring(0, 16);
            string low = res.ToLowerInvariant().Replace("ı", "i").Replace("ş", "s").Replace("ç", "c").Replace("ğ", "g").Replace("ö", "o").Replace("ü", "u");
            foreach (var bad in BadWords) if (low.Contains(bad)) return "";
            return res.Length >= 3 ? res : "";
        }
    }

    /// <summary>Every hero's six abilities (fire, alt, skill, skill2, ult, passive) and cooldowns.</summary>
    public static class AbilityData
    {
        public static readonly string[] Slots = { "fire", "alt", "skill", "skill2", "ult", "passive" };

        static readonly Dictionary<string, float[]> Cooldowns = new Dictionary<string, float[]>
        {
            // [alt, skill, skill2]
            ["alp"] = new[] { 4.0f, 9.0f, 8.0f },
            ["asena"] = new[] { 1.2f, 10.0f, 7.0f },
            ["mergen"] = new[] { 10.0f, 9.0f, 8.0f },
            ["umay"] = new[] { 8.0f, 10.0f, 9.0f },
            ["tepegoz"] = new[] { 5.0f, 12.0f, 11.0f },
            ["albasti"] = new[] { 5.0f, 10.0f, 12.0f },
            ["sulmus"] = new[] { 7.0f, 9.0f, 9.0f },
            ["erlik"] = new[] { 4.0f, 14.0f, 12.0f },
        };

        public static float Cooldown(string heroKey, string slot)
        {
            if (!Cooldowns.TryGetValue(heroKey, out var cd)) cd = HeroScripts.Get(heroKey)?.Cooldowns ?? Cooldowns["alp"];
            switch (slot)
            {
                case "alt": return cd[0];
                case "skill": return cd[1];
                case "skill2": return cd[2];
                default: return 0f;
            }
        }

        // key: "hero:slot" -> [EnName, EnDesc, TrName, TrDesc]
        static readonly Dictionary<string, string[]> Text = new Dictionary<string, string[]>
        {
            ["alp:fire"] = new[] { "Khagan's Blade", "A heavy sweeping sword, 42 damage.", "Kağan Kılıcı", "Ağır, geniş savuruşlu kılıç, 42 hasar." },
            ["alp:alt"] = new[] { "Short Axe", "Throws a short axe in an arc, 50 damage.", "Kısa Balta", "Kavis çizerek giden kısa bir balta fırlatır, 50 hasar." },
            ["alp:skill"] = new[] { "Felt Shield", "Raise the felt shield for 3 s: blocks 85% of damage from the front.", "Keçe Kalkan", "Keçe kalkanı 3 sn kaldırır; önden gelen hasarın %85'ini engeller." },
            ["alp:skill2"] = new[] { "Tiger's Leap", "Tonga, the tiger: a long pounce. Enemies where he lands are knocked down and take 40 damage.", "Kaplan Sıçrayışı", "Tonga, yani kaplan: uzun bir sıçrayış. İndiği yerdeki düşmanlar yere serilir ve 40 hasar alır." },
            ["alp:ult"] = new[] { "Lament of the Brave", "For 8 s nearby allies deal 25% more damage and gain overhealth. If he falls, the bonus doubles.", "Yiğitlerin Ağıdı", "8 sn boyunca yakındaki dostlar %25 fazla hasar verir. Bu sürede düşerse etki ikiye katlanır." },
            ["alp:passive"] = new[] { "Brave Man", "Takes 25% less damage from enemies in front of him.", "Alp Er", "Karşısındaki düşmanlardan %25 daha az hasar alır." },

            ["asena:fire"] = new[] { "Fangs of Ergenekon", "Twin curved blades, fast strikes of 22 damage.", "Ergenekon Dişleri", "İkiz kavisli bıçaklar; hızlı darbeler, 22 hasar." },
            ["asena:alt"] = new[] { "Sling", "A slung stone for short-range harassment, 20 damage.", "Sapan", "Yakın mesafeden taciz için sapan taşı, 20 hasar." },
            ["asena:skill"] = new[] { "Sirius", "A flare of starlight blinds enemies in front of her for 2 s and reveals them.", "Akyıldız", "Bir yıldız parıltısı önündeki düşmanları 2 sn kör eder ve yerlerini gösterir." },
            ["asena:skill2"] = new[] { "The Way Out", "A dash that cuts through enemies (45 damage) and leaves a shining trail that speeds allies up.", "Ergenekon'dan Çıkış", "Düşmanları biçen bir atılış (45 hasar); ardında dostları hızlandıran parlak bir iz bırakır." },
            ["asena:ult"] = new[] { "Leader of the Pack", "Three spirit wolves join the hunt for 7 s; nearby allies run 30% faster and see every enemy.", "Sürünün Başı", "Üç ruh kurdu 7 sn ava katılır; yakındaki dostlar %30 hızlı koşar ve tüm düşmanları görür." },
            ["asena:passive"] = new[] { "Sole Survivor", "The first time an ally near her would die, they live on with 1 health.", "Tek Kurtulan", "Yakınındaki bir dost ilk kez ölecekken 1 canla hayatta kalır." },

            ["mergen:fire"] = new[] { "Bow of the Seventh Sky", "Patient shots hit harder: 30 damage, up to 60 at full draw.", "Yedinci Kat Yayı", "Sabırlı atış daha sert vurur: 30 hasar, tam gerilişte 60'a kadar." },
            ["mergen:alt"] = new[] { "Hunter's Snare", "Sets a snare; the first enemy to step in is held for 1.5 s.", "Avcı Kapanı", "Bir kapan kurar; içine ilk basan düşman 1,5 sn kıpırdayamaz." },
            ["mergen:skill"] = new[] { "Judgment", "Marks the enemy in his sights for 6 s: they take 25% more damage and stay visible.", "Sağduyu", "Nişangâhındaki düşmanı 6 sn işaretler: %25 fazla hasar alır ve görünür kalır." },
            ["mergen:skill2"] = new[] { "White Horse", "A fast mounted dash where he moves or looks.", "Ak At", "Ak atına biner: baktığı yöne hızlı bir atlı atılış." },
            ["mergen:ult"] = new[] { "Arrow of Tengri", "A seeking arrow that pierces everything and ploughs a trench, 170 damage.", "Tengri'nin Oku", "Her şeyi delip geçen, toprağı yaran güdümlü bir ok, 170 hasar." },
            ["mergen:passive"] = new[] { "Seventh Floor", "Shooting from higher ground: 20% more damage and faster arrows.", "Yedinci Kat", "Yüksekten atış: %20 fazla hasar ve daha hızlı oklar." },

            ["umay:fire"] = new[] { "Tresses of Light", "Bolts of light: 15 damage to enemies, 20 healing to allies they touch.", "Işık Saçları", "Işık okları: düşmana 15 hasar, değdiği dosta 20 can." },
            ["umay:alt"] = new[] { "Mother's Blessing", "Heals every ally around her for 90.", "Ana Duası", "Etrafındaki tüm dostlarını 90 can iyileştirir." },
            ["umay:skill"] = new[] { "Cradle String", "Tethers an ally for 5 s, healing them and pulling them toward her.", "Beşik İpi", "Bir dostu 5 sn bağlar, iyileştirir ve yanına çeker." },
            ["umay:skill2"] = new[] { "Od Ana's Spark", "A thrown ember sets the ground alight; enemies in it burn and cannot be healed.", "Od Ana'nın Kıvılcımı", "Fırlatılan kor toprağı tutuşturur; içindeki düşmanlar yanar ve iyileşemez." },
            ["umay:ult"] = new[] { "Return of the Soul", "Fallen allies nearby rise again where they fell, and allies around her are fully healed.", "Ruhun Dönüşü", "Yakında düşen dostlar düştükleri yerde dirilir, etrafındakiler tamamen iyileşir." },
            ["umay:passive"] = new[] { "She Is Near", "Allies near her slowly regain health.", "Yanındadır", "Yakınındaki dostların canı yavaşça yenilenir." },

            ["tepegoz:fire"] = new[] { "Shepherd's Club", "Wide sweeps of a tree-trunk club, 48 damage.", "Çoban Sopası", "Ağaç gövdesinden sopayla geniş savuruşlar, 48 hasar." },
            ["tepegoz:alt"] = new[] { "Stamp", "Stamps the ground: a shockwave ahead, 35 damage, slowing enemies.", "Yere Basış", "Yeri tepikler: önüne yayılan bir sarsıntı, 35 hasar ve yavaşlatma." },
            ["tepegoz:skill"] = new[] { "The Peri's Ring", "For 5 s only hits to his eye can wound him.", "Peri'nin Yüzüğü", "5 sn boyunca onu yalnızca gözüne gelen darbeler yaralayabilir." },
            ["tepegoz:skill2"] = new[] { "Toll of Sheep", "Grabs an enemy and swallows them for 2 s, then spits them out.", "Koyun Haracı", "Bir düşmanı kapıp 2 sn yutar, sonra tükürür." },
            ["tepegoz:ult"] = new[] { "Earthshaker", "Slams the ground: a crater opens, everyone close by is stunned for 1.6 s and takes 70 damage.", "Yer Sarsan", "Yere vurur: bir krater açılır, yakındaki herkes 1,6 sn sersemler ve 70 hasar alır." },
            ["tepegoz:passive"] = new[] { "Giant", "A huge health pool, but his one eye takes triple damage.", "Dev", "Canı çok yüksektir, ama tek gözüne gelen darbe üç kat hasar verir." },

            ["albasti:fire"] = new[] { "Night Claws", "Fast claw slashes, 24 damage.", "Gece Pençeleri", "Hızlı pençe darbeleri, 24 hasar." },
            ["albasti:alt"] = new[] { "Lung Thief", "A lunging strike, 35 damage, healing her for as much.", "Ciğer Hırsızı", "Atılarak vurur, 35 hasar ve o kadar can kazanır." },
            ["albasti:skill"] = new[] { "Ride the Chest", "Leaps onto an enemy for 2.5 s; they cannot fight back and take damage.", "Göğse Binme", "Bir düşmanın üstüne 2,5 sn atlar; karşılık veremez ve hasar alır." },
            ["albasti:skill2"] = new[] { "Shapeshift", "For 6 s wears the shape of an enemy hero until she strikes.", "Kılık Değiştirme", "6 sn bir düşman kahramanın suretine bürünür; vurana dek düşmanlar onu kendilerinden sanır." },
            ["albasti:ult"] = new[] { "Nightmare", "For 6 s enemies around her lose their sight and deal 30% less damage.", "Karabasan", "6 sn boyunca etrafındaki düşmanların gözü kararır ve %30 az hasar verirler." },
            ["albasti:passive"] = new[] { "Guilt", "Enemies who recently killed her allies take 30% more damage from her.", "Suçluluk", "Yakın zamanda dostlarını öldüren düşmanlar ondan %30 fazla hasar alır." },

            ["sulmus:fire"] = new[] { "Curse Bolts", "Bolts of curses, 30 damage.", "Lanet Okları", "Lanet okları, 30 hasar." },
            ["sulmus:alt"] = new[] { "Hex Fan", "Looses a fan of five curse bolts.", "Büyü Yelpazesi", "Yelpaze biçiminde beş lanet oku fırlatır." },
            ["sulmus:skill"] = new[] { "Lead Astray", "A bolt that turns its target around and confuses their movement for 2.5 s.", "Yoldan Çıkarma", "Hedefini 2,5 sn yolundan şaşırtan bir ok." },
            ["sulmus:skill2"] = new[] { "Up From Below", "Sinks into the ground, untouchable, and moves fast for 1.5 s.", "Yeraltından Gelen", "Toprağa gömülür, 1,5 sn dokunulmaz olur ve hızla ilerler." },
            ["sulmus:ult"] = new[] { "Black Comet", "Calls a black comet down where aimed: a crater opens and enemies take up to 130 damage.", "Kara Kuyruklu Yıldız", "Nişan aldığı yere kara bir kuyruklu yıldız indirir: krater açılır, 130'a kadar hasar verir." },
            ["sulmus:passive"] = new[] { "Tempter", "Hits steal ultimate charge from the enemy.", "Ayartıcı", "Vuruşları düşmanın nihai güç dolumundan çalar." },

            ["erlik:fire"] = new[] { "Tamu Fire", "Bolts of black fire: 15 damage and a burn; sparks heal allies near the impact.", "Tamu Ateşi", "Kara ateş okları: 15 hasar ve yanma; kıvılcımlar çarpma yerindeki dostları iyileştirir." },
            ["erlik:alt"] = new[] { "Anvil Strike", "A blow of the smith's hammer, 40 damage, throwing enemies back.", "Örs Darbesi", "Demirci çekiciyle bir darbe, 40 hasar; düşmanları geri savurur." },
            ["erlik:skill"] = new[] { "Judge of the Dead", "A fallen enemy's soul rises as a shade that fights for him for 8 s.", "Ölülerin Yargıcı", "Düşmüş bir düşmanın ruhu 8 sn onun için savaşan bir gölge olarak kalkar." },
            ["erlik:skill2"] = new[] { "Hidden Soil", "Hides an ally underground for 3 s, untouchable and healing.", "Saklı Toprak", "Bir dostu 3 sn toprağa gizler; dokunulmaz olur ve iyileşir." },
            ["erlik:ult"] = new[] { "Copper Palace", "His palace of copper rises for 8 s: allies inside heal quickly, enemies are slowed and burn.", "Bakır Saray", "Bakır sarayı 8 sn yükselir: içindeki dostlar hızla iyileşir, düşmanlar yavaşlar ve yanar." },
            ["erlik:passive"] = new[] { "Tribute", "Gains ultimate charge whenever anyone dies near him.", "Haraç", "Yakınında biri öldüğünde nihai güç kazanır." },
        };

        public static string NameOf(string heroKey, string slot)
        {
            if (Text.TryGetValue(heroKey + ":" + slot, out var e) || (HeroScripts.Get(heroKey)?.Texts.TryGetValue(slot, out e) ?? false)) return Loc.Lang == "tr" ? e[2] : e[0];
            return slot;
        }

        public static string TextOf(string heroKey, string slot)
        {
            if (Text.TryGetValue(heroKey + ":" + slot, out var e) || (HeroScripts.Get(heroKey)?.Texts.TryGetValue(slot, out e) ?? false)) return Loc.Lang == "tr" ? e[3] : e[1];
            return "";
        }
    }

    public static class HeroStory
    {
        public struct Entry
        {
            public int Difficulty;
            public string StoryEn, StoryTr;
            public string[] TipsEn, TipsTr;
            public string[] StrongAgainst, WeakAgainst;
        }

        static readonly Dictionary<string, Entry> Data = new Dictionary<string, Entry>
        {
            ["alp"] = new Entry { Difficulty = 1,
                StoryEn = "Alp Er Tunga is the legendary Saka king remembered in Kashgari's Diwan Lughat al-Turk, in Kutadgu Bilig and in the Oghuz tales. His name joins alp (brave), er (man) and tonga, the Siberian tiger. When he fell, the brave men howled and tore their collars.",
                StoryTr = "Alp Er Tunga, Kaşgarlı Mahmud'un Divanü Lügati't-Türk'ünde, Kutadgu Bilig'de ve Oğuz anlatılarında anılan efsanevi Saka hükümdarıdır. O düştüğünde alp erler kurt gibi uluyup yakalarını yırttılar.",
                TipsEn = new[] { "Stand in front: Brave Man cuts frontal damage by 25%, and Felt Shield blocks 85% for 3 s.", "Use Tiger's Leap to land in a group and knock them down.", "Save Lament of the Brave for a big fight: your whole team hits harder." },
                TipsTr = new[] { "Önde dur: Alp Er ön hasarı dörtte bir azaltır; Keçe Kalkan 3 sn çoğunu engeller.", "Kaplan Sıçrayışı ile grubun ortasına inip onları yere ser.", "Yiğitlerin Ağıdı'nı büyük çatışmaya sakla: bütün takımın daha sert vurur." },
                StrongAgainst = new[] { "mergen", "sulmus" }, WeakAgainst = new[] { "albasti", "tepegoz" } },
            ["asena"] = new Entry { Difficulty = 2,
                StoryEn = "Asena is the gray she-wolf of the Turkic origin myth. When a smith melted the iron mountain of Ergenekon, the gray wolf led the people out; in another telling she saved the last boy of his tribe and bore the Ashina clan.",
                StoryTr = "Asena, Türk köken mitindeki boz dişi kurttur. Demirci Ergenekon dağını erittiğinde halkı dışarı çıkardı; başka bir anlatıda boyunun son çocuğunu kurtarıp Aşina soyunu doğurdu.",
                TipsEn = new[] { "Strike from the side, then use The Way Out to dash through and speed up allies.", "Sirius blinds everyone in front of you for 2 s.", "Leader of the Pack calls three spirit wolves and hastens nearby allies." },
                TipsTr = new[] { "Yandan vur, sonra Ergenekon'dan Çıkış ile içlerinden geçip dostları hızlandır.", "Akyıldız önündeki herkesi 2 sn kör eder.", "Sürünün Başı üç ruh kurdu çağırır ve yakındaki dostları hızlandırır." },
                StrongAgainst = new[] { "mergen", "erlik" }, WeakAgainst = new[] { "tepegoz", "alp" } },
            ["mergen"] = new Entry { Difficulty = 2,
                StoryEn = "Mergen is the Altai god of the hunt, abundance and sound judgment, riding a white horse on the seventh floor of the sky, son of Kayra and brother of Ülgen.",
                StoryTr = "Mergen, Altay'ın av, bolluk ve sağduyu tanrısıdır; göğün yedinci katında ak at sürer, Kayra'nın oğlu ve Ülgen'in kardeşidir.",
                TipsEn = new[] { "A full draw doubles arrow damage, and shots from high ground hit 20% harder.", "Mark priority targets with Judgment (+25% damage taken).", "Place Hunter's Snares on flanks and escape with White Horse." },
                TipsTr = new[] { "Tam gerilen yay hasarı ikiye katlar; yüksekten atılan oklar %20 sert vurur.", "Tehlikeli düşmanı Sağduyu ile işaretle (%25 fazla hasar).", "Avcı Kapanlarını geçişlere kur, Ak At ile uzaklaş." },
                StrongAgainst = new[] { "tepegoz", "erlik" }, WeakAgainst = new[] { "asena", "albasti" } },
            ["umay"] = new Entry { Difficulty = 2,
                StoryEn = "Umay is the mother goddess who guards mothers, newborns and souls — the Yellow Maiden with sixty golden tresses, named in the 8th-century Kül Tigin inscription. Od Ana, spirit of fire, was born from her.",
                StoryTr = "Umay, anaları, yeni doğanları ve ruhları koruyan ana tanrıçadır; 8. yüzyıl Kül Tigin yazıtında adı geçer. Ateşin ruhu Od Ana ondan doğmuştur.",
                TipsEn = new[] { "Your light bolts heal allies and hurt enemies.", "Tie Cradle String to your front-line hero for steady healing.", "Return of the Soul revives fallen allies where they fell." },
                TipsTr = new[] { "Işık okların dostları iyileştirir, düşmanları yaralar.", "Beşik İpi'ni ön saftaki kahramana bağla.", "Ruhun Dönüşü düşen dostları düştükleri yerde ayağa kaldırır." },
                StrongAgainst = new[] { "sulmus", "albasti" }, WeakAgainst = new[] { "asena", "mergen" } },
            ["tepegoz"] = new Entry { Difficulty = 1,
                StoryEn = "Tepegöz is the one-eyed giant of the Book of Dede Korkut, born of a shepherd and a peri mother whose ring left him vulnerable only through his eye.",
                StoryTr = "Tepegöz, Dede Korkut Kitabı'nın tek gözlü devidir; peri annesinin yüzüğü yüzünden yalnızca gözünden yaralanabilir.",
                TipsEn = new[] { "Highest health in the game, but eye hits deal 3x damage.", "The Peri's Ring blocks all non-headshot damage for 5 s.", "Swallow dangerous enemies with Toll of Sheep and slam crowds with Earthshaker." },
                TipsTr = new[] { "Oyundaki en yüksek cana sahipsin ama tek gözün 3 kat hasar alır.", "Peri'nin Yüzüğü 5 sn göze gelmeyen her hasarı engeller.", "Koyun Haracı ile düşmanı yut, Yer Sarsan ile krater aç." },
                StrongAgainst = new[] { "asena", "umay" }, WeakAgainst = new[] { "mergen", "sulmus" } },
            ["albasti"] = new Entry { Difficulty = 3,
                StoryEn = "Albastı is the red night spirit of Turkic folk belief, personification of guilt and nightmares who rides sleepers' chests and shifts her shape at will.",
                StoryTr = "Albastı, Türk halk inancının kızıl gece ruhudur; uyuyanların göğsüne çöken ve kılık değiştiren kâbus ruhudur.",
                TipsEn = new[] { "Lung Thief lunges in and heals you for the damage dealt.", "Shapeshift disguises you as an enemy hero for 6 s until you strike.", "Guilt deals 30% bonus damage to enemies who recently killed your allies." },
                TipsTr = new[] { "Ciğer Hırsızı ileri atılır ve verdiği hasar kadar iyileştirir.", "Kılık Değiştirme seni vurana dek 6 sn düşman gibi gösterir.", "Suçluluk dostlarını yeni öldürenlere %30 fazla hasar verir." },
                StrongAgainst = new[] { "mergen", "umay" }, WeakAgainst = new[] { "alp", "tepegoz" } },
            ["sulmus"] = new Entry { Difficulty = 3,
                StoryEn = "Şulmus are the evil tempter spirits serving Erlik, rising from below to lead travellers off the true path.",
                StoryTr = "Şulmuslar, Erlik'e hizmet eden ve insanları doğru yoldan saptırmak için yeraltından çıkan kötü ruhlardır.",
                TipsEn = new[] { "Pour curse bolts from mid-range and spread Hex Fan into crowds.", "Lead Astray reverses an enemy's controls for 2.5 s.", "Sink underground with Up From Below to reposition untouchably." },
                TipsTr = new[] { "Mesafeni koru, Büyü Yelpazesi ile kalabalığı vur.", "Yoldan Çıkarma düşmanın yönünü 2,5 sn ters çevirir.", "Yeraltından Gelen ile toprağa gömülüp dokunulmaz kaç." },
                StrongAgainst = new[] { "tepegoz", "alp" }, WeakAgainst = new[] { "asena", "mergen" } },
            ["erlik"] = new Entry { Difficulty = 2,
                StoryEn = "Erlik is the lord of Tamag, the underworld, and judge of the dead, ruling from a copper palace in the deepest layer below the earth.",
                StoryTr = "Erlik, ölümün ve yeraltının (Tamag) efendisi, ölülerin yargıcıdır; en derin katta bakır bir sarayda hüküm sürer.",
                TipsEn = new[] { "Black-fire bolts burn foes and heal nearby allies on impact.", "Judge of the Dead raises a fallen enemy's ghost shade to fight for you.", "Copper Palace heals allies inside and slows/burns enemies." },
                TipsTr = new[] { "Kara ateş okların düşmanı yakar, çarpma yerindeki dostları iyileştirir.", "Ölülerin Yargıcı düşmüş bir düşmanın gölgesini savaştırır.", "Bakır Saray içindeki dostları iyileştirir, düşmanları yakar." },
                StrongAgainst = new[] { "alp", "tepegoz" }, WeakAgainst = new[] { "asena", "albasti" } },
        };

        public static Entry Get(string key)
        {
            if (Data.TryGetValue(key, out var e)) return e;
            var hs = HeroScripts.Get(key);
            return hs != null && hs.Story.StoryEn != null ? hs.Story : Data["alp"];
        }
    }
}
