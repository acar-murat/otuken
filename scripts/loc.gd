class_name Loc
extends RefCounted
## Interface language. Turkish is the default; English is the alternative. The choice is saved in
## user://settings.cfg. Hero and kit texts live in GameData with "_tr" variants (see GameData.txt).

const LANGS: Array[String] = ["tr", "en"]
const SETTINGS := "user://settings.cfg"

static var lang := "tr"

const S := {
	"en": {
		"eyebrow": "THE SACRED PLAIN OF THE GÖKTÜRKS",
		"pitch": "Five against five, on ground you can break. Hold the Kut Tree until your side's claim reaches 100%.",
		"choose": "CHOOSE YOUR HERO",
		"rival": "RIVAL STRENGTH",
		"controls": "Phone: left thumb moves, right thumb swipes to look; hold FIRE (drag it to aim). Buttons for alt fire, jump, both skills and the ultimate.\nPC: WASD, mouse to look, left click fires, right click alt fire, Space jump, E and Shift skills, Q ultimate, Esc pause.",
		"slot_fire": "WEAPON", "slot_alt": "ALT FIRE", "slot_skill": "SKILL 1", "slot_skill2": "SKILL 2", "slot_ult": "ULTIMATE", "slot_passive": "PASSIVE",
		"rmb": "R-Click",
		"feed_swallowed": "%s swallowed %s whole", "swallowed_by": "%s SWALLOWED YOU", "swallowed_sub": "Spat out in %.1f s · 15 damage every half second", "swallowed_tag": "INSIDE",
		"feed_saved": "%s kept %s alive", "feed_revived": "%s brought back %s",
		"st_stun": "STUNNED", "st_blind": "BLINDED", "st_astray": "LED ASTRAY", "st_nightmare": "NIGHTMARE", "st_pinned": "PINNED DOWN",
		"st_root": "SNARED", "st_swallowed": "SWALLOWED", "st_hidden": "HIDDEN IN THE SOIL", "st_mark": "MARKED", "st_slow": "SLOWED",
		"st_noheal": "CANNOT HEAL", "st_burn": "BURNING", "st_lament": "LAMENT", "st_haste": "SWIFT", "st_ring": "PERI'S RING",
		"st_disguise": "DISGUISED", "st_under": "UNDERGROUND", "st_sight": "THE PACK SEES ALL",
		"health": "%s  ·  %d HEALTH",
		"weapon": "WEAPON", "skill": "SKILL", "ultimate": "ULTIMATE",
		"ride": "RIDE OUT",
		"loading": "Raising the steppe…",
		"you": " (YOU)", "you_lower": " (you)",
		"map": "BATTLEFIELD", "tug": "TUĞ", "tug_carried": "TUĞ TAKEN", "cart": "KAĞNI",
		"feed_seized": "%s seized the tuğ!", "feed_dropped": "The %s tuğ is on the ground", "feed_returned": "The %s tuğ is home",
		"feed_captured": "%s brought the tuğ home: a round for %s", "feed_checkpoint": "The cart reached checkpoint %d",
		"tug_seized": "Tuğ seized", "tug_seized_sub": "Carry it to your own tuğ.",
		"tug_taken": "Our tuğ is taken", "tug_taken_sub": "Catch the carrier before they reach their base.",
		"tug_both": "BOTH TUĞS TAKEN", "tug_ours_have": "WE HOLD THEIR TUĞ", "tug_they_have": "THEY HOLD OUR TUĞ",
		"round_n": "ROUND %d", "round_next": "ROUND %d SOON", "round_won": "Round won", "round_lost": "Round lost", "round_draw": "Round drawn",
		"ctf_sub": "Seize the enemy tuğ, keep yours.", "checkpoint": "Checkpoint %d", "overtime": "OVERTIME", "cp_n": "%d/%d", "cart_start": "START", "checkpoint_sub": "+%d seconds",
		"cart_moving": "THE CART MOVES", "cart_contested": "CART CONTESTED", "cart_back": "THE CART ROLLS BACK",
		"cart_attack": "ESCORT THE CART", "cart_defend": "STOP THE CART",
		"start_ctf": "Seize the Tuğ", "start_escort_a": "Escort the kağnı", "start_escort_d": "Stop the kağnı",
		"start_escort_sub": "Stand by the cart to move it to the pass in the iron mountain.",
		"final_score": "%s · final score %s – %s",
		"vs_bots": "VS BOTS", "vs_players": "PLAYER MATCH", "net_you": "You play as %s",
		"net_rooms": "ROOMS ON THIS NETWORK", "net_searching": "Searching… Rooms on the same Wi-Fi network appear here. Or host one yourself.",
		"net_join": "JOIN", "net_host": "HOST A ROOM", "net_by_address": "JOIN BY ADDRESS (LOCAL OR INTERNET)",
		"net_connecting": "Connecting…", "net_leave": "LEAVE", "net_host_badge": "YOU HOST", "net_joined": "JOINED",
		"net_bot_seat": "Bot", "net_team": "SWITCH SIDE", "net_ready": "READY", "net_not_ready": "NOT READY",
		"net_start": "START", "net_wait": "WAITING…", "net_hero_hint": "HERO", "net_room_of": "%s's room",
		"net_failed": "Could not connect.", "net_host_left": "The host left the match.", "net_cant_host": "Could not open a room (%s).",
		"net_pf_mobile": "MOBILE VS MOBILE", "net_pf_pc": "PC VS PC",
		"net_wrong_pf_mobile": "That room is for mobile players only.", "net_wrong_pf_pc": "That room is for PC players only.",
		"net_old_version": "That room runs another game version.", "net_in_match": "That room is already in a match.",
		"net_full": "That room is full.",
		"net_need_pass": "This room is locked: type its password, then join again.", "net_bad_pass": "Wrong password.",
		"net_locked": "LOCKED", "net_pass": "ROOM PASSWORD (OPTIONAL)", "net_pass_hint": "No password", "net_host_locked": "HOST A LOCKED ROOM",
		"net_friends": "FRIENDS (%d)", "net_no_friends": "No friends yet. In a room, press FRIEND next to a player. Friends show here when they are in a room on your network.",
		"net_in_room": "In: %s", "net_not_seen": "Not in a room nearby", "net_unfriend": "REMOVE", "net_friend_here": "%s is here", "net_group_here": "Your group is here",
		"net_ungroup": "LEAVE GROUP", "net_b_group": "GROUP", "net_b_friend": "FRIEND", "net_b_mute": "MUTE", "net_b_unmute": "MUTED",
		"net_asked": "Asked. They will see your request.", "net_friend_added": "Added to your friends.",
		"net_ask_group": "%s asks you into their group", "net_ask_friend": "%s added you as a friend. Add them back?", "net_yes": "YES", "net_no": "NO",
		"tut_title": "PRACTICE", "tut_sub": "The dummies won't fight back. Follow the steps.", "tut_step": "STEP %d OF %d", "tut_skip": "Skip", "tut_move": "Move around", "tut_move_pc": "W A S D to walk. Walk a few steps.", "tut_move_touch": "Drag on the left side of the screen to walk.", "tut_look": "Look around", "tut_look_pc": "Move the mouse to turn. Look all the way around.", "tut_look_touch": "Drag on the right side of the screen to turn.", "tut_jump": "Jump", "tut_jump_pc": "Press Space.", "tut_jump_touch": "Tap the jump button (bottom right).", "tut_fire": "Attack the enemy in front of you", "tut_fire_pc": "Left click to attack. Land 3 hits.", "tut_fire_touch": "Hold the attack button (bottom right) while aiming at them. Land 3 hits.", "tut_alt": "Use your second attack", "tut_alt_pc": "Right click. Every hero's is different.", "tut_alt_touch": "Tap the small button next to attack.", "tut_skill": "Use your first skill", "tut_skill_pc": "Press E. Skills recharge after use (the ring on the button).", "tut_skill_touch": "Tap the skill button. It recharges after use (the ring around it).", "tut_skill2": "Use your second skill", "tut_skill2_pc": "Press Shift.", "tut_skill2_touch": "Tap the second skill button.", "tut_ult": "Unleash your ultimate", "tut_ult_pc": "Press Q. It charges as you fight; we filled it for you.", "tut_ult_touch": "Tap the big round button in the middle. It charges as you fight; we filled it for you.", "tut_takedown": "Take the enemy down", "tut_takedown_pc": "Finish them with attacks and skills.", "tut_takedown_touch": "Finish them with attacks and skills.", "tut_done": "You're ready!", "tut_done_sub": "Each mode explains how it is won the first time you play it. Try other heroes on the HEROES page: each has tips and a story.", "tut_play": "PLAY A MATCH", "tut_home": "Home", "tut_new": "New to Ötüken?", "tut_new_sub": "Learn the controls in two minutes.", "tut_start": "Start the tutorial", "tut_again": "Play the tutorial again", "mode_how": "%s: how to win", "mhelp_control": "Stand by the Kut Tree in the middle to claim it. The side that holds it longest, or keeps it to the end, wins.", "mhelp_ctf": "Take the enemy's tuğ (standard) from their base and carry it home while yours is safe. Most captures wins.", "mhelp_escort": "Attackers walk the caravan to the end of the route by standing next to it; defenders stop it until time runs out.", "mhelp_deathmatch": "Two teams, only takedowns count. The first team to the target, or the one ahead at the end, wins.", "mhelp_ffa": "Everyone for themselves. The most takedowns at the end wins.", "vs_strong": "STRONG AGAINST", "vs_weak": "WATCH OUT FOR", "tab_stats": "STATISTICS", "st_career": "CAREER", "st_matches": "Matches", "st_wins": "Wins", "st_winrate": "Win rate", "st_kills": "Takedowns", "st_deaths": "Deaths", "st_kd": "K/D", "st_assists": "Assists", "st_dealt": "Damage dealt", "st_healed": "Healing", "st_streak": "Best streak", "st_time": "Time played", "st_losses": "Losses / draws", "st_none": "Play a match and your numbers appear here.", "st_heroes": "HEROES", "st_modes": "MODES", "mode_control": "Kut Tree", "mode_ctf": "Tuğ Capture", "mode_escort": "Migration", "mode_deathmatch": "Deathmatch", "mode_ffa": "Free-for-all", "set_voice": "Voice chat", "set_noise": "Noise suppression", "ns_normal": "Normal", "ns_strong": "Strong", "set_msens": "Mic sensitivity", "mic_test": "Test mic", "mic_stop": "Stop test", "mic_idle": "Press Test mic and speak", "echo_note": "On a phone speaker others may hear an echo: headphones are best.", "voices": "Voices", "vnote_title": "Voice chat works by distance: players near you hear you", "vnote_ptt": "Hold V to talk.", "vnote_ptt_touch": "Tap the mic button (top left) to talk, tap again to stop.", "vnote_open": "Open mic: you are heard whenever you speak.", "vnote_off": "Your voice chat is off; you still see who is talking.", "vnote_change": "Change it in Settings → Game. Mute a player from the pause menu.", "voice_ptt": "Push to talk", "voice_open": "Open mic", "set_voice_vol": "Voice volume",
		"voice_no_mic": "No sound from your microphone. You can still hear others. Check the mic, then pick a voice option again.",
		"set_face": "Your portrait", "face_pick": "CHOOSE PHOTO", "face_off": "REMOVE", "face_images": "Pictures",
		"face_bad": "That picture could not be read. Try a JPG or PNG.",
		"face_note": "Your photo stays on this device; other players see your hero.",
		"contested": "CONTESTED", "claiming": "CLAIMING %s", "unclaimed": "TREE UNCLAIMED",
		"our_tree": "YOUR TREE", "enemy_tree": "ENEMY TREE", "kut_tree": "KUT TREE",
		"fire": "FIRE", "jump": "JUMP",
		"fallen": "FALLEN", "respawn": "Back at camp in %d",
		"tab_game": "GAME", "tab_video": "GRAPHICS", "tab_audio": "SOUND", "tab_voice": "VOICE CHAT", "set_sfx": "Sound effects", "set_lines": "Hero voice lines", "set_amb": "Ambience (wind, fire)", "set_bgmute": "Mute in background", "set_subs": "Subtitles (hero lines)", "tab_controls": "CONTROLS",
		"set_preset": "Quality preset", "q_custom": "Custom", "set_scale": "3D resolution", "set_cap": "Frame limit", "cap_none": "None",
		"set_shadows": "Shadows", "sh_low": "Low", "sh_high": "High", "set_grass": "Grass", "grass_some": "Sparse", "grass_full": "Full",
		"set_window": "Display", "win_window": "Window", "win_borderless": "Borderless", "win_full": "Full screen",
		"set_res": "Window size", "set_vsync": "VSync", "set_hud": "HUD size", "set_logs": "Game logs", "logs_open": "OPEN THE LOG FOLDER",
		"perf_note": "Lower 3D resolution and a 30 frame limit keep the phone cool and the battery lasting.",
		"settings": "SETTINGS", "feedback": "FEEDBACK", "story": "STORY", "close": "CLOSE", "on": "On", "off": "Off",
		"set_view": "Camera", "view_tps": "Third person", "view_fps": "First person", "set_sens": "Look sensitivity",
		"set_invert": "Invert vertical look", "set_volume": "Master volume", "set_music": "Music", "set_quality": "Graphics", "q_low": "Low",
		"q_med": "Medium", "q_high": "High", "set_fps": "Performance readout", "perf_full": "Full", "bat_short": "Battery", "set_name": "Your name", "set_dmg": "Damage numbers", "set_vib": "Vibration", "set_lang": "Language",
		"fb_intro": "Found a bug or have an idea? Tell us. Your game version and device are attached automatically.",
		"fb_kind": "Type", "fb_bug": "Bug", "fb_idea": "Idea", "fb_other": "Other", "fb_rating": "Your rating",
		"fb_hint": "What happened, or what would make the game better?", "fb_send": "SEND",
		"fb_empty": "Write something or give a rating first.", "fb_sending": "Sending...",
		"fb_sent": "Thank you! Your feedback was sent.", "fb_saved": "Thank you! Your feedback was saved.", "fb_browser": "Opened in your browser: press Submit there to send it.",
		"tab_account": "ACCOUNT", "set_avatar": "Avatar", "avatar_pick": "CHOOSE AVATAR", "acc_title": "Sign in",
		"acc_role": "Role", "role_player": "Player", "role_developer": "Developer", "role_maintainer": "Maintainer", "role_admin": "Admin",
		"acc_out": "SIGN OUT", "acc_offline": "Online accounts are not switched on in this build yet; your name and avatar are kept on this device.",
		"acc_why": "Sign in with Google or Apple to keep your name, avatar and stats on every device.",
		"acc_no_backend": "Online accounts are not switched on in this build yet.", "acc_failed": "Sign-in failed. Try again.",
		"acc_browser": "Finish signing in in your browser, then come back to the game.",
		"acc_back_to_game": "Signed in. You can close this tab and go back to Ötüken.", "acc_name_taken": "That name is taken or not allowed.",
		"story_myth": "IN THE MYTHS", "story_play": "HOW TO PLAY", "story_diff": "Difficulty: %s",
		"paused": "PAUSED", "resume": "RESUME", "sound_on": "SOUND: ON", "sound_off": "SOUND: OFF", "leave": "LEAVE MATCH",
		"victory": "VICTORY", "defeat": "DEFEAT", "draw": "DRAW",
		"draw_sub": "Neither side could hold the tree.",
		"won_sub": "%s holds Ötüken. Your side's claim reached %s.",
		"lost_sub": "%s took Ötüken. Your side reached %s.",
		"col_hero": "HERO", "col_k": "K", "col_d": "D", "col_dmg": "DAMAGE", "col_heal": "HEALING",
		"rematch": "REMATCH", "change_hero": "CHANGE HERO", "your_hero": "YOUR HERO", "tk_you": "TAKEDOWN", "tk_assist": "ASSIST", "tk_count": "%d takedowns this match", "killed_by": "Taken down by %s", "tk_multi": "DOUBLE|TRIPLE|QUADRA|PENTA|LEGENDARY", "pick_now": "You are in your spawn area: the change is instant.", "pick_next": "You will come back as this hero at your next respawn (or go back to your spawn area).", "pick_dead": "You will come back as this hero.", "pick_online": "Changing hero in online matches is coming soon.", "next_hero": "Next: %s", "back_pause": "BACK",
		"start_title": "Hold the Kut Tree", "start_sub": "Stand under its branches. Break the ground if you must.",
		"taken_title": "Tree taken", "taken_sub": "Hold it to raise your claim",
		"lost_title": "Tree lost", "lost_sub2": "Stand under the branches to win it back",
		"feed_kill": "%s  ▸  %s", "feed_ult": "%s: %s!", "feed_took": "%s took the Kut Tree",
		"lang_button": "TÜRKÇE",
		"tab_home": "HOME", "set_bop": "Button opacity", "set_gyro": "Gyro aiming", "set_gsens": "Gyro speed", "lay_edit": "EDIT BUTTON LAYOUT", "lay_hint": "Drag a button to move it. Tap a button, then − / + to change its size. Red: too close.", "lay_size": "SIZE", "lay_big": "LARGE", "lay_reset": "RESET", "lay_done": "DONE", "lay_move": "MOVE", "lay_look": "LOOK", "start_dm": "TEAM DEATHMATCH", "start_ffa": "FREE-FOR-ALL", "ffa_status": "To %d · you are #%d of %d", "ffa_you": "YOU", "ffa_leader": "LEADER", "dm_status": "First to %d takedowns", "play_big": "PLAY", "back": "BACK", "how_play": "HOW DO YOU WANT TO PLAY?", "tab_heroes": "HEROES", "select_hero": "SELECT",
		"news_tag": "NEW", "news_title": "The steppe fights back",
		"news_body": "Larch groves, raided yurts and wrecked caravans are the cover now. Find the high ground on the ridges.",
		"play_hint": "ENTER", "hide_hint": "H  hide interface", "show_hint": "H  show interface", "game_mode": "GAME MODE",
	},
	"tr": {
		"eyebrow": "GÖKTÜRKLERİN KUTSAL OVASI",
		"pitch": "Beşe beş, yıkılabilir arazide. Tarafının hâkimiyeti %100'e ulaşana dek Kut Ağacı'nı elinde tut.",
		"choose": "KAHRAMANINI SEÇ",
		"rival": "RAKİP GÜCÜ",
		"controls": "Telefon: sol başparmakla yürü, sağ başparmağı kaydırarak bak; ATEŞ düğmesine basılı tut (sürükleyerek nişan al). İkincil atış, zıplama, iki beceri ve nihai güç için ayrı düğmeler var.\nPC: WASD ile yürü, fareyle bak; sol tık ateş, sağ tık ikincil atış, Boşluk zıplar, E ve Shift beceriler, Q nihai güç, Esc duraklatır.",
		"slot_fire": "SİLAH", "slot_alt": "İKİNCİL", "slot_skill": "BECERİ 1", "slot_skill2": "BECERİ 2", "slot_ult": "NİHAİ GÜÇ", "slot_passive": "PASİF",
		"rmb": "Sağ Tık",
		"feed_swallowed": "%s, %s adlı düşmanını bir lokmada yuttu", "swallowed_by": "%s SENİ YUTTU", "swallowed_sub": "%.1f sn sonra tükürülürsün · yarım saniyede 15 hasar", "swallowed_tag": "İÇİNDE",
		"feed_saved": "%s, %s adlı dostunu ölümün elinden aldı", "feed_revived": "%s, %s adlı dostunu diriltti",
		"st_stun": "SERSEMLEDİN", "st_blind": "GÖZLERİN KAMAŞTI", "st_astray": "YOLUNU ŞAŞIRDIN", "st_nightmare": "KARABASAN", "st_pinned": "ÜSTÜNE ÇÖKÜLDÜ",
		"st_root": "KAPANA KISILDIN", "st_swallowed": "YUTULDUN", "st_hidden": "TOPRAKTA SAKLISIN", "st_mark": "İŞARETLENDİN", "st_slow": "YAVAŞLADIN",
		"st_noheal": "İYİLEŞEMEZSİN", "st_burn": "YANIYORSUN", "st_lament": "AĞIT", "st_haste": "HIZLISIN", "st_ring": "PERİ'NİN YÜZÜĞÜ",
		"st_disguise": "KILIK DEĞİŞTİRDİN", "st_under": "YERALTINDASIN", "st_sight": "SÜRÜ HER ŞEYİ GÖRÜYOR",
		"health": "%s  ·  %d CAN",
		"weapon": "SİLAH", "skill": "BECERİ", "ultimate": "NİHAİ GÜÇ",
		"ride": "ATLAN!",
		"loading": "Bozkır hazırlanıyor…",
		"you": " (SEN)", "you_lower": " (sen)",
		"map": "SAVAŞ ALANI", "tug": "TUĞ", "tug_carried": "TUĞ KAPILDI", "cart": "KAĞNI",
		"feed_seized": "%s tuğu kaptı!", "feed_dropped": "%s tuğu yerde", "feed_returned": "%s tuğu yerine döndü",
		"feed_captured": "%s tuğu getirdi: raunt %s tarafının", "feed_checkpoint": "Kağnı %d. konak yerine vardı",
		"tug_seized": "Tuğ kapıldı", "tug_seized_sub": "Onu kendi tuğunun yanına götür.",
		"tug_taken": "Tuğumuz kapıldı", "tug_taken_sub": "Taşıyan üssüne varmadan onu yakala.",
		"tug_both": "İKİ TUĞ DA KAPILDI", "tug_ours_have": "ONLARIN TUĞU BİZDE", "tug_they_have": "TUĞUMUZ ONLARDA",
		"round_n": "%d. RAUNT", "round_next": "%d. RAUNT BAŞLIYOR", "round_won": "Raunt bizim", "round_lost": "Raunt onların", "round_draw": "Raunt berabere",
		"ctf_sub": "Düşman tuğunu kap, kendininkini koru.", "checkpoint": "%d. konak", "overtime": "UZATMA", "cp_n": "%d/%d", "cart_start": "BAŞLANGIÇ", "checkpoint_sub": "+%d saniye",
		"cart_moving": "KAĞNI İLERLİYOR", "cart_contested": "KAĞNI ÇEKİŞMELİ", "cart_back": "KAĞNI GERİ KAYIYOR",
		"cart_attack": "KAĞNIYI GÖTÜR", "cart_defend": "KAĞNIYI DURDUR",
		"start_ctf": "Tuğ Kapma", "start_escort_a": "Kağnıyı götür", "start_escort_d": "Kağnıyı durdur",
		"start_escort_sub": "Kağnıyı demir dağdaki geçide yürütmek için yanında dur.",
		"final_score": "%s · sonuç %s – %s",
		"vs_bots": "BOTLARA KARŞI", "vs_players": "OYUNCU MAÇI", "net_you": "Adın: %s",
		"net_rooms": "BU AĞDAKİ ODALAR", "net_searching": "Aranıyor… Aynı Wi-Fi ağındaki odalar burada görünür. Ya da kendin bir oda kur.",
		"net_join": "KATIL", "net_host": "ODA KUR", "net_by_address": "ADRESLE KATIL (YEREL YA DA İNTERNET)",
		"net_connecting": "Bağlanıyor…", "net_leave": "AYRIL", "net_host_badge": "ODA SENİN", "net_joined": "KATILDIN",
		"net_bot_seat": "Bot", "net_team": "TARAF DEĞİŞTİR", "net_ready": "HAZIRIM", "net_not_ready": "HAZIR DEĞİLİM",
		"net_start": "BAŞLAT", "net_wait": "BEKLENİYOR…", "net_hero_hint": "KAHRAMAN", "net_room_of": "%s odası",
		"net_failed": "Bağlanılamadı.", "net_host_left": "Oda sahibi maçtan ayrıldı.", "net_cant_host": "Oda açılamadı (%s).",
		"net_pf_mobile": "MOBİL – MOBİL", "net_pf_pc": "PC – PC",
		"net_wrong_pf_mobile": "Bu oda yalnızca mobil oyunculara açık.", "net_wrong_pf_pc": "Bu oda yalnızca PC oyuncularına açık.",
		"net_old_version": "Bu odada oyunun başka bir sürümü çalışıyor.", "net_in_match": "Bu oda şu an maçta.",
		"net_full": "Bu oda dolu.",
		"net_need_pass": "Bu oda şifreli: şifresini yaz, sonra yeniden katıl.", "net_bad_pass": "Şifre yanlış.",
		"net_locked": "ŞİFRELİ", "net_pass": "ODA ŞİFRESİ (İSTEĞE BAĞLI)", "net_pass_hint": "Şifresiz", "net_host_locked": "ŞİFRELİ ODA KUR",
		"net_friends": "ARKADAŞLAR (%d)", "net_no_friends": "Henüz arkadaşın yok. Bir odada oyuncunun yanındaki DOST düğmesine bas. Arkadaşların ağındaki bir odadayken burada görünür.",
		"net_in_room": "Odada: %s", "net_not_seen": "Yakında bir odada değil", "net_unfriend": "SİL", "net_friend_here": "%s burada", "net_group_here": "Grubun burada",
		"net_ungroup": "GRUPTAN ÇIK", "net_b_group": "GRUP", "net_b_friend": "DOST", "net_b_mute": "SUSTUR", "net_b_unmute": "SUSKUN",
		"net_asked": "İstek gönderildi.", "net_friend_added": "Arkadaşlarına eklendi.",
		"net_ask_group": "%s seni grubuna çağırıyor", "net_ask_friend": "%s seni arkadaş ekledi. Sen de ekler misin?", "net_yes": "EVET", "net_no": "HAYIR",
		"tut_title": "ALIŞTIRMA", "tut_sub": "Kuklalar karşılık vermez. Adımları izle.", "tut_step": "ADIM %d / %d", "tut_skip": "Geç", "tut_move": "Yürü", "tut_move_pc": "Yürümek için W A S D. Birkaç adım at.", "tut_move_touch": "Yürümek için ekranın solunda sürükle.", "tut_look": "Etrafına bak", "tut_look_pc": "Dönmek için fareyi oynat. Tam bir tur dön.", "tut_look_touch": "Dönmek için ekranın sağında sürükle.", "tut_jump": "Zıpla", "tut_jump_pc": "Boşluk tuşuna bas.", "tut_jump_touch": "Zıplama düğmesine dokun (sağ alt).", "tut_fire": "Önündeki düşmana saldır", "tut_fire_pc": "Saldırmak için sol tık. 3 vuruş yap.", "tut_fire_touch": "Ona nişan alıp saldırı düğmesini basılı tut (sağ alt). 3 vuruş yap.", "tut_alt": "İkinci saldırını kullan", "tut_alt_pc": "Sağ tık. Her kahramanınki farklıdır.", "tut_alt_touch": "Saldırının yanındaki küçük düğmeye dokun.", "tut_skill": "İlk yeteneğini kullan", "tut_skill_pc": "E tuşuna bas. Yetenekler kullanınca dolar (düğmedeki halka).", "tut_skill_touch": "Yetenek düğmesine dokun. Kullanınca yeniden dolar (çevresindeki halka).", "tut_skill2": "İkinci yeteneğini kullan", "tut_skill2_pc": "Shift tuşuna bas.", "tut_skill2_touch": "İkinci yetenek düğmesine dokun.", "tut_ult": "Büyük gücünü sal", "tut_ult_pc": "Q tuşuna bas. Savaştıkça dolar; senin için doldurduk.", "tut_ult_touch": "Ortadaki büyük yuvarlak düğmeye dokun. Savaştıkça dolar; senin için doldurduk.", "tut_takedown": "Düşmanı alt et", "tut_takedown_pc": "Saldırı ve yeteneklerle işini bitir.", "tut_takedown_touch": "Saldırı ve yeteneklerle işini bitir.", "tut_done": "Hazırsın!", "tut_done_sub": "Her mod, ilk oynadığında nasıl kazanılacağını anlatır. KAHRAMANLAR sayfasında başka kahramanları dene: her birinin ipuçları ve hikâyesi var.", "tut_play": "MAÇ OYNA", "tut_home": "Ana sayfa", "tut_new": "Ötüken'de yeni misin?", "tut_new_sub": "Kontrolleri iki dakikada öğren.", "tut_start": "Eğitime başla", "tut_again": "Eğitimi yeniden oyna", "mode_how": "%s: nasıl kazanılır", "mhelp_control": "Ortadaki Kut Ağacı'nın yanında durarak onu ele geçir. En uzun tutan ya da sonuna kadar elinde tutan taraf kazanır.", "mhelp_ctf": "Düşmanın tuğunu üssünden kap ve kendi tuğun yerindeyken eve getir. En çok tuğ kapan kazanır.", "mhelp_escort": "Saldıranlar kervanın yanında durarak onu yolun sonuna yürütür; savunanlar süre bitene kadar durdurur.", "mhelp_deathmatch": "İki takım, yalnız alt etmeler sayılır. Hedefe ilk varan ya da sonda önde olan takım kazanır.", "mhelp_ffa": "Herkes kendi için. Sonunda en çok alt eden kazanır.", "vs_strong": "GÜÇLÜ OLDUĞU", "vs_weak": "DİKKAT ETMESİ GEREKEN", "tab_stats": "İSTATİSTİKLER", "st_career": "KARİYER", "st_matches": "Maç", "st_wins": "Galibiyet", "st_winrate": "Kazanma", "st_kills": "Alt etme", "st_deaths": "Ölüm", "st_kd": "A/Ö", "st_assists": "Yardım", "st_dealt": "Verilen hasar", "st_healed": "İyileştirme", "st_streak": "En iyi seri", "st_time": "Oynama süresi", "st_losses": "Yenilgi / berabere", "st_none": "Bir maç oyna, rakamların burada görünür.", "st_heroes": "KAHRAMANLAR", "st_modes": "MODLAR", "mode_control": "Kut Ağacı", "mode_ctf": "Tuğ Kapma", "mode_escort": "Göç", "mode_deathmatch": "Ölüm Maçı", "mode_ffa": "Herkes Herkese", "set_voice": "Sesli sohbet", "set_noise": "Gürültü engelleme", "ns_normal": "Normal", "ns_strong": "Güçlü", "set_msens": "Mikrofon hassasiyeti", "mic_test": "Mikrofonu dene", "mic_stop": "Denemeyi bitir", "mic_idle": "Mikrofonu dene'ye bas ve konuş", "echo_note": "Telefon hoparlöründe diğerleri yankı duyabilir: kulaklık en iyisi.", "voices": "Sesler", "vnote_title": "Sesli sohbet mesafeye göre: yakınındakiler seni duyar", "vnote_ptt": "Konuşmak için V tuşunu basılı tut.", "vnote_ptt_touch": "Konuşmak için sol üstteki mikrofona dokun, bitirmek için yine dokun.", "vnote_open": "Açık mikrofon: konuştuğun her an duyulursun.", "vnote_off": "Sesli sohbetin kapalı; kimin konuştuğunu yine görürsün.", "vnote_change": "Ayarlar → Oyun bölümünden değiştir. Oyuncuları duraklat menüsünden sustur.", "voice_ptt": "Bas-konuş", "voice_open": "Açık mikrofon", "set_voice_vol": "Ses düzeyi (sohbet)",
		"voice_no_mic": "Mikrofondan ses gelmiyor. Diğerlerini yine duyarsın. Mikrofonu kontrol edip sesli sohbet seçeneğini yeniden seç.",
		"set_face": "Portren", "face_pick": "FOTOĞRAF SEÇ", "face_off": "KALDIR", "face_images": "Resimler",
		"face_bad": "Bu resim okunamadı. JPG ya da PNG dene.",
		"face_note": "Fotoğrafın yalnızca bu cihazda kalır; diğer oyuncular kahramanını görür.",
		"contested": "ÇEKİŞMELİ", "claiming": "ALINIYOR %s", "unclaimed": "AĞAÇ SAHİPSİZ",
		"our_tree": "AĞAÇ SİZDE", "enemy_tree": "AĞAÇ DÜŞMANDA", "kut_tree": "KUT AĞACI",
		"fire": "ATEŞ", "jump": "ZIPLA",
		"fallen": "DÜŞTÜN", "respawn": "%d sn sonra obaya dönüyorsun",
		"tab_game": "OYUN", "tab_video": "GÖRÜNTÜ", "tab_audio": "SES", "tab_voice": "SESLİ SOHBET", "set_sfx": "Efekt sesleri", "set_lines": "Kahraman sözleri", "set_amb": "Ortam (rüzgâr, ateş)", "set_bgmute": "Arka planda sessiz", "set_subs": "Altyazı (kahraman sözleri)", "tab_controls": "KONTROLLER",
		"set_preset": "Kalite ayarı", "q_custom": "Özel", "set_scale": "3B çözünürlük", "set_cap": "Kare sınırı", "cap_none": "Yok",
		"set_shadows": "Gölgeler", "sh_low": "Düşük", "sh_high": "Yüksek", "set_grass": "Çimen", "grass_some": "Seyrek", "grass_full": "Tam",
		"set_window": "Ekran", "win_window": "Pencere", "win_borderless": "Kenarsız", "win_full": "Tam ekran",
		"set_res": "Pencere boyutu", "set_vsync": "VSync", "set_hud": "Arayüz boyutu", "set_logs": "Oyun kayıtları", "logs_open": "KAYIT KLASÖRÜNÜ AÇ",
		"perf_note": "Düşük 3B çözünürlük ve 30 kare sınırı telefonu serin tutar, pili uzatır.",
		"settings": "AYARLAR", "feedback": "GERİ BİLDİRİM", "story": "HİKÂYESİ", "close": "KAPAT", "on": "Açık", "off": "Kapalı",
		"set_view": "Kamera", "view_tps": "Üçüncü şahıs", "view_fps": "Birinci şahıs", "set_sens": "Bakış hassasiyeti",
		"set_invert": "Dikey bakışı ters çevir", "set_volume": "Genel ses", "set_music": "Müzik", "set_quality": "Grafik", "q_low": "Düşük",
		"q_med": "Orta", "q_high": "Yüksek", "set_fps": "Performans bilgisi", "perf_full": "Tam", "bat_short": "Pil", "set_name": "Adın", "set_dmg": "Hasar sayıları", "set_vib": "Titreşim", "set_lang": "Dil",
		"fb_intro": "Bir hata mı buldun, bir fikrin mi var? Bize yaz. Oyun sürümün ve cihazın otomatik eklenir.",
		"fb_kind": "Tür", "fb_bug": "Hata", "fb_idea": "Öneri", "fb_other": "Diğer", "fb_rating": "Puanın",
		"fb_hint": "Ne oldu, ya da oyunu ne daha iyi yapardı?", "fb_send": "GÖNDER",
		"fb_empty": "Önce bir şey yaz ya da puan ver.", "fb_sending": "Gönderiliyor...",
		"fb_sent": "Teşekkürler! Geri bildirimin gönderildi.", "fb_saved": "Teşekkürler! Geri bildirimin kaydedildi.", "fb_browser": "Tarayıcında açıldı: göndermek için oradaki Submit düğmesine bas.",
		"tab_account": "HESAP", "set_avatar": "Avatar", "avatar_pick": "AVATAR SEÇ", "acc_title": "Giriş",
		"acc_role": "Rol", "role_player": "Oyuncu", "role_developer": "Geliştirici", "role_maintainer": "Bakımcı", "role_admin": "Yönetici",
		"acc_out": "ÇIKIŞ", "acc_offline": "Çevrimiçi hesaplar bu sürümde henüz açık değil; adın ve avatarın bu cihazda saklanır.",
		"acc_why": "Adını, avatarını ve istatistiklerini her cihazda korumak için Google ya da Apple ile giriş yap.",
		"acc_no_backend": "Çevrimiçi hesaplar bu sürümde henüz açık değil.", "acc_failed": "Giriş başarısız. Yeniden dene.",
		"acc_browser": "Girişi tarayıcında bitir, sonra oyuna dön.",
		"acc_back_to_game": "Giriş yapıldı. Bu sekmeyi kapatıp Ötüken'e dönebilirsin.", "acc_name_taken": "Bu ad alınmış ya da uygun değil.",
		"story_myth": "MİTLERDE", "story_play": "NASIL OYNANIR", "story_diff": "Zorluk: %s",
		"paused": "DURAKLATILDI", "resume": "DEVAM", "sound_on": "SES: AÇIK", "sound_off": "SES: KAPALI", "leave": "MAÇTAN ÇIK",
		"victory": "ZAFER", "defeat": "YENİLGİ", "draw": "BERABERE",
		"draw_sub": "İki taraf da ağacı elinde tutamadı.",
		"won_sub": "Ötüken'e %s hükmediyor. Tarafının hâkimiyeti: %s.",
		"lost_sub": "Ötüken'i %s aldı. Tarafının hâkimiyeti: %s.",
		"col_hero": "KAHRAMAN", "col_k": "ÖLDÜRME", "col_d": "ÖLÜM", "col_dmg": "HASAR", "col_heal": "İYİLEŞTİRME",
		"rematch": "RÖVANŞ", "change_hero": "KAHRAMAN DEĞİŞTİR", "your_hero": "KAHRAMANIN", "tk_you": "ALT ETTİN", "tk_assist": "YARDIM", "tk_count": "Bu maçta %d alt etme", "killed_by": "Seni alt eden: %s", "tk_multi": "ÇİFTE|ÜÇLÜ|DÖRTLÜ|BEŞLİ|DESTANSI", "pick_now": "Doğuş alanındasın: hemen değişir.", "pick_next": "Bir sonraki doğuşunda bu kahramanla döneceksin (ya da doğuş alanına dön).", "pick_dead": "Bu kahramanla döneceksin.", "pick_online": "Online maçlarda kahraman değiştirme yakında geliyor.", "next_hero": "Sonraki: %s", "back_pause": "GERİ",
		"start_title": "Kut Ağacı'nı tut", "start_sub": "Dallarının altında dur. Gerekirse toprağı yar.",
		"taken_title": "Ağaç alındı", "taken_sub": "Hâkimiyetinizi artırmak için elinizde tutun",
		"lost_title": "Ağaç kaybedildi", "lost_sub2": "Geri almak için dallarının altına gir",
		"feed_kill": "%s  ▸  %s", "feed_ult": "%s: %s!", "feed_took": "%s, Kut Ağacı'nı aldı",
		"lang_button": "ENGLISH",
		"tab_home": "ANA SAYFA", "set_bop": "Düğme görünürlüğü", "set_gyro": "Jiroskopla nişan", "set_gsens": "Jiroskop hızı", "lay_edit": "DÜĞME DÜZENİNİ DEĞİŞTİR", "lay_hint": "Taşımak için düğmeyi sürükle. Boyut için düğmeye dokun, sonra − / +. Kırmızı: çok yakın.", "lay_size": "BOYUT", "lay_big": "BÜYÜK", "lay_reset": "SIFIRLA", "lay_done": "TAMAM", "lay_move": "HAREKET", "lay_look": "BAKIŞ", "start_dm": "ÖLÜM MAÇI", "start_ffa": "HERKES HERKESE", "ffa_status": "%d'ye ilk · sıran %d/%d", "ffa_you": "SEN", "ffa_leader": "LİDER", "dm_status": "%d düşürmeye ilk ulaşan kazanır", "play_big": "OYNA", "back": "GERİ", "how_play": "NASIL OYNAMAK İSTERSİN?", "tab_heroes": "KAHRAMANLAR", "select_hero": "SEÇ",
		"news_tag": "YENİ", "news_title": "Bozkır savaşa katıldı",
		"news_body": "Artık siper melez ve huş korulukları, yağmalanmış yurtlar ve devrik kervanlar. Sırtlardaki yüksek yeri tut.",
		"play_hint": "ENTER", "hide_hint": "H  arayüzü gizle", "show_hint": "H  arayüzü göster", "game_mode": "OYUN MODU",
	},
}


static func t(key: String) -> String:
	var table: Dictionary = S.get(lang, S.en)
	return table.get(key, S.en.get(key, key))


## A percentage the way the language writes it: "%42" in Turkish, "42%" in English.
static func pct(n: int) -> String:
	return ("%%%d" % n) if lang == "tr" else ("%d%%" % n)


static func upper(s: String) -> String:
	# Turkish dotted/dotless i: i → İ, ı → I (String.to_upper would turn i into I).
	if lang == "tr":
		s = s.replace("i", "İ").replace("ı", "I")
	return s.to_upper()


static func load_settings() -> void:
	var cfg := ConfigFile.new()
	if cfg.load(SETTINGS) == OK:
		var l: String = cfg.get_value("ui", "lang", "tr")
		if LANGS.has(l):
			lang = l


static func set_lang(l: String) -> void:
	if not LANGS.has(l):
		return
	lang = l
	var cfg := ConfigFile.new()
	cfg.load(SETTINGS)
	cfg.set_value("ui", "lang", l)
	cfg.save(SETTINGS)
