class_name HeroStory
extends RefCounted
## Longer character pages for the hero menu: what the myths say, how to play, difficulty (1-3).
## The myth text follows docs/lore/heroes.md ("From the sources"); the tips describe our game.

const DATA := {
	"alp": { difficulty = 1,
		en = ["Alp Er Tunga is the legendary Saka king remembered in Kashgari's Dīwān Lughāt al-Turk, in Kutadgu Bilig and in the Oghuz tales. His name joins alp (brave), er (man) and tonga, the Siberian tiger. What survives of his story is a lament: when he fell, the brave men howled and tore their collars. Later Turkic dynasties, the Karakhanids among them, claimed descent from him.",
			["Stand in front: Brave Man cuts damage from enemies ahead of you by a quarter, and Felt Shield blocks most of it for 3 s.",
			"Use Tiger's Leap to land in the middle of a group and knock them down, then follow up with the sword.",
			"Save Lament of the Brave for a big fight on the Kut Tree: your whole team hits harder while it lasts."]],
		tr = ["Alp Er Tunga, Kaşgarlı Mahmud'un Divanü Lügati't-Türk'ünde, Kutadgu Bilig'de ve Oğuz anlatılarında anılan efsanevi Saka hükümdarıdır. Adı alp (yiğit), er (adam) ve tonga (Sibirya kaplanı) sözlerinden gelir. Hikâyesinden bize kalan bir ağıttır: o düştüğünde alp erler kurt gibi uluyup yakalarını yırttılar. Karahanlılar başta olmak üzere sonraki Türk hanedanları soylarını ona bağladı.",
			["Önde dur: Alp Er, önündeki düşmanlardan gelen hasarı dörtte bir azaltır; Keçe Kalkan 3 sn boyunca çoğunu engeller.",
			"Kaplan Sıçrayışı ile bir grubun ortasına inip onları yere ser, sonra kılıçla devam et.",
			"Yiğitlerin Ağıdı'nı Kut Ağacı'ndaki büyük çatışmaya sakla: sürdüğü sürece bütün takımın daha sert vurur."]] },
	"asena": { difficulty = 2,
		en = ["Asena is the gray she-wolf of the Turkic origin myth. When the Turks were defeated and trapped for centuries in the Ergenekon valley, a smith melted the mountain and the gray wolf led the people out. In another telling she saved a wounded boy, the only survivor of his tribe, and bore the ancestors of the Ashina clan who founded the Göktürk khaganate. One scholar links her to the star Sirius.",
			["You are fast and fragile: strike from the side, then use The Way Out to dash through and away.",
			"Sirius blinds everyone in front of you for 2 s. Open a fight with it so enemies cannot see your team coming.",
			"Leader of the Pack calls three spirit wolves and speeds up nearby allies. Use it to chase down a fleeing team."]],
		tr = ["Asena, Türk köken mitindeki boz dişi kurttur. Yenilgiden sonra yüzyıllarca Ergenekon vadisine kapanan Türkler için bir demirci dağı eritti ve boz kurt halkı dışarı çıkardı. Başka bir anlatıda, boyunun tek sağ kalanı olan yaralı bir oğlanı kurtarır ve Göktürk kağanlığını kuran Aşina boyunun atalarını doğurur. Bir araştırmacı onu Sirius yıldızıyla ilişkilendirir.",
			["Hızlı ama kırılgansın: yandan vur, sonra Çıkış Yolu ile içinden geçip uzaklaş.",
			"Sirius önündeki herkesi 2 sn kör eder. Çatışmayı onunla aç ki düşmanlar takımının geldiğini görmesin.",
			"Sürünün Başı üç ruh kurdu çağırır ve yakındaki dostları hızlandırır. Kaçan bir takımı kovalamak için kullan."]] },
	"mergen": { difficulty = 2,
		en = ["Mergen is the Altai god of the hunt, of abundance and of sound judgment. His name means archer in the Turkic languages and wise in Mongolian. He is shown as a young man with a helmet and a bow, riding a white horse, and white is his colour. He lives on the seventh floor of the sky, son of Kayra and brother of Ülgen.",
			["Patience pays: a full draw doubles your arrow's damage, and shots from high ground hit harder and fly faster.",
			"Mark a dangerous enemy with Judgment: your whole team deals 25% more damage to them.",
			"Set Hunter's Snares where enemies walk to the Kut Tree, and ride White Horse out when someone reaches you."]],
		tr = ["Mergen, Altay'ın av, bolluk ve sağduyu tanrısıdır. Adı Türk dillerinde okçu, Moğolcada bilge demektir. Miğferli ve yaylı, ak at süren bir genç olarak anlatılır; rengi beyazdır. Göğün yedinci katında yaşar; Kayra'nın oğlu, Ülgen'in kardeşidir.",
			["Sabır kazandırır: tam gerilen yay okun hasarını ikiye katlar; yüksekten atılan oklar daha sert vurur ve daha hızlı gider.",
			"Tehlikeli bir düşmanı Sağduyu ile işaretle: bütün takımın ona %25 fazla hasar verir.",
			"Avcı Kapanlarını Kut Ağacı'na giden yollara kur; biri sana ulaşınca Ak At ile uzaklaş."]] },
	"umay": { difficulty = 2,
		en = ["Umay is the mother goddess who protects women, mothers, newborns and souls. She is the Yellow Maiden with sixty golden tresses like rays of sun, almost always shown with a child. She keeps the souls of children yet unborn, mothers tie strings to cradles to call a baby from her, and a sleeping baby's smile means she is near. Od Ana, the spirit of fire, was born from her. She is named in the 8th-century Kül Tigin inscription.",
			["Your bolts of light heal allies and hurt enemies: aim at whoever needs it.",
			"Tie Cradle String to your front-line hero to heal them steadily for 5 s.",
			"Return of the Soul brings fallen allies back where they fell. Wait for a lost fight to turn it around."]],
		tr = ["Umay, kadınları, anneleri, yeni doğanları ve ruhları koruyan ana tanrıçadır. Güneş ışınları gibi altmış altın örgüsü olan Sarı Kız'dır ve neredeyse hep bir çocukla gösterilir. Henüz doğmamış çocukların ruhlarını saklar; anneler bebeği ondan istemek için beşiklere ip bağlar, uyuyan bebeğin gülümsemesi onun yakında olduğunu gösterir. Ateşin ruhu Od Ana ondan doğmuştur. 8. yüzyıl Kül Tigin yazıtında adı geçer.",
			["Işık okların dostları iyileştirir, düşmanları yaralar: kime gerekiyorsa ona nişan al.",
			"Beşik İpi'ni ön saftaki kahramanına bağla, 5 sn boyunca düzenli iyileşsin.",
			"Ruhun Dönüşü düşen dostları düştükleri yerde ayağa kaldırır. Kaybedilmiş bir çatışmayı çevirmek için bekle."]] },
	"tepegoz": { difficulty = 1,
		en = ["Tepegöz is the one-eyed giant of the Book of Dede Korkut, born of a shepherd father and a peri mother and raised beside the hero Basat as a brother. Grown, he terrorised the Oghuz, demanding young men and sheep as tribute, until Basat found his one weakness and killed him. In the tale his peri mother's ring left him wounded only through his eye.",
			["You have the most health in the game, but your one eye takes triple damage: turn away from snipers.",
			"The Peri's Ring makes you immune to everything except hits to the eye for 5 s. Walk into the enemy with it.",
			"Earthshaker opens a crater and stuns everyone close by: land it on the Kut Tree when it is crowded."]],
		tr = ["Tepegöz, Dede Korkut Kitabı'nın tek gözlü devidir. Çoban bir babadan ve peri bir anneden doğmuş, kahraman Basat'ın yanında kardeşi gibi büyümüştür. Büyüyünce Oğuzlardan haraç olarak yiğit ve koyun istemiş, Basat tek zayıf yerini bulup onu öldürene dek Oğuz'u korkutmuştur. Hikâyede peri annesinin yüzüğü yüzünden yalnızca gözünden yaralanabilir.",
			["Oyundaki en yüksek cana sahipsin ama tek gözün üç kat hasar alır: keskin nişancılara arkanı dön.",
			"Perinin Yüzüğü 5 sn boyunca seni göze gelen vuruşlar dışında her şeye karşı korur. Onunla düşmanın içine yürü.",
			"Yer Sarsan bir çukur açar ve yakındaki herkesi sersemletir: Kut Ağacı kalabalıkken kullan."]] },
	"albasti": { difficulty = 3,
		en = ["Albastı is the red spirit of Turkic folk belief, a female demon and a personification of guilt. As Basty she is the spirit of nightmares who rides on sleepers' chests and changes her shape at will.",
			["Fight up close and keep moving: Lung Thief lunges in and heals you for part of the damage.",
			"Shapeshift makes you look like an enemy hero for 6 s. Walk into their back line before you strike.",
			"Guilt: enemies who recently killed your allies take 30% more damage from you. Hunt them first."]],
		tr = ["Albastı, Türk halk inancının kızıl ruhudur; dişi bir cin ve suçluluğun vücut bulmuş hâlidir. Basty adıyla uyuyanların göğsüne binen, istediğinde şekil değiştiren kâbus ruhudur.",
			["Yakından dövüş ve sürekli hareket et: Nefes Hırsızı ileri atılır ve hasarın bir kısmı kadar seni iyileştirir.",
			"Şekil Değiştirme seni 6 sn boyunca bir düşman kahramanı gibi gösterir. Vurmadan önce arka saflarına yürü.",
			"Suçluluk: yakın zamanda dostlarını öldüren düşmanlar senden %30 fazla hasar alır. Önce onları avla."]] },
	"sulmus": { difficulty = 3,
		en = ["Şulmus are the evil spirits that serve Erlik, lord of the underworld. In Turkic belief they rise from below to lead people off the true path and turn them against one another.",
			["Keep your distance and pour curse bolts into the fight; Hex Fan covers a wide area at once.",
			"Lead Astray turns its target around and confuses them: use it on an enemy charging at you.",
			"Up From Below lets you sink into the ground, untouchable, to escape or to reach a new angle."]],
		tr = ["Şulmuslar, yeraltının efendisi Erlik'e hizmet eden kötü ruhlardır. Türk inancında insanları doğru yoldan saptırmak ve birbirine düşürmek için aşağıdan yükselirler.",
			["Mesafeni koru ve çatışmaya lanet okları yağdır; Lanet Yelpazesi geniş bir alanı aynı anda kaplar.",
			"Yoldan Çıkarma hedefini geri çevirir ve şaşırtır: üstüne koşan bir düşmana kullan.",
			"Aşağıdan Yükseliş seni dokunulmaz biçimde yere batırır; kaçmak ya da yeni bir açıya geçmek için kullan."]] },
	"erlik": { difficulty = 2,
		en = ["Erlik is the god of death and of the underworld, Tamag, and the judge of the dead. He lives in a copper palace with golden furniture in the deepest underworld. In one origin story Tengri gave him a hammer and anvil and took them back when he made evil; in another he was the first man, who hid soil from the creator and was cast out. He has nine sons and nine daughters, and the shamans who serve him are the black shamans.",
			["Your black-fire bolts burn enemies and their sparks heal allies near the impact: shoot into crowded fights.",
			"Judge of the Dead raises a fallen enemy's soul as a shade that fights for you.",
			"Copper Palace heals allies inside it quickly and hurts enemies who stay: raise it on the Kut Tree."]],
		tr = ["Erlik, ölümün ve yeraltının (Tamag) tanrısı, ölülerin yargıcıdır. Yeraltının en derin katında, altın eşyalı bakır bir sarayda yaşar. Bir köken anlatısında Tengri ona çekiç ve örs vermiş, kötülük yapınca geri almıştır; bir başkasında yaratıcıdan toprak saklayan ve kovulan ilk insandır. Dokuz oğlu ve dokuz kızı vardır; ona hizmet eden şamanlar kara kamlardır.",
			["Kara ateş okların düşmanları yakar, kıvılcımları isabet yerindeki dostları iyileştirir: kalabalık çatışmalara ateş et.",
			"Ölülerin Yargıcı düşmüş bir düşmanın ruhunu senin için savaşan bir gölge olarak kaldırır.",
			"Bakır Saray içindeki dostları hızla iyileştirir, içinde kalan düşmanlara zarar verir: Kut Ağacı'nda kur."]] },
}


## { story, tips: Array[String], difficulty } in the current language.
## Matchups (#37): [heroes this one does well against, heroes to watch out for], from how the kits meet:
## a shield stops arrows, a pounce or a chest-ride gets past it, an eye shot fells a giant, and so on.
const COUNTERS := {
	alp = [["mergen", "sulmus"], ["albasti", "tepegoz"]],
	asena = [["mergen", "erlik"], ["tepegoz", "alp"]],
	mergen = [["tepegoz", "erlik"], ["asena", "albasti"]],
	umay = [["sulmus", "albasti"], ["asena", "mergen"]],
	tepegoz = [["asena", "umay"], ["mergen", "sulmus"]],
	albasti = [["mergen", "umay"], ["alp", "tepegoz"]],
	sulmus = [["tepegoz", "alp"], ["asena", "mergen"]],
	erlik = [["alp", "tepegoz"], ["asena", "albasti"]],
}


static func get_story(key: String) -> Dictionary:
	var d: Dictionary = DATA.get(key, {})
	if d.is_empty():
		return { story = "", tips = [], difficulty = 1 }
	var t: Array = d.get(Loc.lang, d.en)
	return { story = t[0], tips = t[1], difficulty = d.difficulty }
