class_name Net
extends Node
## Player matches over ENet. One player hosts: their game runs the match (bots fill empty seats)
## and sends its state to everyone; the others send their input and show what the host sends.
## Rooms on the local network announce themselves by UDP broadcast; any room can also be joined
## by address (an internet server, or a host with an open port).
## Phones play with phones and computers with computers: a room only lists and admits players of
## its own platform, so touch players never face mouse aim.
## A room may have a password; its beacon only says that it is locked, never the password.
## Players carry a random id (Settings.my_id) so friends and groups know each other again.
## Groups sit on the same team and always hear each other; voice chat otherwise carries only
## as far as VOICE_RANGE in a match (proximity), and to the whole room in the lobby. The host
## relays every voice packet, so players never learn each other's addresses.

signal lobby_changed
signal rooms_changed
signal left(reason: String)          ## the connection ended: back to the menu
signal start(roster: Array, map_key: String, difficulty: int)
signal snapshot(data: Dictionary)
signal event(kind: String, args: Array)
signal hit(target: int, amount: float, headshot: bool, killed: bool)
signal notice(kind: String, from_id: int, from_name: String)   ## "group" or "friend" request
signal voice_in(from_id: int, data: PackedByteArray)

const PORT := 27615
const DISCOVERY_PORT := 27616
const MAX_PLAYERS := 10
const SNAP_RATE := 15.0
const PROTOCOL := 4
const VOICE_RANGE := 30.0             ## metres a voice carries in a match

enum Role { NONE, HOST, CLIENT }

var role := Role.NONE
var room_name := ""
var my_name := ""
## peer id -> { name, hero, team, ready, loaded, uid, group }   (group: a group tag, "" = none)
var players := {}
var map_key := "otuken"
var difficulty := 1
var in_match := false
var rooms := {}                      ## ip -> { name, map, n, seen }
var inputs := {}                     ## host: peer id -> last input dictionary
var password := ""                   ## host: the room's password ("" = open)
var locked := false                  ## the room has a password (everyone in it knows)
## Host, in a match: which peers hear a voice packet from this peer. Unset = everyone.
var voice_targets: Callable
var _join_pass := ""

var _peer: ENetMultiplayerPeer
var _udp_out: PacketPeerUDP
var _udp_in: PacketPeerUDP
var _beacon_t := 0.0


func _ready() -> void:
	multiplayer.peer_connected.connect(_on_peer_connected)
	multiplayer.peer_disconnected.connect(_on_peer_disconnected)
	multiplayer.connected_to_server.connect(_on_connected)
	multiplayer.connection_failed.connect(func() -> void: _close(Loc.t("net_failed")))
	multiplayer.server_disconnected.connect(func() -> void: _close(Loc.t("net_host_left")))


func active() -> bool:
	return role != Role.NONE


func is_host() -> bool:
	return role == Role.HOST


## "mobile" on phones and tablets, "pc" elsewhere. OTUKEN_PLATFORM overrides it for testing.
static func platform() -> String:
	var forced := OS.get_environment("OTUKEN_PLATFORM")
	if forced == "mobile" or forced == "pc":
		return forced
	return "mobile" if OS.has_feature("mobile") else "pc"


func my_id() -> int:
	return multiplayer.get_unique_id() if active() else 1


# ------------------------------------------------------------------------------ rooms

func host(hero_key: String, pwd := "", map := "") -> Error:
	leave()
	_peer = ENetMultiplayerPeer.new()
	var err := _peer.create_server(PORT, MAX_PLAYERS - 1)
	if err != OK:
		Log.e("net", "could not open a room on port %d: %s" % [PORT, error_string(err)])
		return err
	multiplayer.multiplayer_peer = _peer
	role = Role.HOST
	room_name = Loc.t("net_room_of") % my_name
	map_key = map if map != "" else Maps.current
	password = pwd.strip_edges()
	locked = password != ""
	players = { 1: { name = my_name, hero = hero_key, team = 0, ready = true, loaded = false, uid = Settings.my_id(), group = _my_group_tag() } }
	_udp_out = PacketPeerUDP.new()
	_udp_out.set_broadcast_enabled(true)
	_udp_out.set_dest_address("255.255.255.255", DISCOVERY_PORT)
	lobby_changed.emit()
	Log.i("net", "hosting a room on port %d (%s, %s)" % [PORT, platform(), "locked" if locked else "open"])
	return OK


func join(address: String, pwd := "") -> Error:
	leave()
	_join_pass = pwd.strip_edges()
	_peer = ENetMultiplayerPeer.new()
	var err := _peer.create_client(address.strip_edges(), PORT)
	if err != OK:
		Log.e("net", "could not connect to %s: %s" % [address.strip_edges(), error_string(err)])
		return err
	Log.i("net", "joining %s:%d" % [address.strip_edges(), PORT])
	multiplayer.multiplayer_peer = _peer
	role = Role.CLIENT
	players = {}
	return OK


func leave() -> void:
	if _peer != null:
		_peer.close()
	multiplayer.multiplayer_peer = OfflineMultiplayerPeer.new()
	_peer = null
	_udp_out = null
	role = Role.NONE
	players = {}
	password = ""
	locked = false
	in_match = false
	inputs.clear()


func _close(reason: String) -> void:
	var was := active()
	if was:
		Log.w("net", "left the room: %s" % reason)
	leave()
	if was:
		left.emit(reason)


## Listen for rooms on the local network (the room list in the lobby).
func browse(on: bool) -> void:
	if on and _udp_in == null:
		_udp_in = PacketPeerUDP.new()
		if _udp_in.bind(DISCOVERY_PORT) != OK:
			_udp_in = null
	elif not on and _udp_in != null:
		_udp_in.close()
		_udp_in = null
		rooms.clear()


func _process(dt: float) -> void:
	if _udp_out != null and not in_match:
		_beacon_t -= dt
		if _beacon_t <= 0.0:
			_beacon_t = 1.0
			var info := { game = "otuken", v = PROTOCOL, name = room_name, map = map_key, n = players.size(), pf = platform(), lock = locked, ids = _uids() }
			_udp_out.put_packet(JSON.stringify(info).to_utf8_buffer())
	if _udp_in != null:
		var changed := false
		while _udp_in.get_available_packet_count() > 0:
			var pkt := _udp_in.get_packet()
			var ip := _udp_in.get_packet_ip()
			var d: Variant = JSON.parse_string(pkt.get_string_from_utf8())
			if d is Dictionary and d.get("game") == "otuken" and int(d.get("v", 0)) == PROTOCOL and d.get("pf") == platform():
				d.seen = Time.get_ticks_msec()
				rooms[ip] = d
				changed = true
		for ip in rooms.keys():
			if Time.get_ticks_msec() - int(rooms[ip].seen) > 3500:
				rooms.erase(ip)
				changed = true
		if changed:
			rooms_changed.emit()


# ------------------------------------------------------------------------------ lobby

func _on_connected() -> void:
	Log.i("net", "connected to the host, introducing ourselves (protocol %d)" % PROTOCOL)
	_hello.rpc_id(1, my_name, String(Settings.last_hero), PROTOCOL, platform(), Settings.my_id(), _join_pass, _my_group_tag())


func _on_peer_connected(_id: int) -> void:
	pass   # the client introduces itself with _hello


func _on_peer_disconnected(id: int) -> void:
	if not is_host():
		return
	Log.i("net", "player %d (%s) disconnected" % [id, players.get(id, {}).get("name", "?")])
	players.erase(id)
	inputs.erase(id)
	event.emit("left", [id])
	_broadcast_lobby()


@rpc("any_peer", "reliable")
func _hello(player_name: String, hero_key: String, protocol: int, pf: String, uid: String, pwd: String, group: String) -> void:
	if not is_host():
		return
	var id := multiplayer.get_remote_sender_id()
	var why := ""
	if protocol != PROTOCOL:
		why = "net_old_version"
	elif pf != platform():
		why = "net_wrong_pf_" + platform()
	elif password != "" and pwd == "":
		why = "net_need_pass"
	elif password != "" and pwd != password:
		why = "net_bad_pass"
	elif in_match:
		why = "net_in_match"
	elif players.size() >= MAX_PLAYERS:
		why = "net_full"
	if why != "":
		Log.i("net", "turned away player %d (%s): %s" % [id, player_name.left(16), why])
		_refused.rpc_id(id, why)
		_peer.get_peer(id).peer_disconnect_later()   # after the refusal has been delivered
		return
	var counts := [0, 0]
	var team := -1
	group = group.left(32)
	for p in players.values():
		counts[p.team] += 1
		if group != "" and p.get("group", "") == group:
			team = p.team   # back with your group
	if team < 0 or counts[team] >= Match.TEAM_SIZE:
		team = 0 if counts[0] <= counts[1] else 1
	players[id] = { name = player_name.left(16), hero = hero_key, team = team, ready = false, loaded = false, uid = uid.left(32), group = group }
	Log.i("net", "player %d (%s) joined team %d, %d in the room" % [id, player_name.left(16), team, players.size()])
	_broadcast_lobby()


## The host turned this player away; the reason is a Loc key.
@rpc("authority", "reliable")
func _refused(why: String) -> void:
	_close(Loc.t(why))


## A player changes their hero, team or ready state.
func set_me(hero_key: String, team: int, ready: bool) -> void:
	if is_host():
		_apply_me(1, hero_key, team, ready)
	elif active():
		_set_me.rpc_id(1, hero_key, team, ready)


@rpc("any_peer", "reliable")
func _set_me(hero_key: String, team: int, ready: bool) -> void:
	if is_host():
		_apply_me(multiplayer.get_remote_sender_id(), hero_key, team, ready)


func _apply_me(id: int, hero_key: String, team: int, ready: bool) -> void:
	if not players.has(id):
		return
	var n := 0
	for p in players.values():
		n += 1 if p.team == team else 0
	var group: String = players[id].get("group", "")
	var movers := [id]
	if group != "":   # a group changes sides together
		movers = players.keys().filter(func(k: int) -> bool: return players[k].get("group", "") == group)
	if team != players[id].team and n + movers.size() > Match.TEAM_SIZE:
		team = players[id].team   # that side is full
	elif team != players[id].team:
		for k in movers:
			players[k].team = clampi(team, 0, 1)
	players[id].hero = hero_key
	players[id].team = clampi(team, 0, 1)
	players[id].ready = ready
	_broadcast_lobby()


## A player's microphone state, shown as the mic icon over their head: "off", "ptt" or "open".
func set_mic(mode: String) -> void:
	if is_host():
		_apply_mic(1, mode)
	elif active():
		_set_mic.rpc_id(1, mode)


@rpc("any_peer", "reliable")
func _set_mic(mode: String) -> void:
	if is_host():
		_apply_mic(multiplayer.get_remote_sender_id(), mode)


func _apply_mic(id: int, mode: String) -> void:
	if players.has(id) and players[id].get("mic", "") != mode and mode in ["off", "ptt", "open"]:
		players[id].mic = mode
		_broadcast_lobby()


func set_room(new_map: String, diff: int) -> void:
	if is_host():
		map_key = new_map
		difficulty = diff
		_broadcast_lobby()


func _broadcast_lobby() -> void:
	_lobby.rpc(players, map_key, difficulty, room_name, locked)
	_remember_group()
	lobby_changed.emit()


@rpc("authority", "reliable")
func _lobby(p: Dictionary, m: String, d: int, n: String, lk: bool) -> void:
	players = p
	map_key = m
	difficulty = d
	room_name = n
	locked = lk
	_remember_group()
	lobby_changed.emit()


func all_ready() -> bool:
	for p in players.values():
		if not p.ready:
			return false
	return true


# ------------------------------------------------------------------------------ match

## Host: everyone into the match. The roster lists all ten seats in order: humans and bots.
func start_match() -> void:
	if not is_host():
		return
	var roster := []
	for t in 2:
		var used: Array = []
		for id in players:
			var p: Dictionary = players[id]
			if p.team == t:
				var key: String = p.hero
				if key in used:   # within a team every hero is different
					for h in GameData.HEROES:
						if not h.key in used:
							key = h.key
							break
				used.append(key)
				roster.append({ peer = id, hero = key, team = t, name = p.name })
		var free := []
		for h in GameData.HEROES:
			if not h.key in used:
				free.append(h.key)
		free.shuffle()
		while roster.filter(func(r: Dictionary) -> bool: return r.team == t).size() < Match.TEAM_SIZE:
			var key: String = free.pop_back() if not free.is_empty() else GameData.HEROES[randi() % GameData.HEROES.size()].key
			roster.append({ peer = 0, hero = key, team = t, name = "" })
	for p in players.values():
		p.loaded = false
	_start.rpc(roster, map_key, difficulty)


@rpc("authority", "call_local", "reliable")
func _start(roster: Array, m: String, d: int) -> void:
	in_match = true
	Log.i("net", "match starts on %s, difficulty %d, %d seats" % [m, d, roster.size()])
	start.emit(roster, m, d)


## Every peer: the field has loaded. The host starts the clock when all have.
func report_loaded() -> void:
	if is_host():
		players[1].loaded = true
	else:
		_loaded.rpc_id(1)


@rpc("any_peer", "reliable")
func _loaded() -> void:
	var id := multiplayer.get_remote_sender_id()
	if players.has(id):
		players[id].loaded = true


func everyone_loaded() -> bool:
	for p in players.values():
		if not p.loaded:
			return false
	return true


## Client: this frame's input to the host.
func send_input(cmd: Dictionary) -> void:
	_cmd.rpc_id(1, cmd)


@rpc("any_peer", "unreliable_ordered")
func _cmd(cmd: Dictionary) -> void:
	if is_host():
		inputs[multiplayer.get_remote_sender_id()] = cmd


func send_snapshot(data: Dictionary) -> void:
	_snap.rpc(data)


@rpc("authority", "unreliable_ordered")
func _snap(data: Dictionary) -> void:
	snapshot.emit(data)


func send_event(kind: String, args: Array) -> void:
	_event.rpc(kind, args)


@rpc("authority", "reliable")
func _event(kind: String, args: Array) -> void:
	event.emit(kind, args)


func send_hit(peer: int, target: int, amount: float, headshot: bool, killed: bool) -> void:
	_hit.rpc_id(peer, target, amount, headshot, killed)


@rpc("authority", "unreliable")
func _hit(target: int, amount: float, headshot: bool, killed: bool) -> void:
	hit.emit(target, amount, headshot, killed)


## Host or client: the match is over, back to the room.
func end_match() -> void:
	in_match = false
	Log.i("net", "match over, back to the room")
	for p in players.values():
		p.ready = false
		p.loaded = false
	if is_host():
		players[1].ready = true
		_broadcast_lobby()


# ------------------------------------------------------------------------------ friends and groups

func _uids() -> Array:
	var out := []
	for p in players.values():
		out.append(String(p.get("uid", "")))
	return out


## The group tag this device brings into a room: its leader's id, kept from the last room.
func _my_group_tag() -> String:
	return Settings.group_leader


func _remember_group() -> void:
	var me: Dictionary = players.get(my_id(), {})
	var g := String(me.get("group", ""))
	if g != Settings.group_leader:
		Settings.group_leader = g
		Settings.save()


## Peers in the same group as `id` (not counting `id`).
func group_mates(id: int) -> Array:
	var g := String(players.get(id, {}).get("group", ""))
	if g == "":
		return []
	return players.keys().filter(func(k: int) -> bool: return k != id and players[k].get("group", "") == g)


## Ask another player in this room to join your group, or to be friends.
func request(kind: String, to_id: int) -> void:
	if kind == "friend":
		add_friend(to_id)
	if is_host():
		_deliver(1, to_id, kind)
	elif active():
		_request.rpc_id(1, to_id, kind)


@rpc("any_peer", "reliable")
func _request(to_id: int, kind: String) -> void:
	if is_host() and kind in ["group", "friend"]:
		_deliver(multiplayer.get_remote_sender_id(), to_id, kind)


func _deliver(from_id: int, to_id: int, kind: String) -> void:
	if not players.has(from_id) or not players.has(to_id) or from_id == to_id:
		return
	var nm := String(players[from_id].name)
	if to_id == 1:
		notice.emit(kind, from_id, nm)
	else:
		_notice.rpc_id(to_id, kind, from_id, nm)


@rpc("authority", "reliable")
func _notice(kind: String, from_id: int, from_name: String) -> void:
	notice.emit(kind, from_id, from_name)


## Yes to a group request from `from_id`: join their group (and their team if there is room).
func accept_group(from_id: int) -> void:
	if is_host():
		_join_group(1, from_id)
	elif active():
		_accept_group.rpc_id(1, from_id)


@rpc("any_peer", "reliable")
func _accept_group(from_id: int) -> void:
	if is_host():
		_join_group(multiplayer.get_remote_sender_id(), from_id)


func _join_group(id: int, leader: int) -> void:
	if not players.has(id) or not players.has(leader) or id == leader:
		return
	var tag := String(players[leader].get("group", ""))
	if tag == "":
		tag = String(players[leader].get("uid", ""))
		players[leader].group = tag
	players[id].group = tag
	var t: int = players[leader].team
	var n := 0
	for p in players.values():
		n += 1 if p.team == t else 0
	if players[id].team != t and n < Match.TEAM_SIZE:
		players[id].team = t
	_broadcast_lobby()


func leave_group() -> void:
	Settings.group_leader = ""
	Settings.save()
	if is_host():
		_leave_group(1)
	elif active():
		_leave_group_rpc.rpc_id(1)


@rpc("any_peer", "reliable")
func _leave_group_rpc() -> void:
	if is_host():
		_leave_group(multiplayer.get_remote_sender_id())


func _leave_group(id: int) -> void:
	if not players.has(id):
		return
	var g := String(players[id].get("group", ""))
	players[id].group = ""
	var rest := players.keys().filter(func(k: int) -> bool: return g != "" and players[k].get("group", "") == g)
	if rest.size() == 1:   # a group of one is no group
		players[rest[0]].group = ""
	_broadcast_lobby()


## Friends are kept on this device by player id.
func add_friend(id: int) -> void:
	var p: Dictionary = players.get(id, {})
	var uid := String(p.get("uid", ""))
	if uid != "" and uid != Settings.my_id():
		Settings.friends[uid] = String(p.name)
		Settings.save()


static func is_friend(uid: String) -> bool:
	return Settings.friends.has(uid)


static func remove_friend(uid: String) -> void:
	Settings.friends.erase(uid)
	Settings.save()


## Rooms on the local network that a friend (or your group) is in: ip -> room.
func room_with(uid: String) -> String:
	for ip in rooms:
		if uid in rooms[ip].get("ids", []):
			return String(ip)
	return ""


# ------------------------------------------------------------------------------ voice

## Your voice, a short packet of coded sound, to whoever should hear it (the host decides).
func send_voice(data: PackedByteArray) -> void:
	if is_host():
		_route_voice(1, data)
	elif active():
		_voice_up.rpc_id(1, data)


@rpc("any_peer", "unreliable_ordered", "call_remote", 2)
func _voice_up(data: PackedByteArray) -> void:
	if is_host():
		_route_voice(multiplayer.get_remote_sender_id(), data)


func _route_voice(from_id: int, data: PackedByteArray) -> void:
	if data.size() > 4096 or not players.has(from_id):
		return
	var targets: Array = voice_targets.call(from_id) if voice_targets.is_valid() and in_match else players.keys()
	for t: int in targets:
		if t == from_id:
			continue
		if t == 1:
			voice_in.emit(from_id, data)
		else:
			_voice_down.rpc_id(t, from_id, data)


@rpc("authority", "unreliable_ordered", "call_remote", 2)
func _voice_down(from_id: int, data: PackedByteArray) -> void:
	voice_in.emit(from_id, data)
