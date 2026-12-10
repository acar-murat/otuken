class_name BotState
extends RefCounted
## Per-bot memory for Brain.

var think := 0.0
var seen := 0.0
var strafe := 1.0
var strafe_t := 1.0
var off_t := 0.0
var off := Vector2.ZERO
var chk := 0.5
var last := Vector2.ZERO
var un_t := 0.0
var un_a := 0.0
var jit := 0.0
var tgt: Unit
var ward: Unit
var path := PackedVector3Array()
var path_i := 0
var path_goal := Vector2(INF, INF)
var path_t := 0.0
var path_nav_version := -1
var abil := {}          ## ability choices from the last think, reused between thinks
