class_name AbilityData
extends RefCounted
## Every hero's six abilities, each drawn from their story (see docs/lore/heroes.md):
## fire (primary weapon), alt (secondary fire), skill (E), skill2 (Shift), ult (Q) and passive.
## Each entry: [English name, English text, Turkish name, Turkish text]. Cooldowns in seconds.

const SLOTS: Array[String] = ["fire", "alt", "skill", "skill2", "ult", "passive"]

const M := GameData.M

## Per-hero changes to the kit they share (GameData.KITS): health, weapon and healing aura.
const WEAPON := {
	"tepegoz": { hp = 700.0, damage = 48.0, fire_cd = 0.65, range = 0.8 * M, arc = 1.9 },
	"albasti": { damage = 24.0, fire_cd = 0.26 },
	"erlik": { aura = 0.0, proj_speed = 8.0 * M },
}

const COOLDOWN := {
	"alp": { alt = 4.0, skill = 9.0, skill2 = 8.0 },
	"asena": { alt = 1.2, skill = 10.0, skill2 = 7.0 },
	"mergen": { alt = 10.0, skill = 9.0, skill2 = 8.0 },
	"umay": { alt = 8.0, skill = 10.0, skill2 = 9.0 },
	"tepegoz": { alt = 5.0, skill = 12.0, skill2 = 11.0 },
	"albasti": { alt = 5.0, skill = 10.0, skill2 = 12.0 },
	"sulmus": { alt = 7.0, skill = 9.0, skill2 = 9.0 },
	"erlik": { alt = 4.0, skill = 14.0, skill2 = 12.0 },
}

const TEXT := {
	"alp": {
		fire = ["Khagan's Blade", "A heavy sweeping sword, 42 damage.",
			"Kağan Kılıcı", "Ağır, geniş savuruşlu kılıç, 42 hasar."],
		alt = ["Short Axe", "Throws a short axe in an arc, 50 damage.",
			"Kısa Balta", "Kavis çizerek giden kısa bir balta fırlatır, 50 hasar."],
		skill = ["Felt Shield", "Raise the felt shield for 3 s: blocks 85% of damage from the front.",
			"Keçe Kalkan", "Keçe kalkanı 3 sn kaldırır; önden gelen hasarın %85'ini engeller."],
		skill2 = ["Tiger's Leap", "Tonga, the tiger: a long pounce. Enemies where he lands are knocked down and take 40 damage.",
			"Kaplan Sıçrayışı", "Tonga, yani kaplan: uzun bir sıçrayış. İndiği yerdeki düşmanlar yere serilir ve 40 hasar alır."],
		ult = ["Lament of the Brave", "The brave men howl and tear their collars: for 8 s nearby allies deal 25% more damage. If he falls in that time, the bonus doubles.",
			"Yiğitlerin Ağıdı", "Alp erler ağlaşıp yakalarını yırtar: 8 sn boyunca yakındaki dostlar %25 fazla hasar verir. Bu sürede düşerse etki ikiye katlanır."],
		passive = ["Brave Man", "Takes 25% less damage from enemies in front of him.",
			"Alp Er", "Karşısındaki düşmanlardan %25 daha az hasar alır."],
	},
	"asena": {
		fire = ["Fangs of Ergenekon", "Twin curved blades, fast strikes of 22 damage.",
			"Ergenekon Dişleri", "İkiz kavisli bıçaklar; hızlı darbeler, 22 hasar."],
		alt = ["Sling", "A slung stone for short-range harassment, 20 damage.",
			"Sapan", "Yakın mesafeden taciz için sapan taşı, 20 hasar."],
		skill = ["Sirius", "The wolf as the dog star: a flare of starlight blinds enemies in front of her for 2 s and reveals them.",
			"Akyıldız", "Kurdun yıldızı Akyıldız: bir yıldız parıltısı önündeki düşmanları 2 sn kör eder ve yerlerini gösterir."],
		skill2 = ["The Way Out", "She led the people out of the sealed valley: a dash that cuts through enemies (45 damage) and leaves a shining trail that speeds allies up.",
			"Ergenekon'dan Çıkış", "Halkı kapalı vadiden o çıkardı: düşmanları biçen bir atılış (45 hasar); ardında dostları hızlandıran parlak bir iz bırakır."],
		ult = ["Leader of the Pack", "Three spirit wolves join the hunt for 7 s; nearby allies run 30% faster and see every enemy.",
			"Sürünün Başı", "Üç ruh kurdu 7 sn ava katılır; yakındaki dostlar %30 hızlı koşar ve tüm düşmanları görür."],
		passive = ["Sole Survivor", "She saved the last boy: the first time an ally near her would die, they live on with 1 health.",
			"Tek Kurtulan", "Son çocuğu o kurtardı: yakınındaki bir dost ilk kez ölecekken 1 canla hayatta kalır."],
	},
	"mergen": {
		fire = ["Bow of the Seventh Sky", "Patient shots hit harder: 30 damage, up to 60 at full draw.",
			"Yedinci Kat Yayı", "Sabırlı atış daha sert vurur: 30 hasar, tam gerilişte 60'a kadar."],
		alt = ["Hunter's Snare", "Sets a snare; the first enemy to step in is held for 1.5 s.",
			"Avcı Kapanı", "Bir kapan kurar; içine ilk basan düşman 1,5 sn kıpırdayamaz."],
		skill = ["Judgment", "The god of sound judgment marks the enemy in his sights for 6 s: they take 25% more damage and stay visible.",
			"Sağduyu", "Sağduyu tanrısı nişangâhındaki düşmanı 6 sn işaretler: %25 fazla hasar alır ve görünür kalır."],
		skill2 = ["White Horse", "He rides a white horse: a fast mounted dash where he looks.",
			"Ak At", "Ak atına biner: baktığı yöne hızlı bir atlı atılış."],
		ult = ["Arrow of Tengri", "His arrow never misses what it was meant for: a seeking arrow that pierces everything and ploughs a trench, 170 damage.",
			"Tengri'nin Oku", "Oku hedefini asla şaşırmaz: her şeyi delip geçen, toprağı yaran güdümlü bir ok, 170 hasar."],
		passive = ["Seventh Floor", "Shooting from higher ground: 20% more damage and faster arrows.",
			"Yedinci Kat", "Yüksekten atış: %20 fazla hasar ve daha hızlı oklar."],
	},
	"umay": {
		fire = ["Tresses of Light", "Bolts of light: 15 damage to enemies, 20 healing to allies they touch.",
			"Işık Saçları", "Işık okları: düşmana 15 hasar, değdiği dosta 20 can."],
		alt = ["Mother's Blessing", "Heals every ally around her for 90.",
			"Ana Duası", "Etrafındaki tüm dostlarını 90 can iyileştirir."],
		skill = ["Cradle String", "The string tied to a cradle to call a child: tethers an ally for 5 s, healing them and pulling them to her.",
			"Beşik İpi", "Çocuğu çağırmak için beşiğe bağlanan ip: bir dostu 5 sn bağlar, iyileştirir ve yanına çeker."],
		skill2 = ["Od Ana's Spark", "Fire born from Umay: a thrown ember sets the ground alight; enemies in it burn and cannot be healed.",
			"Od Ana'nın Kıvılcımı", "Umay'dan doğan ateş: fırlatılan kor toprağı tutuşturur; içindeki düşmanlar yanar ve iyileşemez."],
		ult = ["Return of the Soul", "She keeps and returns souls: fallen allies nearby rise again where they fell, and allies around her are fully healed.",
			"Ruhun Dönüşü", "Ruhları saklar ve geri verir: yakında düşen dostlar düştükleri yerde dirilir, etrafındakiler tamamen iyileşir."],
		passive = ["She Is Near", "Allies near her slowly regain health.",
			"Yanındadır", "Yakınındaki dostların canı yavaşça yenilenir."],
	},
	"tepegoz": {
		fire = ["Shepherd's Club", "Wide sweeps of a tree-trunk club, 48 damage.",
			"Çoban Sopası", "Ağaç gövdesinden sopayla geniş savuruşlar, 48 hasar."],
		alt = ["Stamp", "Stamps the ground: a shockwave ahead, 35 damage, slowing enemies.",
			"Yere Basış", "Yeri tepikler: önüne yayılan bir sarsıntı, 35 hasar ve yavaşlatma."],
		skill = ["The Peri's Ring", "His fairy mother's ring: for 5 s only hits to his eye can wound him.",
			"Peri'nin Yüzüğü", "Peri anasının yüzüğü: 5 sn boyunca onu yalnızca gözüne gelen darbeler yaralayabilir."],
		skill2 = ["Toll of Sheep", "He demanded young men and sheep: grabs an enemy and swallows them for 2 s, then spits them out.",
			"Koyun Haracı", "Yiğit ve koyun haracı isterdi: bir düşmanı kapıp 2 sn yutar, sonra tükürür."],
		ult = ["Earthshaker", "Slams the ground: a crater opens, everyone close by is stunned for 1.6 s and takes 70 damage.",
			"Yer Sarsan", "Yere vurur: bir krater açılır, yakındaki herkes 1,6 sn sersemler ve 70 hasar alır."],
		passive = ["Giant", "A huge health pool, but his one eye takes triple damage.",
			"Dev", "Canı çok yüksektir, ama tek gözüne gelen darbe üç kat hasar verir."],
	},
	"albasti": {
		fire = ["Night Claws", "Fast claw slashes, 24 damage.",
			"Gece Pençeleri", "Hızlı pençe darbeleri, 24 hasar."],
		alt = ["Lung Thief", "She steals the breath of the living: a lunging strike, 35 damage, healing her for as much.",
			"Ciğer Hırsızı", "Canlıların nefesini çalar: atılarak vurur, 35 hasar ve o kadar can kazanır."],
		skill = ["Ride the Chest", "She rides on sleepers' chests: leaps onto an enemy for 2.5 s; they cannot fight back and take damage.",
			"Göğse Binme", "Uyuyanların göğsüne çöker: bir düşmanın üstüne 2,5 sn atlar; karşılık veremez ve hasar alır."],
		skill2 = ["Shapeshift", "A shapeshifter: for 6 s she wears the shape of an enemy hero, and enemies take her for one of their own until she strikes.",
			"Kılık Değiştirme", "Kılıktan kılığa girer: 6 sn bir düşman kahramanın suretine bürünür; vurana dek düşmanlar onu kendilerinden sanır."],
		ult = ["Nightmare", "The spirit of nightmares: for 6 s enemies around her lose their sight and deal 30% less damage.",
			"Karabasan", "Kâbusların ruhu: 6 sn boyunca etrafındaki düşmanların gözü kararır ve %30 az hasar verirler."],
		passive = ["Guilt", "Enemies who recently killed her allies take 30% more damage from her.",
			"Suçluluk", "Yakın zamanda dostlarını öldüren düşmanlar ondan %30 fazla hasar alır."],
	},
	"sulmus": {
		fire = ["Curse Bolts", "Bolts of curses, 30 damage.",
			"Lanet Okları", "Lanet okları, 30 hasar."],
		alt = ["Hex Fan", "Looses a fan of five curse bolts.",
			"Büyü Yelpazesi", "Yelpaze biçiminde beş lanet oku fırlatır."],
		skill = ["Lead Astray", "Erlik sends them to lead people off the true path: a bolt that turns its target around for 2.5 s.",
			"Yoldan Çıkarma", "Erlik onları insanları doğru yoldan saptırmaya gönderir: hedefini 2,5 sn yolundan şaşırtan bir ok."],
		skill2 = ["Up From Below", "They rise from the underworld: sinks into the ground, untouchable, and moves fast for 1.5 s.",
			"Yeraltından Gelen", "Yeraltından çıkıp gelirler: toprağa gömülür, 1,5 sn dokunulmaz olur ve hızla ilerler."],
		ult = ["Black Comet", "Calls a black comet down where it aims: a crater opens and everyone close by takes up to 130 damage.",
			"Kara Kuyruklu Yıldız", "Nişan aldığı yere kara bir kuyruklu yıldız indirir: bir krater açılır, yakındaki herkes 130'a kadar hasar alır."],
		passive = ["Tempter", "Her hits steal a little ultimate charge from the enemy.",
			"Ayartıcı", "Vuruşları düşmanın nihai güç dolumundan biraz çalar."],
	},
	"erlik": {
		fire = ["Tamu Fire", "Bolts of black fire: 15 damage and a burn; sparks heal allies near the impact.",
			"Tamu Ateşi", "Kara ateş okları: 15 hasar ve yanma; kıvılcımlar çarpma yerindeki dostları iyileştirir."],
		alt = ["Anvil Strike", "A blow of the smith's hammer, 40 damage, throwing enemies back.",
			"Örs Darbesi", "Demirci çekiciyle bir darbe, 40 hasar; düşmanları geri savurur."],
		skill = ["Judge of the Dead", "The judge of the dead: a fallen enemy's soul rises as a shade that fights for him for 8 s.",
			"Ölülerin Yargıcı", "Ölülerin yargıcı: düşmüş bir düşmanın ruhu 8 sn onun için savaşan bir gölge olarak kalkar."],
		skill2 = ["Hidden Soil", "The first man hid soil from the creator: hides an ally underground for 3 s, untouchable and healing.",
			"Saklı Toprak", "İlk insan Yaratıcı'dan toprak saklamıştı: bir dostu 3 sn toprağa gizler; dokunulmaz olur ve iyileşir."],
		ult = ["Copper Palace", "His palace of copper rises for 8 s: allies inside heal quickly, enemies inside are slowed and burn.",
			"Bakır Saray", "Bakır sarayı 8 sn yükselir: içindeki dostlar hızla iyileşir, düşmanlar yavaşlar ve yanar."],
		passive = ["Tribute", "Gains ultimate charge whenever anyone dies near him.",
			"Haraç", "Yakınında biri öldüğünde nihai güç kazanır."],
	},
}


## Name and description of one ability in the interface language.
static func name_of(key: String, slot: String) -> String:
	var e: Array = TEXT[key][slot]
	return e[2] if Loc.lang == "tr" else e[0]


static func text_of(key: String, slot: String) -> String:
	var e: Array = TEXT[key][slot]
	return e[3] if Loc.lang == "tr" else e[1]


static func cooldown(key: String, slot: String) -> float:
	return COOLDOWN[key][slot]


## The hero's own copy of their kit, with WEAPON changes applied.
static func kit_for(hero: Dictionary) -> Dictionary:
	var k := GameData.kit_of(hero).duplicate()
	k.merge(WEAPON.get(hero.key, {}), true)
	return k
