class_name Net
extends Node
## Player matches over ENet. One player hosts: their game runs the match (bots fill empty seats)
## and sends its state to everyone; the others send their input and show what the host sends.
## Rooms on the local network announce themselves by UDP broadcast; any room can also be joined
## by address (an internet server, or a host with an open port).

signal lobby_changed
signal rooms_changed
signal left(reason: String)          ## the connection ended: back to the menu
signal start(roster: Array, map_key: String, difficulty: int)
signal snapshot(data: Dictionary)
signal event(kind: String, args: Array)
signal hit(target: int, amount: float, headshot: bool, killed: bool)

const PORT := 27615
const DISCOVERY_PORT := 27616
const MAX_PLAYERS := 10
const SNAP_RATE := 15.0
const PROTOCOL := 1

enum Role { NONE, HOST, CLIENT }

var role := Role.NONE
var room_name := ""
var my_name := ""
## peer id -> { name, hero, team, ready, loaded }
var players := {}
var map_key := "otuken"
var difficulty := 1
var in_match := false
var rooms := {}                      ## ip -> { name, map, n, seen }
var inputs := {}                     ## host: peer id -> last input dictionary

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


func my_id() -> int:
	return multiplayer.get_unique_id() if active() else 1


# ------------------------------------------------------------------------------ rooms

func host(hero_key: String) -> Error:
	leave()
	_peer = ENetMultiplayerPeer.new()
	var err := _peer.create_server(PORT, MAX_PLAYERS - 1)
	if err != OK:
		return err
	multiplayer.multiplayer_peer = _peer
	role = Role.HOST
	room_name = Loc.t("net_room_of") % my_name
	map_key = Maps.current
	players = { 1: { name = my_name, hero = hero_key, team = 0, ready = true, loaded = false } }
	_udp_out = PacketPeerUDP.new()
	_udp_out.set_broadcast_enabled(true)
	_udp_out.set_dest_address("255.255.255.255", DISCOVERY_PORT)
	lobby_changed.emit()
	return OK


func join(address: String) -> Error:
	leave()
	_peer = ENetMultiplayerPeer.new()
	var err := _peer.create_client(address.strip_edges(), PORT)
	if err != OK:
		return err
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
	in_match = false
	inputs.clear()


func _close(reason: String) -> void:
	var was := active()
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
			var info := { game = "otuken", v = PROTOCOL, name = room_name, map = map_key, n = players.size() }
			_udp_out.put_packet(JSON.stringify(info).to_utf8_buffer())
	if _udp_in != null:
		var changed := false
		while _udp_in.get_available_packet_count() > 0:
			var pkt := _udp_in.get_packet()
			var ip := _udp_in.get_packet_ip()
			var d: Variant = JSON.parse_string(pkt.get_string_from_utf8())
			if d is Dictionary and d.get("game") == "otuken" and int(d.get("v", 0)) == PROTOCOL:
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
	_hello.rpc_id(1, my_name, String(Settings.last_hero), PROTOCOL)


func _on_peer_connected(_id: int) -> void:
	pass   # the client introduces itself with _hello


func _on_peer_disconnected(id: int) -> void:
	if not is_host():
		return
	players.erase(id)
	inputs.erase(id)
	event.emit("left", [id])
	_broadcast_lobby()


@rpc("any_peer", "reliable")
func _hello(player_name: String, hero_key: String, protocol: int) -> void:
	if not is_host():
		return
	var id := multiplayer.get_remote_sender_id()
	if protocol != PROTOCOL or in_match or players.size() >= MAX_PLAYERS:
		_peer.disconnect_peer(id)
		return
	var counts := [0, 0]
	for p in players.values():
		counts[p.team] += 1
	players[id] = { name = player_name.left(16), hero = hero_key, team = 0 if counts[0] <= counts[1] else 1, ready = false, loaded = false }
	_broadcast_lobby()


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
	if team != players[id].team and n >= Match.TEAM_SIZE:
		team = players[id].team   # that side is full
	players[id].hero = hero_key
	players[id].team = clampi(team, 0, 1)
	players[id].ready = ready
	_broadcast_lobby()


func set_room(new_map: String, diff: int) -> void:
	if is_host():
		map_key = new_map
		difficulty = diff
		_broadcast_lobby()


func _broadcast_lobby() -> void:
	_lobby.rpc(players, map_key, difficulty, room_name)
	lobby_changed.emit()


@rpc("authority", "reliable")
func _lobby(p: Dictionary, m: String, d: int, n: String) -> void:
	players = p
	map_key = m
	difficulty = d
	room_name = n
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
	for p in players.values():
		p.ready = false
		p.loaded = false
	if is_host():
		players[1].ready = true
		_broadcast_lobby()
