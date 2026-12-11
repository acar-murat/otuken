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
		_refresh()


func _save() -> void:
	var c := ConfigFile.new()
	c.set_value("session", "refresh", refresh)
	c.set_value("profile", "username", username)
	c.set_value("profile", "avatar", avatar)
	c.save(FILE)


## provider: "google" or "apple"
func sign_in(provider: String) -> void:
	if not Backend.configured():
		status = Loc.t("acc_no_backend")
		changed.emit()
		return
	_verifier = _random(64)
	var challenge := Marshalls.raw_to_base64(_verifier.sha256_buffer()).replace("+", "-").replace("/", "_").trim_suffix("=").trim_suffix("=")
	_server = TCPServer.new()
	if _server.listen(PORT, "127.0.0.1") != OK:
		status = Loc.t("acc_failed")
		changed.emit()
		return
	_wait_until = Time.get_ticks_msec() / 1000.0 + 300.0
	var redirect := "http://127.0.0.1:%d/cb" % PORT
	OS.shell_open("%s/auth/v1/authorize?provider=%s&redirect_to=%s&code_challenge=%s&code_challenge_method=s256" % [
		Backend.url, provider, redirect.uri_encode(), challenge])
	status = Loc.t("acc_browser")
	changed.emit()


func sign_out() -> void:
	access = ""
	refresh = ""
	user_id = ""
	email = ""
	role = "player"
	_save()
	changed.emit()


func _process(_dt: float) -> void:
	if _server == null:
		return
	if Time.get_ticks_msec() / 1000.0 > _wait_until:
		_server.stop()
		_server = null
		status = ""
		changed.emit()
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
	var code := ""
	var q := line.find("code=")
	if q >= 0:
		code = line.substr(q + 5).split("&")[0].split(" ")[0]
	var page := "<html><body style='font-family:sans-serif;background:#0d1f22;color:#eee;text-align:center;padding-top:20vh'><h1>ÖTÜKEN</h1><p>%s</p></body></html>" % Loc.t("acc_back_to_game")
	var body := page.to_utf8_buffer()
	peer.put_data(("HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: %d\r\nConnection: close\r\n\r\n" % body.size()).to_utf8_buffer())
	peer.put_data(body)
	peer.disconnect_from_host()
	if code == "":
		return
	_server.stop()
	_server = null
	_token("pkce", {auth_code = code, code_verifier = _verifier})


func _refresh() -> void:
	_token("refresh_token", {refresh_token = refresh})


func _token(grant: String, body: Dictionary) -> void:
	var r := HTTPRequest.new()
	add_child(r)
	r.request_completed.connect(func(_res: int, code: int, _h: PackedStringArray, b: PackedByteArray) -> void:
		r.queue_free()
		var d = JSON.parse_string(b.get_string_from_utf8())
		if code != 200 or not d is Dictionary or not d.has("access_token"):
			status = Loc.t("acc_failed") if grant == "pkce" else ""
			if grant == "refresh_token":
				refresh = ""
				_save()
			changed.emit()
			return
		access = d.access_token
		refresh = d.get("refresh_token", refresh)
		user_id = d.get("user", {}).get("id", "")
		email = d.get("user", {}).get("email", "")
		status = ""
		_save()
		_load_profile()
		changed.emit())
	r.request(Backend.url + "/auth/v1/token?grant_type=" + grant, Backend.headers(), HTTPClient.METHOD_POST, JSON.stringify(body))


func _load_profile() -> void:
	var r := HTTPRequest.new()
	add_child(r)
	r.request_completed.connect(func(_res: int, code: int, _h: PackedStringArray, b: PackedByteArray) -> void:
		r.queue_free()
		var d = JSON.parse_string(b.get_string_from_utf8())
		if code == 200 and d is Array and d.size() > 0:
			username = d[0].get("username", username) if d[0].get("username") != null else username
			avatar = int(d[0].get("avatar", avatar))
			role = String(d[0].get("role", "player"))
			_save()
			changed.emit())
	r.request(Backend.rest("profiles") + "?id=eq." + user_id + "&select=username,avatar,role", Backend.headers(access))


## Saves a new username and avatar; the database checks the name (length, letters, unique).
func save_profile(new_name: String, new_avatar: int) -> void:
	username = new_name
	avatar = new_avatar
	_save()
	changed.emit()
	if access == "":
		return
	var r := HTTPRequest.new()
	add_child(r)
	r.request_completed.connect(func(_res: int, code: int, _h: PackedStringArray, _b: PackedByteArray) -> void:
		r.queue_free()
		status = "" if code < 300 else Loc.t("acc_name_taken")
		changed.emit())
	r.request(Backend.rest("profiles") + "?id=eq." + user_id, Backend.headers(access), HTTPClient.METHOD_PATCH,
		JSON.stringify({username = new_name, avatar = new_avatar}))


static func _random(n: int) -> String:
	const A := "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-._~"
	var c := Crypto.new()
	var bytes := c.generate_random_bytes(n)
	var s := ""
	for b in bytes:
		s += A[b % A.length()]
	return s
