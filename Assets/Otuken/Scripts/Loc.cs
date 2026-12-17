using System;
using System.Collections.Generic;
using UnityEngine;

namespace Otuken
{
    /// <summary>
    /// Interface language: Turkish ("tr") by default, English ("en") built in.
    /// Ported from scripts/loc.gd, including admin menu, accounts, email auth, modes, voice, and tutorial strings.
    /// </summary>
    public static class Loc
    {
        public static string Lang { get; private set; } = "tr";

        static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            ["eyebrow"] = "THE SACRED PLAIN OF THE GÖKTÜRKS",
            ["pitch"] = "Five against five, on ground you can break. Hold the Kut Tree until your side's claim reaches 100%.",
            ["choose"] = "CHOOSE YOUR HERO",
            ["rival"] = "RIVAL STRENGTH",
            ["controls"] = "Phone: left thumb moves, right thumb swipes to look; hold FIRE (drag it to aim). Buttons for alt fire, jump, both skills and the ultimate.\nPC: WASD, mouse to look, left click fires, right click alt fire, Space jump, E and Shift skills, Q ultimate, Esc pause.",
            ["slot_fire"] = "WEAPON", ["slot_alt"] = "ALT FIRE", ["slot_skill"] = "SKILL 1", ["slot_skill2"] = "SKILL 2", ["slot_ult"] = "ULTIMATE", ["slot_passive"] = "PASSIVE",
            ["rmb"] = "R-Click",
            ["feed_swallowed"] = "{0} swallowed {1} whole", ["swallowed_by"] = "{0} SWALLOWED YOU", ["swallowed_sub"] = "Spat out in {0:0.0} s · 15 damage every half second", ["swallowed_tag"] = "INSIDE",
            ["feed_saved"] = "{0} kept {1} alive", ["feed_revived"] = "{0} brought back {1}",
            ["st_stun"] = "STUNNED", ["st_blind"] = "BLINDED", ["st_astray"] = "LED ASTRAY", ["st_nightmare"] = "NIGHTMARE", ["st_pinned"] = "PINNED DOWN",
            ["st_root"] = "SNARED", ["st_swallowed"] = "SWALLOWED", ["st_hidden"] = "HIDDEN IN THE SOIL", ["st_mark"] = "MARKED", ["st_slow"] = "SLOWED",
            ["st_noheal"] = "CANNOT HEAL", ["st_burn"] = "BURNING", ["st_lament"] = "LAMENT", ["st_haste"] = "SWIFT", ["st_ring"] = "PERI'S RING",
            ["st_disguise"] = "DISGUISED", ["st_under"] = "UNDERGROUND", ["st_sight"] = "THE PACK SEES ALL",
            ["health"] = "{0}  ·  {1} HEALTH",
            ["weapon"] = "WEAPON", ["skill"] = "SKILL", ["ultimate"] = "ULTIMATE",
            ["ride"] = "RIDE OUT", ["loading"] = "Raising the steppe…",
            ["you"] = " (YOU)", ["you_lower"] = " (you)",
            ["map"] = "BATTLEFIELD", ["tug"] = "TUĞ", ["tug_carried"] = "TUĞ TAKEN", ["cart"] = "KAĞNI",
            ["feed_seized"] = "{0} seized the tuğ!", ["feed_dropped"] = "The {0} tuğ is on the ground", ["feed_returned"] = "The {0} tuğ is home",
            ["feed_captured"] = "{0} brought the tuğ home: a round for {1}", ["feed_checkpoint"] = "The cart reached checkpoint {0}",
            ["tug_seized"] = "Tuğ seized", ["tug_seized_sub"] = "Carry it to your own tuğ.",
            ["tug_taken"] = "Our tuğ is taken", ["tug_taken_sub"] = "Catch the carrier before they reach their base.",
            ["tug_both"] = "BOTH TUĞS TAKEN", ["tug_ours_have"] = "WE HOLD THEIR TUĞ", ["tug_they_have"] = "THEY HOLD OUR TUĞ",
            ["round_n"] = "ROUND {0}", ["round_next"] = "ROUND {0} SOON", ["round_won"] = "Round won", ["round_lost"] = "Round lost", ["round_draw"] = "Round drawn",
            ["ctf_sub"] = "Seize the enemy tuğ, keep yours.", ["checkpoint"] = "Checkpoint {0}", ["overtime"] = "OVERTIME", ["cp_n"] = "{0}/{1}", ["cart_start"] = "START", ["checkpoint_sub"] = "+{0} seconds",
            ["cart_moving"] = "THE CART MOVES", ["cart_contested"] = "CART CONTESTED", ["cart_back"] = "THE CART ROLLS BACK",
            ["cart_attack"] = "ESCORT THE CART", ["cart_defend"] = "STOP THE CART",
            ["start_ctf"] = "Seize the Tuğ", ["start_escort_a"] = "Escort the kağnı", ["start_escort_d"] = "Stop the kağnı",
            ["start_escort_sub"] = "Stand by the cart to move it to the pass in the iron mountain.",
            ["final_score"] = "{0} · final score {1} – {2}",
            ["vs_bots"] = "VS BOTS", ["vs_players"] = "PLAYER MATCH", ["net_you"] = "You play as {0}",
            ["net_rooms"] = "ROOMS ON THIS NETWORK", ["net_searching"] = "Searching… Rooms on the same Wi-Fi network appear here. Or host one yourself.",
            ["net_join"] = "JOIN", ["net_host"] = "HOST A ROOM", ["net_by_address"] = "JOIN BY ADDRESS (LOCAL OR INTERNET)",
            ["net_connecting"] = "Connecting…", ["net_leave"] = "LEAVE", ["net_host_badge"] = "YOU HOST", ["net_joined"] = "JOINED",
            ["net_bot_seat"] = "Bot", ["net_team"] = "SWITCH SIDE", ["net_ready"] = "READY", ["net_not_ready"] = "NOT READY",
            ["net_start"] = "START", ["net_wait"] = "WAITING…", ["net_hero_hint"] = "HERO", ["net_room_of"] = "{0}'s room",
            ["net_failed"] = "Could not connect.", ["net_host_left"] = "The host left the match.", ["net_cant_host"] = "Could not open a room ({0}).",
            ["net_pf_mobile"] = "MOBILE VS MOBILE", ["net_pf_pc"] = "PC VS PC",
            ["net_wrong_pf_mobile"] = "That room is for mobile players only.", ["net_wrong_pf_pc"] = "That room is for PC players only.",
            ["net_old_version"] = "That room runs another game version.", ["net_in_match"] = "That room is already in a match.",
            ["net_full"] = "That room is full.", ["net_need_pass"] = "This room is locked: type its password, then join again.", ["net_bad_pass"] = "Wrong password.",
            ["net_locked"] = "LOCKED", ["net_pass"] = "ROOM PASSWORD (OPTIONAL)", ["net_pass_hint"] = "No password", ["net_host_locked"] = "HOST A LOCKED ROOM",
            ["net_friends"] = "FRIENDS ({0})", ["net_no_friends"] = "No friends yet. In a room, press FRIEND next to a player.",
            ["net_in_room"] = "In: {0}", ["net_not_seen"] = "Not in a room nearby", ["net_unfriend"] = "REMOVE",
            ["net_ungroup"] = "LEAVE GROUP", ["net_b_group"] = "GROUP", ["net_b_friend"] = "FRIEND", ["net_b_mute"] = "MUTE", ["net_b_unmute"] = "MUTED",
            ["tut_title"] = "PRACTICE", ["tut_sub"] = "The dummies won't fight back. Follow the steps.", ["tut_step"] = "STEP {0} OF {1}", ["tut_skip"] = "Skip",
            ["tut_move"] = "Move around", ["tut_move_pc"] = "W A S D to walk. Walk a few steps.", ["tut_move_touch"] = "Drag on the left side of the screen to walk.",
            ["tut_look"] = "Look around", ["tut_look_pc"] = "Move the mouse to turn. Look all the way around.", ["tut_look_touch"] = "Drag on the right side of the screen to turn.",
            ["tut_jump"] = "Jump", ["tut_jump_pc"] = "Press Space.", ["tut_jump_touch"] = "Tap the jump button (bottom right).",
            ["tut_fire"] = "Attack the enemy in front of you", ["tut_fire_pc"] = "Left click to attack. Land 3 hits.", ["tut_fire_touch"] = "Hold the attack button while aiming at them. Land 3 hits.",
            ["tut_alt"] = "Use your second attack", ["tut_alt_pc"] = "Right click. Every hero's is different.", ["tut_alt_touch"] = "Tap the alt-fire button next to attack.",
            ["tut_skill"] = "Use your first skill", ["tut_skill_pc"] = "Press E. Skills recharge after use.", ["tut_skill_touch"] = "Tap the first skill button.",
            ["tut_skill2"] = "Use your second skill", ["tut_skill2_pc"] = "Press Shift.", ["tut_skill2_touch"] = "Tap the second skill button.",
            ["tut_ult"] = "Unleash your ultimate", ["tut_ult_pc"] = "Press Q. We filled it for you.", ["tut_ult_touch"] = "Tap the ultimate button. We filled it for you.",
            ["tut_takedown"] = "Take the enemy down", ["tut_takedown_pc"] = "Finish them with attacks and skills.", ["tut_takedown_touch"] = "Finish them with attacks and skills.",
            ["tut_done"] = "You're ready!", ["tut_done_sub"] = "Each mode explains how it is won the first time you play it.",
            ["tut_play"] = "PLAY A MATCH", ["tut_home"] = "Home", ["tut_new"] = "New to Ötüken?", ["tut_new_sub"] = "Learn the controls in two minutes.", ["tut_start"] = "Start the tutorial", ["tut_again"] = "Play the tutorial again",
            ["mode_how"] = "{0}: how to win",
            ["mhelp_control"] = "Stand by the Kut Tree in the middle to claim it. The first side to 100% control wins.",
            ["mhelp_ctf"] = "Take the enemy's tuğ from their base and carry it home while yours is safe. Best of three rounds.",
            ["mhelp_escort"] = "Attackers walk the ox cart to the pass in the iron mountain; defenders stop it until time runs out.",
            ["mhelp_deathmatch"] = "Two teams, only takedowns count. First to 30 takedowns wins.",
            ["mhelp_ffa"] = "Eight heroes, everyone for themselves. First to 20 takedowns wins.",
            ["vs_strong"] = "STRONG AGAINST", ["vs_weak"] = "WATCH OUT FOR",
            ["tab_stats"] = "STATISTICS", ["st_career"] = "CAREER", ["st_matches"] = "Matches", ["st_wins"] = "Wins", ["st_winrate"] = "Win rate", ["st_kills"] = "Takedowns", ["st_deaths"] = "Deaths", ["st_kd"] = "K/D", ["st_assists"] = "Assists", ["st_dealt"] = "Damage dealt", ["st_healed"] = "Healing", ["st_streak"] = "Best streak", ["st_time"] = "Time played", ["st_losses"] = "Losses / draws", ["st_none"] = "Play a match and your numbers appear here.", ["st_heroes"] = "HEROES", ["st_modes"] = "MODES",
            ["mode_control"] = "Kut Tree", ["mode_ctf"] = "Seize the Tuğ", ["mode_escort"] = "The Exodus", ["mode_deathmatch"] = "Team Deathmatch", ["mode_ffa"] = "Free-for-all",
            ["set_voice"] = "Voice chat", ["set_noise"] = "Noise suppression", ["ns_normal"] = "Normal", ["ns_strong"] = "Strong", ["set_msens"] = "Mic sensitivity", ["mic_test"] = "Test mic", ["mic_stop"] = "Stop test", ["mic_idle"] = "Press Test mic and speak", ["voices"] = "Voices", ["voice_ptt"] = "Push to talk", ["voice_open"] = "Open mic", ["set_voice_vol"] = "Voice volume",
            ["contested"] = "CONTESTED", ["claiming"] = "CLAIMING {0}", ["unclaimed"] = "TREE UNCLAIMED", ["our_tree"] = "YOUR TREE", ["enemy_tree"] = "ENEMY TREE", ["kut_tree"] = "KUT TREE",
            ["fire"] = "FIRE", ["jump"] = "JUMP", ["fallen"] = "FALLEN", ["respawn"] = "Back at camp in {0}",
            ["tab_game"] = "GAME", ["tab_video"] = "GRAPHICS", ["tab_audio"] = "SOUND", ["tab_voice"] = "VOICE CHAT", ["tab_controls"] = "CONTROLS", ["tab_account"] = "ACCOUNT",
            ["set_sfx"] = "Sound effects", ["set_lines"] = "Hero voice lines", ["set_amb"] = "Ambience (wind, fire)", ["set_bgmute"] = "Mute in background", ["set_subs"] = "Subtitles (hero lines)",
            ["set_preset"] = "Quality preset", ["q_custom"] = "Custom", ["q_low"] = "Low", ["q_med"] = "Medium", ["q_high"] = "High",
            ["set_scale"] = "3D resolution", ["set_cap"] = "Frame limit", ["cap_none"] = "None",
            ["set_shadows"] = "Shadows", ["sh_low"] = "Low", ["sh_high"] = "High", ["set_grass"] = "Grass", ["grass_some"] = "Sparse", ["grass_full"] = "Full",
            ["set_window"] = "Display", ["win_window"] = "Window", ["win_borderless"] = "Borderless", ["win_full"] = "Full screen", ["set_res"] = "Window size", ["set_vsync"] = "VSync", ["set_hud"] = "HUD size",
            ["settings"] = "SETTINGS", ["feedback"] = "FEEDBACK", ["story"] = "STORY", ["close"] = "CLOSE", ["on"] = "On", ["off"] = "Off",
            ["set_view"] = "Camera", ["view_tps"] = "Third person", ["view_fps"] = "First person", ["set_sens"] = "Look sensitivity", ["set_invert"] = "Invert vertical look", ["set_volume"] = "Master volume", ["set_music"] = "Music",
            ["set_fps"] = "Performance readout", ["perf_full"] = "Full", ["set_name"] = "Your name", ["set_dmg"] = "Damage numbers", ["set_vib"] = "Vibration", ["set_lang"] = "Language",
            ["keys_edit"] = "Key bindings", ["keys_title"] = "Key bindings", ["keys_hint"] = "Click an action, then press the new key. Esc cancels.", ["keys_reset"] = "Reset to defaults",
            ["key_fwd"] = "Forward", ["key_back"] = "Back", ["key_left"] = "Left", ["key_right"] = "Right", ["key_jump"] = "Jump", ["key_skill"] = "Skill 1", ["key_skill2"] = "Skill 2", ["key_ult"] = "Ultimate", ["key_hero"] = "Change hero", ["key_talk"] = "Push to talk",
            ["fb_intro"] = "Found a bug or have an idea? Tell us. Your game version and device are attached automatically.",
            ["fb_kind"] = "Type", ["fb_bug"] = "Bug", ["fb_idea"] = "Idea", ["fb_other"] = "Other", ["fb_rating"] = "Your rating", ["fb_hint"] = "What happened, or what would make the game better?", ["fb_send"] = "SEND", ["fb_empty"] = "Write something or give a rating first.", ["fb_sending"] = "Sending...", ["fb_sent"] = "Thank you! Your feedback was sent.", ["fb_browser"] = "Opened in your browser: press Submit there to send it.",
            ["acc_offline_now"] = "No connection. Check your internet and try again.", ["acc_name_rule"] = "A name is 3–20 letters, digits or _, with no spaces.", ["acc_name_week"] = "You can change your name once a week.",
            ["login_tag"] = "Five riders a side. One steppe. Under the Blue Sky.",
            ["login_title"] = "SIGN IN", ["login_google"] = "CONTINUE WITH GOOGLE", ["login_apple"] = "CONTINUE WITH APPLE", ["login_soon"] = "SOON", ["login_offline"] = "PLAY OFFLINE",
            ["login_new"] = "New to Ötüken? Your account is made the first time you sign in.",
            ["login_legal"] = "By continuing you accept the Terms and Privacy Policy.",
            ["login_wait"] = "Signing in…", ["login_cancel"] = "CANCEL", ["login_quit"] = "QUIT GAME", ["login_retry"] = "TRY AGAIN",
            ["signup_title"] = "CHOOSE YOUR NAME", ["signup_intro"] = "This is the name other riders see in matches. 3–20 letters, digits or _.", ["signup_go"] = "ENTER ÖTÜKEN", ["signup_as"] = "Signed in as {0}",
            ["login_or"] = "or", ["login_email"] = "CONTINUE WITH EMAIL", ["em_title_in"] = "SIGN IN WITH EMAIL", ["em_title_up"] = "CREATE AN ACCOUNT",
            ["em_tab_in"] = "SIGN IN", ["em_tab_up"] = "SIGN UP", ["em_email"] = "Email", ["em_pw"] = "Password", ["em_pw2"] = "Password again",
            ["em_go_in"] = "SIGN IN", ["em_go_up"] = "CREATE ACCOUNT", ["em_forgot"] = "Forgot your password?", ["em_back"] = "‹  BACK",
            ["em_sent"] = "We sent a confirmation email to {0}.", ["em_check_title"] = "CONFIRM YOUR EMAIL",
            ["em_check_how"] = "Open the email and click the link, then press the button below. Or type the 6-digit code if included.",
            ["em_confirmed"] = "I CONFIRMED, SIGN IN", ["em_code"] = "Code from the email", ["em_verify"] = "VERIFY", ["em_resend"] = "Send the email again",
            ["em_not_confirmed"] = "This email is not confirmed yet. Click the link in the email we sent you.",
            ["em_bad_login"] = "Wrong email or password.", ["em_weak"] = "Choose a stronger password: at least 8 characters.", ["em_invalid"] = "That email address does not look right.",
            ["em_exists"] = "An account with this email already exists. Sign in instead.", ["em_code_bad"] = "The code is wrong or has expired.", ["em_slow"] = "Too many emails for now. Wait a few minutes.",
            ["em_same_pw"] = "The new password must differ from the old one.", ["em_pw_short"] = "A password needs at least 8 characters.", ["em_pw_differ"] = "The two passwords do not match.",
            ["em_reset_title"] = "RESET YOUR PASSWORD", ["em_reset_how"] = "We will email you a code to set a new password.", ["em_send_code"] = "SEND CODE", ["em_reset_sent"] = "We sent a reset email to {0}.", ["em_new_pw"] = "New password", ["em_set_pw"] = "SET PASSWORD", ["em_pw_changed"] = "Your password is changed.",
            ["set_avatar"] = "Avatar", ["avatar_pick"] = "CHOOSE AVATAR", ["acc_title"] = "Sign in", ["acc_role"] = "Role", ["role_player"] = "Player", ["role_developer"] = "Developer", ["role_maintainer"] = "Maintainer", ["role_admin"] = "Admin",
            ["acc_out"] = "SIGN OUT", ["acc_no_backend"] = "Online accounts are not switched on in this build yet.", ["acc_failed"] = "Sign-in failed. Try again.", ["acc_browser"] = "Finish signing in in your browser, then come back to the game.", ["acc_back_to_game"] = "Signed in. You can close this tab and go back to Ötüken.", ["acc_name_taken"] = "That name is taken or not allowed.",
            ["story_myth"] = "IN THE MYTHS", ["story_play"] = "HOW TO PLAY", ["story_diff"] = "Difficulty: {0}",
            ["paused"] = "PAUSED", ["resume"] = "RESUME", ["leave"] = "LEAVE MATCH",
            ["victory"] = "VICTORY", ["defeat"] = "DEFEAT", ["draw"] = "DRAW", ["draw_sub"] = "Neither side could hold the tree.",
            ["won_sub"] = "{0} holds Ötüken. Your side's claim reached {1}.", ["lost_sub"] = "{0} took Ötüken. Your side reached {1}.",
            ["col_hero"] = "HERO", ["col_k"] = "K", ["col_d"] = "D", ["col_dmg"] = "DAMAGE", ["col_heal"] = "HEALING",
            ["rematch"] = "REMATCH", ["change_hero"] = "CHANGE HERO", ["your_hero"] = "YOUR HERO", ["tk_you"] = "TAKEDOWN", ["tk_assist"] = "ASSIST", ["tk_count"] = "{0} takedowns this match", ["killed_by"] = "Taken down by {0}", ["tk_multi"] = "DOUBLE|TRIPLE|QUADRA|PENTA|LEGENDARY",
            ["pick_now"] = "You are in your spawn area: the change is instant.", ["pick_next"] = "You will come back as this hero at your next respawn.", ["pick_dead"] = "You will come back as this hero.", ["next_hero"] = "Next: {0}", ["back_pause"] = "BACK",
            ["start_title"] = "Hold the Kut Tree", ["start_sub"] = "Stand under its branches. Break the ground if you must.",
            ["taken_title"] = "Tree taken", ["taken_sub"] = "Hold it to raise your claim", ["lost_title"] = "Tree lost", ["lost_sub2"] = "Stand under the branches to win it back",
            ["feed_kill"] = "{0}  ▸  {1}", ["feed_ult"] = "{0}: {1}!", ["feed_took"] = "{0} took the Kut Tree",
            ["lang_button"] = "TÜRKÇE",
            ["tab_home"] = "HOME", ["set_bop"] = "Button opacity", ["set_gyro"] = "Gyro aiming", ["set_gsens"] = "Gyro speed", ["lay_edit"] = "EDIT BUTTON LAYOUT", ["lay_reset"] = "RESET", ["lay_done"] = "DONE",
            ["start_dm"] = "TEAM DEATHMATCH", ["start_ffa"] = "FREE-FOR-ALL", ["ffa_status"] = "To {0} · you are #{1} of {2}", ["dm_status"] = "First to {0} takedowns",
            ["play_big"] = "PLAY", ["back"] = "BACK", ["how_play"] = "HOW DO YOU WANT TO PLAY?", ["tab_heroes"] = "HEROES", ["select_hero"] = "SELECT",
            ["news_tag"] = "NEW", ["news_title"] = "The steppe fights back", ["news_body"] = "Larch groves, raided yurts and wrecked caravans are the cover now. Find the high ground on the ridges.",
            ["play_hint"] = "ENTER", ["hide_hint"] = "H  hide interface", ["show_hint"] = "H  show interface", ["game_mode"] = "GAME MODE",
            ["admin_btn"] = "ADMIN / TEST (F9)", ["admin_title"] = "ADMIN / TEST MENU", ["admin_god"] = "God mode", ["admin_cd"] = "No cooldowns", ["admin_ult"] = "Full ultimate",
            ["admin_perf"] = "Perf overlay", ["admin_speed"] = "Game speed", ["admin_map"] = "Map / mode", ["admin_allies"] = "Ally bots", ["admin_foes"] = "Enemy bots",
            ["admin_kill"] = "KILL ALL FOES", ["admin_restart"] = "RESTART MATCH",
        };

        static readonly Dictionary<string, string> Tr = new Dictionary<string, string>
        {
            ["eyebrow"] = "GÖKTÜRKLERİN KUTSAL OVASI",
            ["pitch"] = "Beşe beş, yıkılabilir arazide. Tarafının hâkimiyeti %100'e ulaşana dek Kut Ağacı'nı elinde tut.",
            ["choose"] = "KAHRAMANINI SEÇ",
            ["rival"] = "RAKİP GÜCÜ",
            ["controls"] = "Telefon: sol başparmakla yürü, sağ başparmağı kaydırarak bak; ATEŞ düğmesine basılı tut. İkincil atış, zıplama, iki beceri ve nihai güç için düğmeler var.\nPC: WASD ile yürü, fareyle bak; sol tık ateş, sağ tık ikincil atış, Boşluk zıplar, E ve Shift beceriler, Q nihai güç, Esc duraklatır.",
            ["slot_fire"] = "SİLAH", ["slot_alt"] = "İKİNCİL", ["slot_skill"] = "BECERİ 1", ["slot_skill2"] = "BECERİ 2", ["slot_ult"] = "NİHAİ GÜÇ", ["slot_passive"] = "PASİF",
            ["rmb"] = "Sağ Tık",
            ["feed_swallowed"] = "{0}, {1} adlı düşmanını bir lokmada yuttu", ["swallowed_by"] = "{0} SENİ YUTTU", ["swallowed_sub"] = "{0:0.0} sn sonra tükürülürsün · yarım saniyede 15 hasar", ["swallowed_tag"] = "İÇİNDE",
            ["feed_saved"] = "{0}, {1} adlı dostunu ölümün elinden aldı", ["feed_revived"] = "{0}, {1} adlı dostunu diriltti",
            ["st_stun"] = "SERSEMLEDİN", ["st_blind"] = "GÖZLERİN KAMAŞTI", ["st_astray"] = "YOLUNU ŞAŞIRDIN", ["st_nightmare"] = "KARABASAN", ["st_pinned"] = "ÜSTÜNE ÇÖKÜLDÜ",
            ["st_root"] = "KAPANA KISILDIN", ["st_swallowed"] = "YUTULDUN", ["st_hidden"] = "TOPRAKTA SAKLISIN", ["st_mark"] = "İŞARETLENDİN", ["st_slow"] = "YAVAŞLADIN",
            ["st_noheal"] = "İYİLEŞEMEZSİN", ["st_burn"] = "YANIYORSUN", ["st_lament"] = "AĞIT", ["st_haste"] = "HIZLISIN", ["st_ring"] = "PERİ'NİN YÜZÜĞÜ",
            ["st_disguise"] = "KILIK DEĞİŞTİRDİN", ["st_under"] = "YERALTINDASIN", ["st_sight"] = "SÜRÜ HER ŞEYİ GÖRÜYOR",
            ["health"] = "{0}  ·  {1} CAN",
            ["weapon"] = "SİLAH", ["skill"] = "BECERİ", ["ultimate"] = "NİHAİ GÜÇ",
            ["ride"] = "ATLAN!", ["loading"] = "Bozkır hazırlanıyor…",
            ["you"] = " (SEN)", ["you_lower"] = " (sen)",
            ["map"] = "SAVAŞ ALANI", ["tug"] = "TUĞ", ["tug_carried"] = "TUĞ KAPILDI", ["cart"] = "KAĞNI",
            ["feed_seized"] = "{0} tuğu kaptı!", ["feed_dropped"] = "{0} tuğu yerde", ["feed_returned"] = "{0} tuğu yerine döndü",
            ["feed_captured"] = "{0} tuğu getirdi: raunt {1} tarafının", ["feed_checkpoint"] = "Kağnı {0}. konak yerine vardı",
            ["tug_seized"] = "Tuğ kapıldı", ["tug_seized_sub"] = "Onu kendi tuğunun yanına götür.",
            ["tug_taken"] = "Tuğumuz kapıldı", ["tug_taken_sub"] = "Taşıyan üssüne varmadan onu yakala.",
            ["tug_both"] = "İKİ TUĞ DA KAPILDI", ["tug_ours_have"] = "ONLARIN TUĞU BİZDE", ["tug_they_have"] = "TUĞUMUZ ONLARDA",
            ["round_n"] = "{0}. RAUNT", ["round_next"] = "{0}. RAUNT BAŞLIYOR", ["round_won"] = "Raunt bizim", ["round_lost"] = "Raunt onların", ["round_draw"] = "Raunt berabere",
            ["ctf_sub"] = "Düşman tuğunu kap, kendininkini koru.", ["checkpoint"] = "{0}. konak", ["overtime"] = "UZATMA", ["cp_n"] = "{0}/{1}", ["cart_start"] = "BAŞLANGIÇ", ["checkpoint_sub"] = "+{0} saniye",
            ["cart_moving"] = "KAĞNI İLERLİYOR", ["cart_contested"] = "KAĞNI ÇEKİŞMELİ", ["cart_back"] = "KAĞNI GERİ KAYIYOR",
            ["cart_attack"] = "KAĞNIYI GÖTÜR", ["cart_defend"] = "KAĞNIYI DURDUR",
            ["start_ctf"] = "Tuğ Kapma", ["start_escort_a"] = "Kağnıyı götür", ["start_escort_d"] = "Kağnıyı durdur",
            ["start_escort_sub"] = "Kağnıyı demir dağdaki geçide yürütmek için yanında dur.",
            ["final_score"] = "{0} · sonuç {1} – {2}",
            ["vs_bots"] = "BOTLARA KARŞI", ["vs_players"] = "OYUNCU MAÇI", ["net_you"] = "Adın: {0}",
            ["net_rooms"] = "BU AĞDAKİ ODALAR", ["net_searching"] = "Aranıyor… Aynı Wi-Fi ağındaki odalar burada görünür. Ya da kendin bir oda kur.",
            ["net_join"] = "KATIL", ["net_host"] = "ODA KUR", ["net_by_address"] = "ADRESLE KATIL (YEREL YA DA İNTERNET)",
            ["net_connecting"] = "Bağlanıyor…", ["net_leave"] = "AYRIL", ["net_host_badge"] = "ODA SENİN", ["net_joined"] = "KATILDIN",
            ["net_bot_seat"] = "Bot", ["net_team"] = "TARAF DEĞİŞTİR", ["net_ready"] = "HAZIRIM", ["net_not_ready"] = "HAZIR DEĞİLİM",
            ["net_start"] = "BAŞLAT", ["net_wait"] = "BEKLENİYOR…", ["net_hero_hint"] = "KAHRAMAN", ["net_room_of"] = "{0} odası",
            ["net_failed"] = "Bağlanılamadı.", ["net_host_left"] = "Oda sahibi maçtan ayrıldı.", ["net_cant_host"] = "Oda açılamadı ({0}).",
            ["net_pf_mobile"] = "MOBİL – MOBİL", ["net_pf_pc"] = "PC – PC",
            ["net_wrong_pf_mobile"] = "Bu oda yalnızca mobil oyunculara açık.", ["net_wrong_pf_pc"] = "Bu oda yalnızca PC oyuncularına açık.",
            ["net_old_version"] = "Bu odada oyunun başka bir sürümü çalışıyor.", ["net_in_match"] = "Bu oda şu an maçta.",
            ["net_full"] = "Bu oda dolu.", ["net_need_pass"] = "Bu oda şifreli: şifresini yaz, sonra yeniden katıl.", ["net_bad_pass"] = "Şifre yanlış.",
            ["net_locked"] = "ŞİFRELİ", ["net_pass"] = "ODA ŞİFRESİ (İSTEĞE BAĞLI)", ["net_pass_hint"] = "Şifresiz", ["net_host_locked"] = "ŞİFRELİ ODA KUR",
            ["net_friends"] = "ARKADAŞLAR ({0})", ["net_no_friends"] = "Henüz arkadaşın yok. Bir odada oyuncunun yanındaki DOST düğmesine bas.",
            ["net_in_room"] = "Odada: {0}", ["net_not_seen"] = "Yakında bir odada değil", ["net_unfriend"] = "SİL",
            ["net_ungroup"] = "GRUPTAN ÇIK", ["net_b_group"] = "GRUP", ["net_b_friend"] = "DOST", ["net_b_mute"] = "SUSTUR", ["net_b_unmute"] = "SUSKUN",
            ["tut_title"] = "ALIŞTIRMA", ["tut_sub"] = "Kuklalar karşılık vermez. Adımları izle.", ["tut_step"] = "ADIM {0} / {1}", ["tut_skip"] = "Geç",
            ["tut_move"] = "Yürü", ["tut_move_pc"] = "Yürümek için W A S D. Birkaç adım at.", ["tut_move_touch"] = "Yürümek için ekranın solunda sürükle.",
            ["tut_look"] = "Etrafına bak", ["tut_look_pc"] = "Dönmek için fareyi oynat. Tam bir tur dön.", ["tut_look_touch"] = "Dönmek için ekranın sağında sürükle.",
            ["tut_jump"] = "Zıpla", ["tut_jump_pc"] = "Boşluk tuşuna bas.", ["tut_jump_touch"] = "Zıplama düğmesine dokun (sağ alt).",
            ["tut_fire"] = "Önündeki düşmana saldır", ["tut_fire_pc"] = "Saldırmak için sol tık. 3 vuruş yap.", ["tut_fire_touch"] = "Nişan alıp saldırı düğmesini basılı tut. 3 vuruş yap.",
            ["tut_alt"] = "İkinci saldırını kullan", ["tut_alt_pc"] = "Sağ tık. Her kahramanınki farklıdır.", ["tut_alt_touch"] = "Saldırının yanındaki ikincil düğmeye dokun.",
            ["tut_skill"] = "İlk yeteneğini kullan", ["tut_skill_pc"] = "E tuşuna bas. Yetenekler kullanınca dolar.", ["tut_skill_touch"] = "İlk yetenek düğmesine dokun.",
            ["tut_skill2"] = "İkinci yeteneğini kullan", ["tut_skill2_pc"] = "Shift tuşuna bas.", ["tut_skill2_touch"] = "İkinci yetenek düğmesine dokun.",
            ["tut_ult"] = "Büyük gücünü sal", ["tut_ult_pc"] = "Q tuşuna bas. Senin için doldurduk.", ["tut_ult_touch"] = "Nihai güç düğmesine dokun. Senin için doldurduk.",
            ["tut_takedown"] = "Düşmanı alt et", ["tut_takedown_pc"] = "Saldırı ve yeteneklerle işini bitir.", ["tut_takedown_touch"] = "Saldırı ve yeteneklerle işini bitir.",
            ["tut_done"] = "Hazırsın!", ["tut_done_sub"] = "Her mod, ilk oynadığında nasıl kazanılacağını anlatır.",
            ["tut_play"] = "MAÇ OYNA", ["tut_home"] = "Ana sayfa", ["tut_new"] = "Ötüken'de yeni misin?", ["tut_new_sub"] = "Kontrolleri iki dakikada öğren.", ["tut_start"] = "Eğitime başla", ["tut_again"] = "Eğitimi yeniden oyna",
            ["mode_how"] = "{0}: nasıl kazanılır",
            ["mhelp_control"] = "Ortadaki Kut Ağacı'nın yanında durarak onu ele geçir. %100 hâkimiyete ilk ulaşan taraf kazanır.",
            ["mhelp_ctf"] = "Düşmanın tuğunu üssünden kap ve kendi tuğun yerindeyken eve getir. Üç raundun ikisini alan kazanır.",
            ["mhelp_escort"] = "Saldıranlar kağnıyı demir dağdaki geçide yürütür; savunanlar süre bitene kadar durdurur.",
            ["mhelp_deathmatch"] = "İki takım, yalnız alt etmeler sayılır. 30 düşürmeye ilk varan kazanır.",
            ["mhelp_ffa"] = "Sekiz kahraman, herkes kendi için. 20 düşürmeye ilk varan kazanır.",
            ["vs_strong"] = "GÜÇLÜ OLDUĞU", ["vs_weak"] = "DİKKAT ETMESİ GEREKEN",
            ["tab_stats"] = "İSTATİSTİKLER", ["st_career"] = "KARİYER", ["st_matches"] = "Maç", ["st_wins"] = "Galibiyet", ["st_winrate"] = "Kazanma", ["st_kills"] = "Alt etme", ["st_deaths"] = "Ölüm", ["st_kd"] = "A/Ö", ["st_assists"] = "Yardım", ["st_dealt"] = "Verilen hasar", ["st_healed"] = "İyileştirme", ["st_streak"] = "En iyi seri", ["st_time"] = "Oynama süresi", ["st_losses"] = "Yenilgi / berabere", ["st_none"] = "Bir maç oyna, rakamların burada görünür.", ["st_heroes"] = "KAHRAMANLAR", ["st_modes"] = "MODLAR",
            ["mode_control"] = "Kut Ağacı", ["mode_ctf"] = "Tuğ Kapma", ["mode_escort"] = "Göç", ["mode_deathmatch"] = "Ölüm Maçı", ["mode_ffa"] = "Herkes Herkese",
            ["set_voice"] = "Sesli sohbet", ["set_noise"] = "Gürültü engelleme", ["ns_normal"] = "Normal", ["ns_strong"] = "Güçlü", ["set_msens"] = "Mikrofon hassasiyeti", ["mic_test"] = "Mikrofonu dene", ["mic_stop"] = "Denemeyi bitir", ["mic_idle"] = "Mikrofonu dene'ye bas ve konuş", ["voices"] = "Sesler", ["voice_ptt"] = "Bas-konuş", ["voice_open"] = "Açık mikrofon", ["set_voice_vol"] = "Ses düzeyi (sohbet)",
            ["contested"] = "ÇEKİŞMELİ", ["claiming"] = "ALINIYOR {0}", ["unclaimed"] = "AĞAÇ SAHİPSİZ", ["our_tree"] = "AĞAÇ SİZDE", ["enemy_tree"] = "AĞAÇ DÜŞMANDA", ["kut_tree"] = "KUT AĞACI",
            ["fire"] = "ATEŞ", ["jump"] = "ZIPLA", ["fallen"] = "DÜŞTÜN", ["respawn"] = "{0} sn sonra obaya dönüyorsun",
            ["tab_game"] = "OYUN", ["tab_video"] = "GÖRÜNTÜ", ["tab_audio"] = "SES", ["tab_voice"] = "SESLİ SOHBET", ["tab_controls"] = "KONTROLLER", ["tab_account"] = "HESAP",
            ["set_sfx"] = "Efekt sesleri", ["set_lines"] = "Kahraman sözleri", ["set_amb"] = "Ortam (rüzgâr, ateş)", ["set_bgmute"] = "Arka planda sessiz", ["set_subs"] = "Altyazı (kahraman sözleri)",
            ["set_preset"] = "Kalite ayarı", ["q_custom"] = "Özel", ["q_low"] = "Düşük", ["q_med"] = "Orta", ["q_high"] = "Yüksek",
            ["set_scale"] = "3B çözünürlük", ["set_cap"] = "Kare sınırı", ["cap_none"] = "Yok",
            ["set_shadows"] = "Gölgeler", ["sh_low"] = "Düşük", ["sh_high"] = "Yüksek", ["set_grass"] = "Çimen", ["grass_some"] = "Seyrek", ["grass_full"] = "Tam",
            ["set_window"] = "Ekran", ["win_window"] = "Pencere", ["win_borderless"] = "Kenarsız", ["win_full"] = "Tam ekran", ["set_res"] = "Pencere boyutu", ["set_vsync"] = "VSync", ["set_hud"] = "Arayüz boyutu",
            ["settings"] = "AYARLAR", ["feedback"] = "GERİ BİLDİRİM", ["story"] = "HİKÂYESİ", ["close"] = "KAPAT", ["on"] = "Açık", ["off"] = "Kapalı",
            ["set_view"] = "Kamera", ["view_tps"] = "Üçüncü şahıs", ["view_fps"] = "Birinci şahıs", ["set_sens"] = "Bakış hassasiyeti", ["set_invert"] = "Dikey bakışı ters çevir", ["set_volume"] = "Genel ses", ["set_music"] = "Müzik",
            ["set_fps"] = "Performans bilgisi", ["perf_full"] = "Tam", ["set_name"] = "Adın", ["set_dmg"] = "Hasar sayıları", ["set_vib"] = "Titreşim", ["set_lang"] = "Dil",
            ["keys_edit"] = "Tuş atamaları", ["keys_title"] = "Tuş atamaları", ["keys_hint"] = "Bir eyleme tıkla, sonra yeni tuşa bas. Esc vazgeçer.", ["keys_reset"] = "Varsayılana dön",
            ["key_fwd"] = "İleri", ["key_back"] = "Geri", ["key_left"] = "Sol", ["key_right"] = "Sağ", ["key_jump"] = "Zıpla", ["key_skill"] = "Yetenek 1", ["key_skill2"] = "Yetenek 2", ["key_ult"] = "Nihai", ["key_hero"] = "Kahraman değiştir", ["key_talk"] = "Bas konuş",
            ["fb_intro"] = "Bir hata mı buldun, bir fikrin mi var? Bize yaz. Oyun sürümün ve cihazın otomatik eklenir.",
            ["fb_kind"] = "Tür", ["fb_bug"] = "Hata", ["fb_idea"] = "Öneri", ["fb_other"] = "Diğer", ["fb_rating"] = "Puanın", ["fb_hint"] = "Ne oldu, ya da oyunu ne daha iyi yapardı?", ["fb_send"] = "GÖNDER", ["fb_empty"] = "Önce bir şey yaz ya da puan ver.", ["fb_sending"] = "Gönderiliyor...", ["fb_sent"] = "Teşekkürler! Geri bildirimin gönderildi.", ["fb_browser"] = "Tarayıcında açıldı: göndermek için oradaki Submit düğmesine bas.",
            ["acc_offline_now"] = "Bağlantı yok. İnternetini kontrol edip yeniden dene.", ["acc_name_rule"] = "Ad 3–20 harf, rakam ya da _ olmalı, boşluksuz.", ["acc_name_week"] = "Adını haftada bir değiştirebilirsin.",
            ["login_tag"] = "Her yanda beş akıncı. Tek bozkır. Gök Tengri'nin altında.",
            ["login_title"] = "GİRİŞ YAP", ["login_google"] = "GOOGLE İLE DEVAM ET", ["login_apple"] = "APPLE İLE DEVAM ET", ["login_soon"] = "YAKINDA", ["login_offline"] = "ÇEVRİMDIŞI OYNA",
            ["login_new"] = "Ötüken'de yeni misin? Hesabın ilk girişte açılır.",
            ["login_legal"] = "Devam ederek Koşulları ve Gizlilik Politikasını kabul edersin.",
            ["login_wait"] = "Giriş yapılıyor…", ["login_cancel"] = "VAZGEÇ", ["login_quit"] = "OYUNDAN ÇIK", ["login_retry"] = "YENİDEN DENE",
            ["signup_title"] = "ADINI SEÇ", ["signup_intro"] = "Maçlarda diğer akıncıların göreceği ad. 3–20 harf, rakam ya da _.", ["signup_go"] = "ÖTÜKEN'E GİR", ["signup_as"] = "{0} olarak giriş yapıldı",
            ["login_or"] = "veya", ["login_email"] = "E-POSTA İLE DEVAM ET", ["em_title_in"] = "E-POSTA İLE GİRİŞ", ["em_title_up"] = "HESAP OLUŞTUR",
            ["em_tab_in"] = "GİRİŞ", ["em_tab_up"] = "KAYIT OL", ["em_email"] = "E-posta", ["em_pw"] = "Şifre", ["em_pw2"] = "Şifre (tekrar)",
            ["em_go_in"] = "GİRİŞ YAP", ["em_go_up"] = "HESAP OLUŞTUR", ["em_forgot"] = "Şifreni mi unuttun?", ["em_back"] = "‹  GERİ",
            ["em_sent"] = "{0} adresine bir doğrulama e-postası gönderdik.", ["em_check_title"] = "E-POSTANI DOĞRULA",
            ["em_check_how"] = "E-postayı açıp bağlantıya tıkla, sonra aşağıdaki düğmeye bas. E-postada 6 haneli kod varsa buraya yazabilirsin.",
            ["em_confirmed"] = "DOĞRULADIM, GİRİŞ YAP", ["em_code"] = "E-postadaki kod", ["em_verify"] = "DOĞRULA", ["em_resend"] = "E-postayı yeniden gönder",
            ["em_not_confirmed"] = "Bu e-posta henüz doğrulanmadı. Gönderdiğimiz e-postadaki bağlantıya tıkla.",
            ["em_bad_login"] = "E-posta ya da şifre yanlış.", ["em_weak"] = "Daha güçlü bir şifre seç: en az 8 karakter.", ["em_invalid"] = "Bu e-posta adresi doğru görünmüyor.",
            ["em_exists"] = "Bu e-postayla bir hesap zaten var. Giriş yap.", ["em_code_bad"] = "Kod yanlış ya da süresi dolmuş.", ["em_slow"] = "Şimdilik çok fazla e-posta gönderildi. Birkaç dakika bekle.",
            ["em_same_pw"] = "Yeni şifre eskisinden farklı olmalı.", ["em_pw_short"] = "Şifre en az 8 karakter olmalı.", ["em_pw_differ"] = "İki şifre aynı değil.",
            ["em_reset_title"] = "ŞİFRENİ SIFIRLA", ["em_reset_how"] = "Yeni şifre belirlemen için sana bir kod göndereceğiz.", ["em_send_code"] = "KOD GÖNDER", ["em_reset_sent"] = "{0} adresine bir sıfırlama e-postası gönderdik.", ["em_new_pw"] = "Yeni şifre", ["em_set_pw"] = "ŞİFREYİ DEĞİŞTİR", ["em_pw_changed"] = "Şifren değiştirildi.",
            ["set_avatar"] = "Avatar", ["avatar_pick"] = "AVATAR SEÇ", ["acc_title"] = "Giriş", ["acc_role"] = "Rol", ["role_player"] = "Oyuncu", ["role_developer"] = "Geliştirici", ["role_maintainer"] = "Bakımcı", ["role_admin"] = "Yönetici",
            ["acc_out"] = "ÇIKIŞ", ["acc_no_backend"] = "Çevrimiçi hesaplar bu sürümde henüz açık değil.", ["acc_failed"] = "Giriş başarısız. Yeniden dene.", ["acc_browser"] = "Girişi tarayıcında bitir, sonra oyuna dön.", ["acc_back_to_game"] = "Giriş yapıldı. Bu sekmeyi kapatıp Ötüken'e dönebilirsin.", ["acc_name_taken"] = "Bu ad alınmış ya da uygun değil.",
            ["story_myth"] = "MİTLERDE", ["story_play"] = "NASIL OYNANIR", ["story_diff"] = "Zorluk: {0}",
            ["paused"] = "DURAKLATILDI", ["resume"] = "DEVAM", ["leave"] = "MAÇTAN ÇIK",
            ["victory"] = "ZAFER", ["defeat"] = "YENİLGİ", ["draw"] = "BERABERE", ["draw_sub"] = "İki taraf da ağacı elinde tutamadı.",
            ["won_sub"] = "Ötüken'e {0} hükmediyor. Tarafının hâkimiyeti: {1}.", ["lost_sub"] = "Ötüken'i {0} aldı. Tarafının hâkimiyeti: {1}.",
            ["col_hero"] = "KAHRAMAN", ["col_k"] = "ÖLDÜRME", ["col_d"] = "ÖLÜM", ["col_dmg"] = "HASAR", ["col_heal"] = "İYİLEŞTİRME",
            ["rematch"] = "RÖVANŞ", ["change_hero"] = "KAHRAMAN DEĞİŞTİR", ["your_hero"] = "KAHRAMANIN", ["tk_you"] = "ALT ETTİN", ["tk_assist"] = "YARDIM", ["tk_count"] = "Bu maçta {0} alt etme", ["killed_by"] = "Seni alt eden: {0}", ["tk_multi"] = "ÇİFTE|ÜÇLÜ|DÖRTLÜ|BEŞLİ|DESTANSI",
            ["pick_now"] = "Doğuş alanındasın: hemen değişir.", ["pick_next"] = "Bir sonraki doğuşunda bu kahramanla döneceksin.", ["pick_dead"] = "Bu kahramanla döneceksin.", ["next_hero"] = "Sonraki: {0}", ["back_pause"] = "GERİ",
            ["start_title"] = "Kut Ağacı'nı tut", ["start_sub"] = "Dallarının altında dur. Gerekirse toprağı yar.",
            ["taken_title"] = "Ağaç alındı", ["taken_sub"] = "Hâkimiyetinizi artırmak için elinizde tutun", ["lost_title"] = "Ağaç kaybedildi", ["lost_sub2"] = "Geri almak için dallarının altına gir",
            ["feed_kill"] = "{0}  ▸  {1}", ["feed_ult"] = "{0}: {1}!", ["feed_took"] = "{0}, Kut Ağacı'nı aldı",
            ["lang_button"] = "ENGLISH",
            ["tab_home"] = "ANA SAYFA", ["set_bop"] = "Düğme görünürlüğü", ["set_gyro"] = "Jiroskopla nişan", ["set_gsens"] = "Jiroskop hızı", ["lay_edit"] = "DÜĞME DÜZENİNİ DEĞİŞTİR", ["lay_reset"] = "SIFIRLA", ["lay_done"] = "TAMAM",
            ["start_dm"] = "ÖLÜM MAÇI", ["start_ffa"] = "HERKES HERKESE", ["ffa_status"] = "{0}'ye ilk · sıran {1}/{2}", ["dm_status"] = "{0} düşürmeye ilk ulaşan kazanır",
            ["play_big"] = "OYNA", ["back"] = "GERİ", ["how_play"] = "NASIL OYNAMAK İSTERSİN?", ["tab_heroes"] = "KAHRAMANLAR", ["select_hero"] = "SEÇ",
            ["news_tag"] = "YENİ", ["news_title"] = "Bozkır savaşa katıldı", ["news_body"] = "Artık siper melez ve huş korulukları, yağmalanmış yurtlar ve devrik kervanlar. Sırtlardaki yüksek yeri tut.",
            ["play_hint"] = "ENTER", ["hide_hint"] = "H  arayüzü gizle", ["show_hint"] = "H  arayüzü göster", ["game_mode"] = "OYUN MODU",
            ["admin_btn"] = "ADMİN / TEST (F9)", ["admin_title"] = "ADMİN / TEST MENÜSÜ", ["admin_god"] = "Ölümsüzlük", ["admin_cd"] = "Bekleme süresi yok", ["admin_ult"] = "Tam nihai güç",
            ["admin_perf"] = "Performans katmanı", ["admin_speed"] = "Oyun hızı", ["admin_map"] = "Harita / mod", ["admin_allies"] = "Dost bot", ["admin_foes"] = "Düşman bot",
            ["admin_kill"] = "TÜM DÜŞMANLARI ÖLDÜR", ["admin_restart"] = "MAÇI YENİDEN BAŞLAT",
        };

        public static void Load()
        {
            string env = Environment.GetEnvironmentVariable("OTUKEN_LANG");
            if (env == "tr" || env == "en") { Lang = env; return; }
            string saved = PlayerPrefs.GetString("otuken.lang", "tr");
            Lang = (saved == "en") ? "en" : "tr";
        }

        public static void SetLang(string l)
        {
            if (l != "tr" && l != "en") return;
            Lang = l;
            PlayerPrefs.SetString("otuken.lang", l);
            PlayerPrefs.Save();
        }

        public static void Toggle() => SetLang(Lang == "tr" ? "en" : "tr");

        public static string T(string key)
        {
            var table = Lang == "tr" ? Tr : En;
            if (table.TryGetValue(key, out var val)) return val;
            if (En.TryGetValue(key, out var fb)) return fb;
            return key;
        }

        public static string Tf(string key, params object[] args)
        {
            try { return string.Format(T(key), args); }
            catch { return T(key); }
        }

        public static string Pct(int n) => Lang == "tr" ? "%" + n : n + "%";

        public static string Upper(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            if (Lang == "tr") s = s.Replace("i", "İ").Replace("ı", "I");
            return s.ToUpperInvariant();
        }
    }
}
