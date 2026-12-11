class_name VoiceLines
extends Node
## Hero voice lines (#40): what each hero says on using a skill or their ultimate, on a takedown,
## on falling and on spawning. The words live here, in Turkish and English; the recordings go in
## res://assets/lines/<hero>/<event>_<lang>_<n>.ogg (n = 1, 2, ...) and are used where they exist.
## Until a line is recorded it shows only as a caption (Settings → Sound → Subtitles).
##
## Rules, as in modern hero shooters:
## - An ultimate is heard by everyone, loud and without distance; enemies hear the hero's "enemy"
##   version, a threat rather than a rallying cry.
## - Other lines are heard from the hero's position, within LINE_RANGE metres.
## - One hero never speaks more often than every COOLDOWN seconds (ultimates excepted), and only
##   some casts get a line at all, so the field doesn't turn into chatter.
## - Each hero has a voice: pitch, and Erlik's lines echo as if from under the earth.

const LINE_RANGE := 22.0
const COOLDOWN := 4.0
## event -> chance that it gets a line (the ultimate always does)
const CHANCE := { skill = 0.55, skill2 = 0.55, ult = 1.0, kill = 0.6, death = 0.8, spawn = 0.35 }
## hero -> [pitch, bus]: Tepegöz rumbles, Albastı is thin, Erlik echoes.
const VOICE := {
	alp = [0.97, "Lines"], asena = [1.04, "Lines"], mergen = [1.0, "Lines"], umay = [1.05, "Lines"],
	tepegoz = [0.78, "Lines"], albasti = [1.1, "Lines"], sulmus = [0.92, "Lines"], erlik = [0.86, "LinesEcho"],
}

## hero -> event -> [english, turkish]. "ult_enemy" is what the other side hears.
const TEXT := {
	alp = {
		skill = ["Felt holds, steel breaks!", "Keçe tutar, çelik kırılır!"],
		skill2 = ["Tonga leaps!", "Tonga atılır!"],
		ult = ["Brave men, tear your collars! To me!", "Yakanızı yırtın, alpler! Bana!"],
		ult_enemy = ["Hear the lament of the brave!", "Alplerin ağıdını duyun!"],
		kill = ["The tiger does not miss.", "Kaplan ıskalamaz."],
		death = ["The world... is turning...", "Dünya... döner..."],
		spawn = ["The Saka stand with me.", "Sakalar benimle."],
	},
	asena = {
		skill = ["See the dog star!", "Çolpan'a bak!"],
		skill2 = ["Follow me out!", "Ardımdan gelin!"],
		ult = ["The pack runs with us!", "Sürü bizimle koşuyor!"],
		ult_enemy = ["You hear the pack. Run.", "Sürüyü duydun. Kaç."],
		kill = ["The wolf feeds.", "Kurt doydu."],
		death = ["Ergenekon... remember...", "Ergenekon'u... unutma..."],
		spawn = ["The grey wolf leads.", "Boz kurt önde."],
	},
	mergen = {
		skill = ["Judged.", "Hüküm verildi."],
		skill2 = ["White horse, ride!", "Ak at, koş!"],
		ult = ["Tengri guides this arrow!", "Bu oku Tengri yönlendirir!"],
		ult_enemy = ["No shield stops Tengri's arrow.", "Tengri'nin okunu kalkan durdurmaz."],
		kill = ["As it was meant.", "Yazılan buydu."],
		death = ["I missed... once.", "Bir kez... ıskaladım."],
		spawn = ["My eye is clear.", "Gözüm açık."],
	},
	umay = {
		skill = ["Hold the cradle string!", "Beşik ipine tutun!"],
		skill2 = ["Burn, Od Ana!", "Yan, Od Ana!"],
		ult = ["Your souls are in my keeping. Rise!", "Canlarınız bende. Kalkın!"],
		ult_enemy = ["The Mother calls her children home.", "Ana yavrularını çağırıyor."],
		kill = ["Go to the earth.", "Toprağa dön."],
		death = ["My children...", "Yavrularım..."],
		spawn = ["I watch over you.", "Üzerinizdeyim."],
	},
	tepegoz = {
		skill = ["Mother's ring!", "Anamın yüzüğü!"],
		skill2 = ["Tribute!", "Haraç!"],
		ult = ["The earth shakes!", "Yer sarsılsın!"],
		ult_enemy = ["I'll grind you into the ground!", "Sizi toprağa gömerim!"],
		kill = ["Sixty sheep, one more man.", "Altmış koyun, bir yiğit daha."],
		death = ["My eye! My eye!", "Gözüm! Gözüm!"],
		spawn = ["Bring me young men.", "Getirin bana yiğitleri."],
	},
	albasti = {
		skill = ["Sleep... I'm on your chest.", "Uyu... göğsündeyim."],
		skill2 = ["Who am I now?", "Şimdi ben kimim?"],
		ult = ["Dream with me...", "Benimle düş gör..."],
		ult_enemy = ["Close your eyes. Close them.", "Kapat gözlerini. Kapat."],
		kill = ["Sweet dreams.", "Tatlı düşler."],
		death = ["My hair... untied...", "Saçım... çözüldü..."],
		spawn = ["They're asleep. Good.", "Uyuyorlar. İyi."],
	},
	sulmus = {
		skill = ["Wrong way!", "Yanlış yol!"],
		skill2 = ["Down below!", "Aşağıya!"],
		ult = ["A black star falls!", "Kara yıldız düşüyor!"],
		ult_enemy = ["Look up. It's coming.", "Yukarı bak. Geliyor."],
		kill = ["Lost forever.", "Yolunu yitirdi."],
		death = ["Back to the dark...", "Karanlığa dönüş..."],
		spawn = ["Erlik sends me.", "Beni Erlik gönderdi."],
	},
	erlik = {
		skill = ["The underworld answers.", "Yeraltı cevap verir."],
		skill2 = ["Rise, servants.", "Kalkın, kullarım."],
		ult = ["All souls come to me in the end!", "Sonunda bütün canlar bana gelir!"],
		ult_enemy = ["Your soul is already mine.", "Canın zaten benim."],
		kill = ["Another for my halls.", "Sarayıma bir can daha."],
		death = ["I'll be waiting below.", "Aşağıda beklerim."],
		spawn = ["The khan of the underworld walks.", "Yeraltının hanı yürüyor."],
	},
}

## Captions on screen: {name, text, col, t} — the newest last.
var captions: Array[Dictionary] = []
var _last := {}               ## unit instance id -> time of their last line
var _player2d: AudioStreamPlayer
var _players3d: Array[AudioStreamPlayer3D] = []
var _next3d := 0
var _files := {}              ## "hero/event_lang" -> Array of existing paths (looked up once)
var played := 0               ## lines that played or were captioned (test log)


func _ready() -> void:
	Settings.apply_audio()
	if AudioServer.get_bus_index("LinesEcho") < 0:   # Erlik: a dark echo, then into the Lines bus
		AudioServer.add_bus()
		var b := AudioServer.bus_count - 1
		AudioServer.set_bus_name(b, "LinesEcho")
		AudioServer.set_bus_send(b, "Lines")
		var d := AudioEffectDelay.new()
		d.tap1_delay_ms = 180.0
		d.tap1_level_db = -8.0
		d.tap2_delay_ms = 360.0
		d.tap2_level_db = -14.0
		d.feedback_active = false
		AudioServer.add_bus_effect(b, d)
	_player2d = AudioStreamPlayer.new()
	_player2d.bus = "Lines"
	add_child(_player2d)
	for i in 6:
		var p := AudioStreamPlayer3D.new()
		p.bus = "Lines"
		p.unit_size = 6.0
		p.max_distance = LINE_RANGE + 8.0
		add_child(p)
		_players3d.append(p)


func _process(dt: float) -> void:
	for c in captions:
		c.t -= dt
	captions = captions.filter(func(c: Dictionary) -> bool: return c.t > 0.0)


## A hero did something worth a line. `me` is the local player's unit (for distance and side).
func say(u: Unit, event: String, me: Unit, now: float) -> void:
	if u == null or me == null or not TEXT.has(u.hero.key):
		return
	var key: String = u.hero.key
	var ult := event == "ult"
	if not ult:
		if now - float(_last.get(u.get_instance_id(), -99.0)) < COOLDOWN:
			return
		if randf() > float(CHANCE.get(event, 0.5)):
			return
		if u != me and u.global_position.distance_to(me.global_position) > LINE_RANGE:
			return
	var ev := event
	if ult and u.team != me.team and TEXT[key].has("ult_enemy"):
		ev = "ult_enemy"
	if not TEXT[key].has(ev):
		return
	_last[u.get_instance_id()] = now
	played += 1
	var lang := "tr" if Loc.lang == "tr" else "en"
	var words: String = TEXT[key][ev][1 if lang == "tr" else 0]
	var path := _pick(key, ev, lang)
	if path != "":
		var stream: AudioStream = load(path)
		var voice: Array = VOICE.get(key, [1.0, "Lines"])
		if ult or u == me:
			_player2d.stream = stream
			_player2d.bus = voice[1]
			_player2d.pitch_scale = voice[0]
			_player2d.volume_db = 3.0 if ult else 0.0
			_player2d.play()
		else:
			var p := _players3d[_next3d]
			_next3d = (_next3d + 1) % _players3d.size()
			p.stream = stream
			p.bus = voice[1]
			p.pitch_scale = voice[0]
			p.global_position = u.global_position + Vector3.UP * 1.6
			p.play()
	if Settings.subtitles:
		var col: Color = GameData.TEAM_COLOR[u.team].lightened(0.35)
		captions.append({ name = String(u.display_name()) if u != me else String(u.hero.name), text = words, col = col, t = 3.2 if ult else 2.6, ult = ult })
		if captions.size() > 3:
			captions.pop_front()
	Log.d("lines", "%s %s: %s%s" % [key, ev, words, "" if path != "" else " (not recorded yet)"])


## A random recording for this line, or "" when none has been made yet.
func _pick(key: String, ev: String, lang: String) -> String:
	var id := "%s/%s_%s" % [key, ev, lang]
	if not _files.has(id):
		var found: Array[String] = []
		for n in range(1, 5):
			var path := "res://assets/lines/%s/%s_%s_%d.ogg" % [key, ev, lang, n]
			if ResourceLoader.exists(path):
				found.append(path)
		_files[id] = found
	var list: Array = _files[id]
	return list.pick_random() if not list.is_empty() else ""
