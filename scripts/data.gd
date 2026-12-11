class_name GameData
extends RefCounted
## Heroes, kits and balance. Distances are metres, times seconds.

const M := 1.85 ## world scale relative to the first prototype's numbers

enum Kit { TANK, WOLF, ARCHER, HEALER }

## Two sides; in Free-for-all every hero is its own side (0 = the player, blue; everyone else red).
const TEAM_COLOR: Array[Color] = [Color(0.25, 0.85, 0.8), Color(1.0, 0.36, 0.28), Color(1.0, 0.36, 0.28), Color(1.0, 0.36, 0.28), Color(1.0, 0.36, 0.28), Color(1.0, 0.36, 0.28), Color(1.0, 0.36, 0.28), Color(1.0, 0.36, 0.28)]
const TEAM_NAME: Array[String] = ["Tengri's Host", "Erlik's Horde"]
const TEAM_TAGLINE: Array[String] = ["Heroes of the Blue Sky", "Spirits of the underworld"]

const DIFFICULTY_NAME: Array[String] = ["Easy", "Normal", "Hard"]
## x = damage multiplier, y = aim jitter (radians), z = reaction time (s)
const DIFFICULTY: Array[Vector3] = [Vector3(0.55, 0.26, 0.7), Vector3(0.8, 0.14, 0.4), Vector3(1.0, 0.06, 0.2)]
const ALLY := Vector3(0.8, 0.13, 0.35)

static var KITS: Array[Dictionary] = [
	{ id = Kit.TANK, role = "Tank", hp = 525.0, speed = 1.5 * M, radius = 0.32 * M, skill_cd = 9.0, aura = 0.0,
		melee = true, fire_cd = 0.55, damage = 42.0, range = 0.7 * M, arc = 1.7, proj_speed = 0.0, proj_radius = 0.0,
		weapon_text = "Wide melee sweep, 42 damage.",
		skill_text = "Raise a guard for 3 s. Blocks 85% of damage from the front.",
		ult_text = "Slam the ground: a crater opens, every enemy close by is stunned for 1.6 s and takes 70 damage." },
	{ id = Kit.WOLF, role = "Damage", hp = 262.0, speed = 2.1 * M, radius = 0.25 * M, skill_cd = 6.0, aura = 0.0,
		melee = true, fire_cd = 0.28, damage = 22.0, range = 0.5 * M, arc = 1.4, proj_speed = 0.0, proj_radius = 0.0,
		weapon_text = "Fast claw strikes, 22 damage.",
		skill_text = "Leap forward. 55 damage to everyone in the path.",
		ult_text = "Call three spirit wolves that hunt for 7 s." },
	{ id = Kit.ARCHER, role = "Damage", hp = 225.0, speed = 1.75 * M, radius = 0.24 * M, skill_cd = 7.0, aura = 0.0,
		melee = false, fire_cd = 0.42, damage = 30.0, range = 6.4 * M, arc = 0.0, proj_speed = 9.5 * M, proj_radius = 0.08 * M,
		weapon_text = "Long-range shots, 30 damage. Hills block them.",
		skill_text = "Loose a fan of five shots.",
		ult_text = "One shot that crosses the whole field, ploughing a trench through the ground, 170 damage." },
	{ id = Kit.HEALER, role = "Support", hp = 250.0, speed = 1.82 * M, radius = 0.24 * M, skill_cd = 8.0, aura = 13.0,
		melee = false, fire_cd = 0.3, damage = 15.0, range = 4.3 * M, arc = 0.0, proj_speed = 7.2 * M, proj_radius = 0.1 * M,
		weapon_text = "Light bolts, 15 damage. Nearby allies heal over time.",
		skill_text = "Heal every ally around you for 90.",
		ult_text = "Fully heal allies around you and make them untouchable for 3 s." },
]

static var HEROES: Array[Dictionary] = [
	{ key = "alp", name = "Alp Er Tunga", side = 0, kit = Kit.TANK, color = Color("e8b54a"), mark = "helm",
		title = "King of the Saka", weapon = "Khagan's Blade", skill = "Felt Shield", ult = "Roar of Turan",
		lore = "The Saka king of the old laments, mourned in the Divanü Lügati't-Türk. He holds the line so the clans can ride." },
	{ key = "asena", name = "Asena", side = 0, kit = Kit.WOLF, color = Color("c3ccd6"), mark = "",
		title = "The Gray She-Wolf", weapon = "Gray Fangs", skill = "Pounce", ult = "Bozkurt Pack",
		lore = "She nursed the last child of a slaughtered tribe. Her sons became the Ashina, the khans of the Göktürks." },
	{ key = "mergen", name = "Mergen", side = 0, kit = Kit.ARCHER, color = Color("9be37a"), mark = "",
		title = "God of the Hunt", weapon = "Hunter's Bow", skill = "Five Feathers", ult = "Arrow of Tengri",
		lore = "Altai god of the hunt and of sound judgment. His arrow never misses what it was meant for." },
	{ key = "umay", name = "Umay", side = 0, kit = Kit.HEALER, color = Color("f6e6b8"), mark = "",
		title = "Mother of the Hearth", weapon = "Hearth Light", skill = "Mother's Blessing", ult = "Umay's Wings",
		lore = "Goddess who guards mothers and newborns. Where she spreads her wings the hearth fire stays lit." },
	{ key = "tepegoz", name = "Tepegöz", side = 1, kit = Kit.TANK, color = Color("b5834f"), mark = "eye",
		title = "The One-Eyed Giant", weapon = "Shepherd's Club", skill = "Stone Hide", ult = "Earthshaker",
		lore = "Giant of the Book of Dede Korkut, born to a shepherd and a fairy. Only Basat ever found his blind side." },
	{ key = "albasti", name = "Albastı", side = 1, kit = Kit.WOLF, color = Color("ff9a6a"), mark = "hair",
		title = "The Red Night Spirit", weapon = "Night Claws", skill = "Shadow Leap", ult = "Hounds of the Dark",
		lore = "A red-haired spirit that comes in the night. Fast and cruel, and still afraid of cold iron." },
	{ key = "sulmus", name = "Şulmus", side = 1, kit = Kit.ARCHER, color = Color("b98aff"), mark = "horns",
		title = "Erlik's Tempters", weapon = "Curse Bolts", skill = "Hex Fan", ult = "Black Comet",
		lore = "Demons Erlik sends up from below to lead people off the true path." },
	{ key = "erlik", name = "Erlik", side = 1, kit = Kit.HEALER, color = Color("e0566e"), mark = "horns",
		title = "Lord of Tamag", weapon = "Tamag Fire", skill = "Dark Mending", ult = "Throne of Tamag",
		lore = "Brother and rival of Ülgen, ruler of the underworld. He keeps the dead and mends his own with black fire." },
]


static func kit_of(hero: Dictionary) -> Dictionary:
	return KITS[hero.kit]


static func side(s: int) -> Array[Dictionary]:
	var out: Array[Dictionary] = []
	for h in HEROES:
		if h.side == s:
			out.append(h)
	return out


# ------------------------------------------------------------------------------ Turkish texts

const TEAM_NAME_TR: Array[String] = ["Tengri'nin Ordusu", "Erlik'in Ordası"]
const TEAM_TAGLINE_TR: Array[String] = ["Gök kubbenin kahramanları", "Yeraltının ruhları"]
const DIFFICULTY_NAME_TR: Array[String] = ["Kolay", "Normal", "Zor"]

const KITS_TR: Array[Dictionary] = [
	{ role = "Tank",
		weapon_text = "Geniş yakın dövüş savuruşu, 42 hasar.",
		skill_text = "3 sn kalkan kaldır. Önden gelen hasarın %85'ini engeller.",
		ult_text = "Yere vur: bir krater açılır, yakındaki her düşman 1,6 sn sersemler ve 70 hasar alır." },
	{ role = "Hasar",
		weapon_text = "Hızlı pençe darbeleri, 22 hasar.",
		skill_text = "İleri atıl; yolundaki herkese 55 hasar ver.",
		ult_text = "7 sn boyunca avlanan üç ruh kurdu çağır." },
	{ role = "Hasar",
		weapon_text = "Uzun menzilli atışlar, 30 hasar. Tepeler okları keser.",
		skill_text = "Yelpaze biçiminde beş ok fırlat.",
		ult_text = "Tüm alanı geçip yere hendek açan tek bir atış, 170 hasar." },
	{ role = "Destek",
		weapon_text = "Işık okları, 15 hasar. Yakındaki dostlar zamanla iyileşir.",
		skill_text = "Etrafındaki tüm dostlarını 90 can iyileştir.",
		ult_text = "Etrafındaki dostları tamamen iyileştir ve 3 sn dokunulmaz yap." },
]

const HEROES_TR := {
	"alp": { title = "Sakaların Hükümdarı", weapon = "Kağan Kılıcı", skill = "Keçe Kalkan", ult = "Turan'ın Kükreyişi",
		lore = "Divanü Lügati't-Türk'teki sagularda yası tutulan Saka hükümdarı. Boylar atlarını sürebilsin diye safı o tutar." },
	"asena": { title = "Boz Dişi Kurt", weapon = "Boz Dişler", skill = "Atılış", ult = "Bozkurt Sürüsü",
		lore = "Katledilen bir boyun hayatta kalan son çocuğunu emzirdi. Soyundan Göktürk kağanlarının soyu Aşina doğdu." },
	"mergen": { title = "Av Tanrısı", weapon = "Avcı Yayı", skill = "Beş Tüy", ult = "Tengri'nin Oku",
		lore = "Altay inanışında avın ve sağduyunun tanrısı. Oku, hedeflendiği şeyi asla ıskalamaz." },
	"umay": { title = "Ocağın Anası", weapon = "Ocak Işığı", skill = "Ana Duası", ult = "Umay'ın Kanatları",
		lore = "Anaları ve yeni doğanları koruyan tanrıça. Kanatlarını gerdiği yerde ocak sönmez." },
	"tepegoz": { title = "Tek Gözlü Dev", weapon = "Çoban Sopası", skill = "Taş Deri", ult = "Yer Sarsan",
		lore = "Dede Korkut Kitabı'nın devi; bir çobanla bir periden doğdu. Kör noktasını yalnızca Basat buldu." },
	"albasti": { title = "Kızıl Gece Ruhu", weapon = "Gece Pençeleri", skill = "Gölge Sıçrayışı", ult = "Karanlığın Tazıları",
		lore = "Geceleri gelen kızıl saçlı bir ruh. Hızlı ve acımasız; soğuk demirden hâlâ korkar." },
	"sulmus": { title = "Erlik'in Ayartıcıları", weapon = "Lanet Okları", skill = "Büyü Yelpazesi", ult = "Kara Kuyruklu Yıldız",
		lore = "Erlik'in, insanları doğru yoldan saptırmak için yeryüzüne gönderdiği iblisler." },
	"erlik": { title = "Tamu'nun Efendisi", weapon = "Tamu Ateşi", skill = "Kara Şifa", ult = "Tamu Tahtı",
		lore = "Ülgen'in kardeşi ve rakibi, yeraltının hükümdarı. Ölüleri tutar, kendi adamlarını kara ateşle iyileştirir." },
}


## A hero's or kit's text in the interface language (falls back to English).
static func txt(d: Dictionary, field: String) -> String:
	if Loc.lang == "tr":
		if d.has("key") and HEROES_TR.has(d.key) and HEROES_TR[d.key].has(field):
			return HEROES_TR[d.key][field]
		if d.has("id") and not d.has("key") and KITS_TR[d.id].has(field):
			return KITS_TR[d.id][field]
	return String(d[field])


## Bot names: old Turkic personal names (Orkhon inscriptions, Dede Korkut, common Turkic names).
## 41 of them, so stepping by 7 through the list never repeats within a match.
const BOT_NAMES: Array[String] = ["Bilge", "Kutlug", "Tonyukuk", "Kültigin", "Bumin", "Istemi", "Tardu", "Ilteriş",
	"Köl", "Bögü", "Tegin", "Ayaz", "Toygar", "Kaya", "Tonga", "Oguz", "Kıyan", "Bamsı", "Beyrek", "Kazan", "Uruz",
	"Selcan", "Banuçiçek", "Burla", "Ayhan", "Tomris", "Börte", "Alaca", "Sançar", "Yağmur", "Kunduz", "Çağrı",
	"Arslan", "Böri", "Turna", "Doğan", "Ulaş", "Atilla", "Tuğrul", "Kayra", "Umut"]


## The name of the bot in seat `i` of a match; `seed` shifts the whole list so matches differ.
static func bot_name(i: int, seed: int) -> String:
	return BOT_NAMES[(seed + i * 7) % BOT_NAMES.size()]


## Player names: 3-16 letters, digits, spaces, _ or -, Turkish letters included, nothing rude.
static func clean_name(s: String) -> String:
	var out := ""
	for ch in s.strip_edges():
		if ch.to_lower() != ch.to_upper() or ch in "0123456789 _-":
			out += ch
	out = out.strip_edges().left(16)
	var low := out.to_lower().replace("ı", "i").replace("ş", "s").replace("ç", "c").replace("ğ", "g").replace("ö", "o").replace("ü", "u")
	for bad in ["amk", "orospu", "yarrak", "siktir", "sikis", "pic", "fuck", "shit", "bitch", "nigg", "pussy", "whore", "cunt"]:
		if low.contains(bad):
			return ""
	return out if out.length() >= 3 else ""


static func team_name(t: int) -> String:
	t = clampi(t, 0, 1)   # Free-for-all sides 2..7 are foes too
	return TEAM_NAME_TR[t] if Loc.lang == "tr" else TEAM_NAME[t]


static func difficulty_name(d: int) -> String:
	return DIFFICULTY_NAME_TR[d] if Loc.lang == "tr" else DIFFICULTY_NAME[d]
