class_name Log
extends RefCounted
## The game's log, for finding out what went wrong on a player's phone or PC.
##
## Every line goes to a file in user://logs/ (one file per run, the last KEEP runs kept) and to
## the console. A Logger registered with the engine also catches every print, engine error and
## script error, with the script backtrace, so crashes and errors from anywhere end up in the file.
##
##   Log.d("net", "snapshot %d bytes" % n)   detail, written only at debug level
##   Log.i("match", "started on %s" % map)   what happened
##   Log.w("voice", "no microphone")         something is off but the game goes on
##   Log.e("net", "bad packet")              something failed
##
## Debug level is on in debug builds, or with OTUKEN_LOG=debug. Where the files are:
##   Windows: %APPDATA%/Godot/app_userdata/Ötüken/logs
##   Android: /data/data/com.otuken.arena/files/logs (adb shell run-as com.otuken.arena ls files/logs)
## The last lines also go with every feedback report (see GameScreen._send_feedback).

enum Level { DEBUG, INFO, WARN, ERROR }

const DIR := "user://logs"
const KEEP := 8                      ## log files kept, newest first
const TAIL := 300                    ## lines kept in memory for feedback reports
const MAX_BYTES := 8 * 1024 * 1024   ## past this only warnings and errors are written
const NAMES := ["DEBUG", "INFO", "WARN", "ERROR"]

static var level: int = Level.INFO
static var path := ""
static var _file: FileAccess
static var _mutex := Mutex.new()
static var _tail := PackedStringArray()
static var _sink: _Sink
static var _quiet_thread := -1       ## the thread writing a line itself: its own print is not caught twice
static var _last_flush := 0
static var _full := false


## Opens this run's log file and starts catching engine output. Call once, first thing.
static func start() -> void:
	if _file != null:
		return
	level = Level.DEBUG if OS.is_debug_build() or OS.get_environment("OTUKEN_LOG") == "debug" else Level.INFO
	DirAccess.make_dir_recursive_absolute(DIR)
	_prune()
	var stamp := Time.get_datetime_string_from_system().replace("-", "").replace(":", "").replace("T", "-")
	path = "%s/otuken-%s.log" % [DIR, stamp]
	_file = FileAccess.open(path, FileAccess.WRITE)
	_sink = _Sink.new()
	OS.add_logger(_sink)


## Who, what and where: written once at start, so every log says what it came from.
static func header(extra: Dictionary = {}) -> void:
	var vi := Engine.get_version_info()
	var lines := [
		"Ötüken %s  (Godot %s, %s build)" % [ProjectSettings.get_setting("application/config/version"), vi.string,
			"debug" if OS.is_debug_build() else "release"],
		"started %s, log level %s" % [Time.get_datetime_string_from_system(false, true), NAMES[level]],
		"system %s %s, device %s, %d CPU threads (%s)" % [OS.get_name(), OS.get_version(), OS.get_model_name(),
			OS.get_processor_count(), OS.get_processor_name()],
		"graphics %s / %s, %s %s" % [RenderingServer.get_video_adapter_vendor(), RenderingServer.get_video_adapter_name(),
			RenderingServer.get_current_rendering_driver_name(), RenderingServer.get_video_adapter_api_version()],
		"screen %s at %d dpi, window %s, memory %d MB" % [DisplayServer.screen_get_size(), DisplayServer.screen_get_dpi(),
			DisplayServer.window_get_size(), OS.get_memory_info().get("physical", 0) / 1048576],
		"locale %s, user data %s" % [OS.get_locale(), OS.get_user_data_dir()],
	]
	for k in extra:
		lines.append("%s %s" % [k, extra[k]])
	for l in lines:
		_write(Level.INFO, "boot", l)


static func d(cat: String, msg: String) -> void:
	if level <= Level.DEBUG:
		_write(Level.DEBUG, cat, msg)


static func i(cat: String, msg: String) -> void:
	_write(Level.INFO, cat, msg)


static func w(cat: String, msg: String) -> void:
	_write(Level.WARN, cat, msg)


static func e(cat: String, msg: String) -> void:
	_write(Level.ERROR, cat, msg)


## The last lines, for a feedback report.
static func tail(n := TAIL) -> String:
	_mutex.lock()
	var from := maxi(0, _tail.size() - n)
	var out := "\n".join(_tail.slice(from))
	_mutex.unlock()
	return out


static func flush() -> void:
	_mutex.lock()
	if _file != null:
		_file.flush()
	_mutex.unlock()


## The folder with the log files, as an OS path (Settings opens it on a PC).
static func folder() -> String:
	return ProjectSettings.globalize_path(DIR)


# ------------------------------------------------------------------------------ inside

static func _stamp() -> String:
	var now: float = Time.get_unix_time_from_system() + Time.get_time_zone_from_system().bias * 60.0   # local time
	var t := Time.get_time_dict_from_unix_time(int(now))
	return "%02d:%02d:%02d.%03d" % [t.hour, t.minute, t.second, int(fmod(now, 1.0) * 1000.0)]


static func _write(lv: int, cat: String, msg: String) -> void:
	var line := "%s %-5s %-8s %s" % [_stamp(), NAMES[lv], cat, msg]
	_mutex.lock()
	_store(lv, line)
	_quiet_thread = OS.get_thread_caller_id()
	_mutex.unlock()
	# The console keeps the old "[OTUKEN] ..." form that tests and adb logcat filters look for.
	if lv >= Level.WARN:
		printerr("[OTUKEN] %s: %s" % [cat, msg])
	else:
		print("[OTUKEN] %s" % msg if cat in ["game", "boot"] else "[OTUKEN] %s: %s" % [cat, msg])
	_mutex.lock()
	_quiet_thread = -1
	_mutex.unlock()


## Under the lock.
static func _store(lv: int, line: String) -> void:
	_tail.append(line)
	if _tail.size() > TAIL * 2:
		_tail = _tail.slice(_tail.size() - TAIL)
	if _file == null:
		return
	if _full and lv < Level.WARN:
		return
	_file.store_line(line)
	if not _full and _file.get_position() > MAX_BYTES:
		_full = true
		_file.store_line("%s INFO  log      the log is large: from here on only warnings and errors" % _stamp())
	var now := Time.get_ticks_msec()
	if lv >= Level.WARN or now - _last_flush > 1000:
		_file.flush()
		_last_flush = now


## Engine output: prints, errors and warnings from anywhere (any thread).
static func _from_engine(lv: int, text: String) -> void:
	_mutex.lock()
	if _quiet_thread == OS.get_thread_caller_id():
		_mutex.unlock()
		return   # our own line, already written
	for l in text.strip_edges(false, true).split("\n"):
		_store(lv, "%s %-5s %-8s %s" % [_stamp(), NAMES[lv], "engine", l])
	_mutex.unlock()


static func _prune() -> void:
	var files := Array(DirAccess.get_files_at(DIR)).filter(func(f: String) -> bool: return f.begins_with("otuken-") and f.ends_with(".log"))
	files.sort()
	while files.size() >= KEEP:
		DirAccess.remove_absolute("%s/%s" % [DIR, files.pop_front()])


class _Sink extends Logger:
	func _log_message(message: String, error: bool) -> void:
		Log._from_engine(Log.Level.ERROR if error else Log.Level.INFO, message)

	func _log_error(function: String, file: String, line: int, code: String, rationale: String, _editor_notify: bool,
			error_type: int, script_backtraces: Array[ScriptBacktrace]) -> void:
		var kind: String = ["ERROR", "WARNING", "SCRIPT ERROR", "SHADER ERROR"][clampi(error_type, 0, 3)]
		var msg := "%s: %s  (%s:%d in %s)" % [kind, rationale if rationale != "" else code, file, line, function]
		for bt in script_backtraces:
			if not bt.is_empty():
				msg += "\n" + bt.format(2, 4)
		Log._from_engine(Log.Level.WARN if error_type == 1 else Log.Level.ERROR, msg)
