class_name Backend
## The online backend (Supabase): accounts, profiles and feedback.
## Its address and public (anon) key come from res://backend.cfg:
##   [supabase]
##   url="https://<project>.supabase.co"
##   anon_key="<the project's anon public key>"
## The anon key is public by design; the database's row-level security rules decide what it may do
## (backend/supabase/schema.sql). With no backend.cfg, the game runs offline.

const CFG := "res://backend.cfg"
const REPO := "https://github.com/acar-murat/otuken"

static var _loaded := false
static var url := ""
static var anon_key := ""


static func _load() -> void:
	if _loaded:
		return
	_loaded = true
	var c := ConfigFile.new()
	if c.load(CFG) == OK:
		url = String(c.get_value("supabase", "url", "")).trim_suffix("/")
		anon_key = String(c.get_value("supabase", "anon_key", ""))


static func configured() -> bool:
	_load()
	return url != "" and anon_key != ""


## Headers for the REST API; with an access token the request acts as that signed-in user.
static func headers(token := "") -> PackedStringArray:
	_load()
	var h := PackedStringArray(["apikey: " + anon_key, "Content-Type: application/json", "Prefer: return=minimal"])
	if token != "":   # publishable keys are not JWTs: only a signed-in player's token goes in Authorization
		h.append("Authorization: Bearer " + token)
	return h


static func rest(table: String) -> String:
	_load()
	return url + "/rest/v1/" + table


## Without a backend: a new GitHub issue in the browser, filled in with the feedback.
static func feedback_issue_url(kind: String, rating: int, text: String, info: String) -> String:
	var first := text.split("\n")[0].left(60) if text != "" else "rating %d" % rating
	var title := "[%s] %s" % [kind, first]
	var body := "%s\n\nRating: %d/5\n\n---\n%s" % [text, rating, info]
	return "%s/issues/new?title=%s&body=%s" % [REPO, title.uri_encode(), body.left(1800).uri_encode()]
