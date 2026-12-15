class_name Accounts
extends Node
## Signing in with Google or Apple through Supabase Auth (OAuth with PKCE), and the player's profile
## (username, avatar, role) from the profiles table.
## Flow: the browser opens Supabase's authorize page; after the provider, Supabase redirects to
## http://127.0.0.1:53682/cb?code=..., which this node listens for; the code and our verifier are then
## exchanged for a session. The session (access + refresh token) is kept in user://account.cfg.
## Phones: the same loopback works while the game stays alive in the background; a deep link
## (otuken://auth) is the follow-up for iOS, which suspends apps quickly.

signal changed   ## signed in or out, or the profile changed

const PORT := 53682
const FILE := "user://account.cfg"
const ROLES := ["player", "developer", "maintainer", "admin"]

static var inst: Accounts

var access := ""
var refresh := ""
var user_id := ""
var email := ""
var username := ""
var avatar := 0
var role := "player"
var status := ""      ## last message for the UI ("" when idle)
var busy := false     ## a sign-in or session refresh is on its way
var new_player := false   ## signed in, but no name chosen yet: the sign-up page asks for one
var profile_ready := false   ## the profile has been read since signing in
var provider := ""    ## the provider the browser was opened for
var pending_email := ""   ## an email account waiting for its confirmation, or for a reset code
var notice := ""      ## a good-news line for the UI ("check your email")
var _pending_pw := ""     ## kept in memory only, to sign in once the email is confirmed

## Where the confirmation link in the email lands (must be in Supabase's redirect allow list).
const CONFIRMED_PAGE := "https://github.com/acar-murat/otuken/blob/godot/docs/EMAIL_CONFIRMED.md"

var _server: TCPServer
var _verifier := ""
var _wait_until := 0.0


static func token() -> String:
	return inst.access if inst != null else ""


static func signed_in() -> bool:
	return inst != null and inst.access != ""


static func has_role(at_least: String) -> bool:
	return inst != null and ROLES.find(inst.role) >= ROLES.find(at_least)


func _ready() -> void:
	inst = self
	var c := ConfigFile.new()
	if c.load(FILE) == OK:
		refresh = c.get_value("session", "refresh", "")
		username = c.get_value("profile", "username", "")
		avatar = c.get_value("profile", "avatar", 0)
	if refresh != "" and Backend.configured():
		busy = true
		_refresh()
	if OS.get_environment("OTUKEN_SIGNIN") != "":   # tests: start a sign-in at launch
		sign_in.call_deferred(OS.get_environment("OTUKEN_SIGNIN"))


func _save() -> void:
	var c := ConfigFile.new()
	c.set_value("session", "refresh", refresh)
	c.set_value("profile", "username", username)
	c.set_value("profile", "avatar", avatar)
	c.save(FILE)


## Valid for the database: 3 to 20 letters (Turkish ones too), digits or _.
static func valid_name(s: String) -> bool:
	var re := RegEx.create_from_string("^[A-Za-z0-9_ÇĞİÖŞÜçğıöşü]{3,20}$")
	return re.search(s) != null


## p: "google" or "apple". A second press starts over (the old listener is closed first).
func sign_in(p: String) -> void:
	if not Backend.configured():
		status = Loc.t("acc_no_backend")
		changed.emit()
		return
	provider = p
	_verifier = _random(64)
	var challenge := Marshalls.raw_to_base64(_verifier.sha256_buffer()).replace("+", "-").replace("/", "_").trim_suffix("=").trim_suffix("=")
	if _server != null:
		_server.stop()
		_server = null
	_wait_until = Time.get_ticks_msec() / 1000.0 + 300.0
	if OS.has_feature("mobile") or OS.get_environment("OTUKEN_RELAY") == "1":
		# Phones: the OS pauses the game while the browser is open, so nothing can listen on
		# 127.0.0.1. Google's answer goes to the auth-relay function instead, which keeps the code
		# under a one-time nonce; the game fetches it (take_code) once it is back in front. The code
		# alone is useless: the PKCE verifier never leaves the game.
		_relay = _random(32).replace(".", "a").replace("~", "b")
		_relay_next = 0.0
		var rd := "%s/functions/v1/auth-relay?n=%s" % [Backend.url, _relay]
		_open_authorize(p, rd, challenge)
		return
	_server = TCPServer.new()
	if _server.listen(PORT, "127.0.0.1") != OK:
		_server = null
		status = Loc.t("acc_failed")
		changed.emit()
		return
	_open_authorize(p, "http://127.0.0.1:%d/cb" % PORT, challenge)


func _open_authorize(p: String, redirect: String, challenge: String) -> void:
	var url := "%s/auth/v1/authorize?provider=%s&redirect_to=%s&code_challenge=%s&code_challenge_method=s256" % [
		Backend.url, p, redirect.uri_encode(), challenge]
	if OS.get_environment("OTUKEN_NO_BROWSER") == "1":   # tests: print the page instead of opening it
		print("[accounts] authorize ", url)
	else:
		OS.shell_open(url)
	status = Loc.t("acc_browser")
	changed.emit()


## Stops waiting for the browser.
func cancel() -> void:
	_relay = ""
	if _server != null:
		_server.stop()
		_server = null
	status = ""
	provider = ""
	changed.emit()


func sign_out() -> void:
	pending_email = ""
	_pending_pw = ""
	notice = ""
	status = ""
	new_player = false
	profile_ready = false
	access = ""
	refresh = ""
	user_id = ""
	email = ""
	role = "player"
	_save()
	changed.emit()


var _relay := ""          ## phones: the nonce Google's code is waiting under ("" when not waiting)
var _relay_next := 0.0
var _relay_busy := false


## Phones: asks the relay every 1.5 s whether the code has arrived.
func _poll_relay() -> void:
	var now := Time.get_ticks_msec() / 1000.0
	if now > _wait_until:
		cancel()
		return
	if _relay_busy or now < _relay_next:
		return
	_relay_next = now + 1.5
	_relay_busy = true
	var rq := HTTPRequest.new()
	add_child(rq)
	rq.request_completed.connect(func(_r: int, code: int, _h: PackedStringArray, body: PackedByteArray) -> void:
		rq.queue_free()
		_relay_busy = false
		if _relay == "" or code != 200:
			return
		var got = JSON.parse_string(body.get_string_from_utf8())
		if got is String and got != "":
			_relay = ""
			_token("pkce", {auth_code = got, code_verifier = _verifier}))
	rq.request(Backend.url + "/rest/v1/rpc/take_code", PackedStringArray(["apikey: " + Backend.anon_key, "Content-Type: application/json"]), HTTPClient.METHOD_POST, JSON.stringify({n = _relay}))


func _process(_dt: float) -> void:
	if _relay != "":
		_poll_relay()
	if _server == null:
		return
	if Time.get_ticks_msec() / 1000.0 > _wait_until:
		cancel()
		return
	if not _server.is_connection_available():
		return
	var peer := _server.take_connection()
	var t0 := Time.get_ticks_msec()
	while peer.get_available_bytes() == 0 and Time.get_ticks_msec() - t0 < 2000:
		peer.poll()
		OS.delay_msec(10)
	var req := peer.get_utf8_string(peer.get_available_bytes())
	var line := req.split("\r\n")[0]   # GET /cb?code=... HTTP/1.1
	var code := _param(line, "code")
	var err := _param(line, "error_description")
	if err == "":
		err = _param(line, "error")
	var msg := Loc.t("acc_back_to_game") if code != "" else (Loc.t("acc_failed") + ("<br><small>%s</small>" % err.xml_escape() if err != "" else ""))
	var page := "<html><head><meta name='viewport' content='width=device-width'></head><body style='font-family:sans-serif;background:#0b181a;color:#f0e6d1;text-align:center;padding-top:20vh'><h1 style='letter-spacing:.2em'>ÖTÜKEN</h1><p>%s</p></body></html>" % msg
	var body := page.to_utf8_buffer()
	peer.put_data(("HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: %d\r\nConnection: close\r\n\r\n" % body.size()).to_utf8_buffer())
	peer.put_data(body)
	peer.disconnect_from_host()
	if code == "" and err == "":
		return   # a browser's spare connection without our callback: keep listening
	_server.stop()
	_server = null
	if code == "":
		status = Loc.t("acc_failed") + " (" + err + ")"
		changed.emit()
		return
	busy = true
	status = ""
	changed.emit()
	_token("pkce", {auth_code = code, code_verifier = _verifier})


## A query value from "GET /cb?a=1&b=2 HTTP/1.1".
static func _param(line: String, key: String) -> String:
	var q := line.split(" ")[1] if line.split(" ").size() > 1 else ""
	q = q.substr(q.find("?") + 1) if q.contains("?") else ""
	for kv in q.split("&"):
		if kv.begins_with(key + "="):
			return kv.substr(key.length() + 1).replace("+", " ").uri_decode()
	return ""


## After a failed start-up refresh (no connection), try the kept session again.
func retry() -> void:
	if refresh != "":
		busy = true
		status = ""
		changed.emit()
		_refresh()


func _refresh() -> void:
	_token("refresh_token", {refresh_token = refresh})


func _token(grant: String, body: Dictionary) -> void:
	_auth("/token?grant_type=" + grant, body, func(code: int, d) -> void:
		status = Loc.t("acc_failed") if grant == "pkce" else ""
		if grant == "refresh_token" and code >= 400 and code < 500:   # a dead session; offline keeps it for later
			refresh = ""
			_save()
		elif grant == "refresh_token" and code == 0:
			status = Loc.t("acc_offline_now")
		elif grant == "password":
			_email_error(code, d))


## POSTs to Supabase Auth. A reply with a session signs in; anything else goes to failed(code, reply).
func _auth(path: String, body: Dictionary, failed: Callable, method := HTTPClient.METHOD_POST, token := "") -> void:
	busy = true
	status = ""
	notice = ""
	changed.emit()
	var r := HTTPRequest.new()
	add_child(r)
	r.request_completed.connect(func(_res: int, code: int, _h: PackedStringArray, b: PackedByteArray) -> void:
		r.queue_free()
		var d = JSON.parse_string(b.get_string_from_utf8())
		if code != 200 or not d is Dictionary or not d.has("access_token"):
			busy = false
			failed.call(code, d)
			changed.emit()
			return
		_got_session(d))
	r.request(Backend.url + "/auth/v1" + path, Backend.headers(token), method, JSON.stringify(body))


func _got_session(d: Dictionary) -> void:
	_pending_pw = ""
	pending_email = ""
	access = d.access_token
	refresh = d.get("refresh_token", refresh)
	user_id = d.get("user", {}).get("id", "")
	email = d.get("user", {}).get("email", "")
	status = ""
	_save()
	if _new_pw != "":
		var pw := _new_pw
		_new_pw = ""
		_set_password(pw)
	_load_profile()


func _set_password(pw: String) -> void:
	var r := HTTPRequest.new()
	add_child(r)
	r.request_completed.connect(func(_res: int, code: int, _h: PackedStringArray, b: PackedByteArray) -> void:
		r.queue_free()
		if code != 200:
			_email_error(code, JSON.parse_string(b.get_string_from_utf8()))
		else:
			notice = Loc.t("em_pw_changed")
		changed.emit())
	r.request(Backend.url + "/auth/v1/user", Backend.headers(access), HTTPClient.METHOD_PUT, JSON.stringify({password = pw}))


# ------------------------------------------------------------------ email and password
# Sign-up sends a confirmation email: a link (Supabase's default template) and, once the project
# has its own SMTP and the template carries {{ .Token }}, a 6-digit code typed into the game.

func email_sign_up(em: String, pw: String) -> void:
	em = em.strip_edges().to_lower()
	_auth("/signup?redirect_to=" + CONFIRMED_PAGE.uri_encode(), {email = em, password = pw}, func(code: int, d) -> void:
		if code == 200:   # no session: the email has to be confirmed first
			pending_email = em
			_pending_pw = pw
			notice = Loc.t("em_sent") % em
		else:
			_email_error(code, d))


func email_sign_in(em: String, pw: String) -> void:
	em = em.strip_edges().to_lower()
	pending_email = em
	_pending_pw = pw
	_token("password", {email = em, password = pw})


## After the player clicked the link in the email: sign in with what they typed at sign-up.
func confirmed_sign_in() -> void:
	email_sign_in(pending_email, _pending_pw)


## The 6-digit code from the email; kind "email" (sign-up) or "recovery" (forgot password).
func email_verify(code: String, kind := "email", new_pw := "") -> void:
	_new_pw = new_pw if kind == "recovery" else ""
	_auth("/verify", {type = kind, email = pending_email, token = code.strip_edges()}, func(c: int, d) -> void:
		_new_pw = ""
		_email_error(c, d))


var _new_pw := ""


func email_resend() -> void:
	_auth("/resend", {type = "signup", email = pending_email}, func(code: int, d) -> void:
		if code == 200:
			notice = Loc.t("em_sent") % pending_email
		else:
			_email_error(code, d))


func email_forgot(em: String) -> void:
	em = em.strip_edges().to_lower()
	_auth("/recover?redirect_to=" + CONFIRMED_PAGE.uri_encode(), {email = em}, func(code: int, d) -> void:
		if code == 200:
			pending_email = em
			notice = Loc.t("em_reset_sent") % em
		else:
			_email_error(code, d))


## Supabase's error codes, in the player's words.
func _email_error(code: int, d) -> void:
	var ec := ""
	var msg := ""
	if d is Dictionary:
		ec = String(d.get("error_code", ""))
		msg = String(d.get("msg", d.get("error_description", d.get("message", ""))))
	match ec:
		"email_not_confirmed": status = Loc.t("em_not_confirmed"); notice = ""
		"invalid_credentials": status = Loc.t("em_bad_login")
		"weak_password": status = Loc.t("em_weak")
		"email_address_invalid", "validation_failed": status = Loc.t("em_invalid")
		"user_already_exists", "email_exists": status = Loc.t("em_exists")
		"otp_expired": status = Loc.t("em_code_bad")
		"over_email_send_rate_limit", "over_request_rate_limit": status = Loc.t("em_slow")
		"same_password": status = Loc.t("em_same_pw")
		_:
			status = Loc.t("acc_offline_now") if code == 0 else Loc.t("acc_failed") + (" (" + msg + ")" if msg != "" else "")


func _load_profile() -> void:
	var r := HTTPRequest.new()
	add_child(r)
	r.request_completed.connect(func(_res: int, code: int, _h: PackedStringArray, b: PackedByteArray) -> void:
		r.queue_free()
		var d = JSON.parse_string(b.get_string_from_utf8())
		busy = false
		if code == 200 and d is Array and d.size() > 0:
			profile_ready = true
			new_player = d[0].get("username") == null
			if not new_player:
				username = String(d[0].username)
				Settings.player_name = username   # the account's name and avatar win over this device's
			avatar = int(d[0].get("avatar", avatar))
			Settings.avatar = avatar
			Settings.save()
			role = String(d[0].get("role", "player"))
			_save()
		else:
			status = Loc.t("acc_failed")
		changed.emit())
	r.request(Backend.rest("profiles") + "?id=eq." + user_id + "&select=username,avatar,role", Backend.headers(access))


## Saves the avatar to the account.
func save_avatar(a: int) -> void:
	avatar = a
	_save()
	if access != "":
		_patch({avatar = a}, func(_ok: bool, _msg: String) -> void: pass)


## Claims a username; done(ok) is called when the database answers. The database checks it too
## (length, letters, unique, once a week).
func claim_name(n: String, done: Callable = func(_ok: bool) -> void: pass) -> void:
	if not valid_name(n):
		status = Loc.t("acc_name_rule")
		changed.emit()
		done.call(false)
		return
	if access == "" or n == username and not new_player:
		done.call(true)
		return
	busy = true
	status = ""
	changed.emit()
	_patch({username = n, avatar = avatar}, func(ok: bool, msg: String) -> void:
		busy = false
		if ok:
			username = n
			new_player = false
			Settings.player_name = n
			Settings.save()
			_save()
			status = ""
		elif msg.contains("once a week"):
			status = Loc.t("acc_name_week")
		elif msg.contains("duplicate") or msg.contains("unique"):
			status = Loc.t("acc_name_taken")
		else:
			status = Loc.t("acc_name_rule") if msg.contains("check") else Loc.t("acc_failed")
		changed.emit()
		done.call(ok))


func _patch(fields: Dictionary, done: Callable) -> void:
	var r := HTTPRequest.new()
	add_child(r)
	r.request_completed.connect(func(_res: int, code: int, _h: PackedStringArray, b: PackedByteArray) -> void:
		r.queue_free()
		done.call(code >= 200 and code < 300, b.get_string_from_utf8()))
	r.request(Backend.rest("profiles") + "?id=eq." + user_id, Backend.headers(access), HTTPClient.METHOD_PATCH,
		JSON.stringify(fields))


static func _random(n: int) -> String:
	const A := "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-._~"
	var c := Crypto.new()
	var bytes := c.generate_random_bytes(n)
	var s := ""
	for b in bytes:
		s += A[b % A.length()]
	return s
