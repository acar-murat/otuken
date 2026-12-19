# Otuken.Net

LAN play (SPEC 11) and proximity voice (SPEC 12). Implements `INetBridge`, `ILobbyService` (`NetService`),
`IVoiceChat` (`VoiceChat`) and an `OfflineNetBridge` for local matches. References Core, Unity Transport and
Collections only.

## Decision: raw Unity Transport, not Netcode for GameObjects

The simulation is a plain C# `MatchSim` on the host; clients only apply state through `IReplicaTarget`. NGO's
NetworkObjects, NetworkVariables and RPCs would add a second object model on top of that without giving
prediction (SPEC 18.3.4). So Net sends its own compact messages over `com.unity.transport` 2.x
(`NetworkDriver`, three pipelines) behind the `INetTransport` seam. The NGO reference was removed from the
asmdef; the package can stay in the manifest or go.

## Layout

- `Protocol/` (pure C#, EditMode-tested): `NetConst` (ports 27615/27616, protocol 200, 10 players, 15 Hz),
  `ByteWriter/ByteReader`, `Quant` (16-bit positions, 16-bit yaw, 8-bit remote pitch, centi-second timers),
  `SnapshotCodec` (per-unit change mask against the client's last acknowledged frame, history of 32),
  `CommandOutbox/Inbox` (presses resent with sequence numbers until acked, merged exactly once on the host),
  `Beacon` + `MiniJson` + `RoomBrowser` (engine-tagged JSON beacon; other engines/protocols listed but
  `Compatible = false`; other platforms hidden; 3.5 s timeout), `Admission` (refusal order of SPEC 11.3.2;
  password as HMAC-SHA-256 challenge-response with a per-room salt and per-connection nonce), `TeamAssign`,
  `RosterBuilder` (SPEC 11.4.1), `Lobby`, `Messages`.
- `Session/`: `HostSession` and `ClientSession` (pure C#, tested end to end over `LoopbackTransport`).
- `Transport/`: `INetTransport`, `UtpTransport` (Unity Transport), `LoopbackTransport` (in memory, lossy on demand).
- `Lan/LanBeacon`: `UdpClient` broadcaster and non-blocking listener.
- `Voice/`: `IVoiceCodec` with `AdpcmCodec` (default, 4-bit IMA, 163 bytes per 20 ms) and `MuLawCodec`
  (Godot's), `VoiceRouting` (30 m = relay range = audible range), `VoiceGate` (SPEC 12.6), `VoiceResampler`,
  `VoiceJitterBuffer`, `TalkerState`, `VoiceChat` (mic, PTT/open mic, mute, relay), `VoiceEmitter` (playback).
- `NetService`: the MonoBehaviour App registers; forwards host `IMatchEvents` (FX, sounds, craters, kills, hits,
  match end) as one reliable batch per snapshot; hits go only to the shooter's and victim's devices.

## Traffic

| Message | Channel | When |
|---|---|---|
| Command | unreliable sequenced | every client tick (60 Hz) |
| Snapshot (units, objective bytes, projectiles, summons) | unreliable sequenced | 15 Hz |
| Stats | reliable | every 8th snapshot and at match end |
| Events batch | reliable | with each snapshot (earlier if over 1 kB) |
| Lobby (whole) | reliable | after every change |
| Voice | unreliable, own pipeline | 20 ms frames while talking |

Join in progress: a newcomer takes a bot seat (own team first), receives the start message, the dig list and
full snapshots until it acks one; the host raises `INetBridge.SeatJoined`. A peer leaving mid-match raises
`SeatLeft` (seat becomes a `Difficulty.Replacement` bot) and the `net.player_left` announcement.

## Open items

- **Opus (TODO):** SPEC 12.5 wants Opus 16-24 kbit/s with FEC. No Opus library is vendored yet; add an
  `OpusVoiceCodec : IVoiceCodec` (Concentus or a native binding) with wire id 3 and make it the default.
- Noise-suppression band filters (SPEC 12.6 high/low-pass) and platform echo cancellation are not applied yet;
  the gate is.
- Gameplay: implement `IEntityReplicaSource/Target` (projectiles, wolves, shades) and handle `SeatJoined`.
- App: register `NetService` (or `OfflineNetBridge`), wait for `NetService.ReadyToSimulate` before stepping the
  host sim, call `ReturnToLobby()` after a match. UI shows "Room of {RoomName}".
- Loc keys: `net.refused.protocol|platform|password|in_progress|full|team_full`, `net.connect_failed`,
  `net.host_left`, `net.player_left`, `net.bind_failed`.
- No DTLS: the password never travels, but lobby traffic is not encrypted.
- Lag compensation (SPEC 11.5.4) belongs to Gameplay's hit checks.
