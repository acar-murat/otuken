"""Procedural animation for the game_engine skeleton (MPFB). Poses are written in armature space
(Z up, the hero faces -Y, their left is +X) and solved down the bone chain, so a pose can say
"point the forearm forward" without caring how the bone is rolled.

Each pose is {bone: spec}; spec is ("aim", direction) or ("rot", [(axis, degrees), ...]).
"aim" points the bone along a direction in armature space; "rot" turns it about armature axes, carried along
by its parent's pose.
"""
import math

import bpy
from mathutils import Quaternion, Vector

V = Vector
X, Y, Z = V((1, 0, 0)), V((0, 1, 0)), V((0, 0, 1))
FPS = 30
FINGERS = ("index", "middle", "ring", "pinky")


def bind_slot(rig):
    ad = rig.animation_data
    if ad and ad.action and hasattr(ad, "action_slot") and ad.action.slots and ad.action_slot is None:
        ad.action_slot = ad.action.slots[0]


def _rest(rig):
    rest, rdir = {}, {}
    for b in rig.data.bones:
        rest[b.name] = b.matrix_local.to_quaternion()
        rdir[b.name] = (b.tail_local - b.head_local).normalized()
    return rest, rdir


def solve(rig, pose, world=None):
    """Returns {bone: local rotation quaternion} for a pose. If world is a dict, it receives each bone's
    total rotation in armature space (rest -> posed)."""
    rest, rdir = _rest(rig)
    D, out = {}, {}

    def go(b):
        if b.name in D:
            return D[b.name]
        pd = go(b.parent) if b.parent else Quaternion()
        s = pose.get(b.name)
        if s is None:
            d = Quaternion()
        elif s[0] == "aim":
            t = pd.inverted() @ V(s[1]).normalized()
            d = rdir[b.name].rotation_difference(t)
            if len(s) > 2:  # twist about the new direction
                d = Quaternion(t, math.radians(s[2])) @ d
        else:
            d = Quaternion()
            for axis, deg in s[1]:
                d = Quaternion(V(axis).normalized(), math.radians(deg)) @ d
        D[b.name] = pd @ d
        r = rest[b.name]
        out[b.name] = r.inverted() @ d @ r
        return D[b.name]

    for b in rig.data.bones:
        go(b)
    if world is not None:
        world.update(D)
    return out


def held(rig, pose, bone, posed_dir):
    """The rest-pose direction that ends up along posed_dir when the pose is applied (to model weapons so
    they sit right in the hand at a key moment)."""
    D = {}
    solve(rig, pose, D)
    return D[bone].inverted() @ V(posed_dir).normalized()


def merge(*poses):
    out = {}
    for p in poses:
        out.update(p)
    return out


def mirror(pose):
    """Left <-> right, x flipped."""
    out = {}
    for k, s in pose.items():
        k2 = k[:-2] + ("_r" if k.endswith("_l") else "_l") if k.endswith(("_l", "_r")) else k
        if s[0] == "aim":
            d = V(s[1])
            out[k2] = ("aim", (-d.x, d.y, d.z)) + tuple(-t for t in s[2:])
        else:
            out[k2] = ("rot", [((a[0], -a[1], -a[2]), deg) for a, deg in s[1]])
    return out


def fist(rig, side, curl=70.0, thumb=35.0):
    """Fingers curled towards the palm (the palm faces the body in the rest pose)."""
    pose = {}
    palm = V((-1 if side == "l" else 1, -0.25, 0)).normalized()
    for f in FINGERS:
        for j in (1, 2, 3):
            n = "%s_%02d_%s" % (f, j, side)
            b = rig.data.bones.get(n)
            if not b:
                continue
            d = (b.tail_local - b.head_local).normalized()
            axis = d.cross(palm)
            pose[n] = ("rot", [(tuple(axis), curl * (0.8 if j == 1 else 1.0))])
    for j in (2, 3):
        n = "thumb_%02d_%s" % (j, side)
        b = rig.data.bones.get(n)
        if b:
            d = (b.tail_local - b.head_local).normalized()
            pose[n] = ("rot", [(tuple(d.cross(palm)), thumb)])
    return pose


# ------------------------------------------------------------------ poses

def relaxed_arms():
    p = {"upperarm_l": ("aim", (0.17, 0.02, -1)), "lowerarm_l": ("aim", (0.1, -0.35, -1))}
    p.update(mirror(p))
    return p


def legs_run(ph, amp=1.0):
    """Leg swing at phase ph (radians). +X rotation swings a downward bone backwards."""
    p = {}
    for side, o in (("l", 0.0), ("r", math.pi)):
        a = ph + o
        swing = -38 * math.sin(a) * amp                     # thigh forward when negative
        knee = (12 + 62 * max(0.0, math.sin(a - 1.3))) * amp  # most bend while the leg comes through
        p["thigh_" + side] = ("rot", [(X, swing)])
        p["calf_" + side] = ("rot", [(X, knee)])
        p["foot_" + side] = ("rot", [(X, -10 * math.sin(a + 0.6) * amp)])
    return p


def legs_stand(spread=1.0):
    return {"thigh_l": ("rot", [(X, -4), (Y, 3 * spread)]), "thigh_r": ("rot", [(X, 2), (Y, -3 * spread)]),
            "calf_l": ("rot", [(X, 8)]), "calf_r": ("rot", [(X, 5)]), "foot_l": ("rot", [(X, -4)]),
            "foot_r": ("rot", [(X, -3)])}


def breathe(t, lean=0.0):
    s = math.sin(t * 2 * math.pi)
    return {"spine_01": ("rot", [(X, lean * 0.4 + 0.6 * s)]), "spine_02": ("rot", [(X, lean * 0.3 + 0.8 * s)]),
            "spine_03": ("rot", [(X, lean * 0.3 - 1.0 * s)]), "neck_01": ("rot", [(X, -lean * 0.5)]),
            "head": ("rot", [(X, -lean * 0.3 + 0.6 * s)])}


# Arm poses for each kit. Directions in armature space: -Y forward, +Z up, +X the hero's left.
def arms_tank(t=0.0):
    b = 0.03 * math.sin(t * 2 * math.pi)
    return {
        # Sword hand low and forward, blade raised.
        "upperarm_r": ("aim", (-0.35, -0.35, -1)), "lowerarm_r": ("aim", (-0.15, -1, -0.15 + b)),
        "hand_r": ("rot", [(X, -15)]),
        # Shield arm held out at the front left.
        "upperarm_l": ("aim", (0.5, -0.3, -0.85)), "lowerarm_l": ("aim", (0.05, -1, 0.15 + b)),
    }


def arms_wolf(t=0.0):
    b = 0.04 * math.sin(t * 2 * math.pi)
    p = {"upperarm_l": ("aim", (0.35, -0.5, -0.8)), "lowerarm_l": ("aim", (0.1, -1, 0.15 + b)),
         "hand_l": ("rot", [(X, 20)])}
    p.update(mirror(p))
    return p


def arms_archer(t=0.0, draw=0.0):
    """Bow in the left hand. draw 0 = bow held low, 1 = full draw at the cheek."""
    if draw <= 0.0:
        b = 0.03 * math.sin(t * 2 * math.pi)
        return {"upperarm_l": ("aim", (0.3, -0.35, -1)), "lowerarm_l": ("aim", (0.15, -1, -0.35 + b)),
                "upperarm_r": ("aim", (-0.2, 0.0, -1)), "lowerarm_r": ("aim", (-0.1, -0.6, -1))}
    k = draw
    return {"upperarm_l": ("aim", (0.05, -1, 0.08)), "lowerarm_l": ("aim", (0.0, -1, 0.1)),
            "upperarm_r": ("aim", (-0.95, -0.25 * k + 0.1, 0.05)), "lowerarm_r": ("aim", (0.9 * k, -1 + 0.6 * k, 0.15)),
            "spine_03": ("rot", [(Z, 18 * k)]), "neck_01": ("rot", [(Z, -12 * k)])}


def arms_healer(t=0.0, cast=0.0):
    """Staff in the right hand, open left hand."""
    b = 0.03 * math.sin(t * 2 * math.pi)
    p = {"upperarm_r": ("aim", (-0.3, -0.25, -1)), "lowerarm_r": ("aim", (-0.1, -1, 0.05 + b)),
         "upperarm_l": ("aim", (0.25, -0.1, -1)), "lowerarm_l": ("aim", (0.1, -0.6, -1))}
    if cast > 0:
        p["upperarm_l"] = ("aim", (0.25 - 0.1 * cast, -1, -0.1 + 0.3 * cast))
        p["lowerarm_l"] = ("aim", (0.0, -1, 0.15 + 0.2 * cast))
        p["upperarm_r"] = ("aim", (-0.35, -0.4 - 0.4 * cast, -1 + 0.8 * cast))
        p["lowerarm_r"] = ("aim", (-0.05, -1, 0.3 + 0.6 * cast))
    return p


ARMS = {"tank": arms_tank, "wolf": arms_wolf, "archer": arms_archer, "healer": arms_healer}


def attack_pose(kit, f):
    """f runs 0..1 over the attack."""
    if kit == "tank":
        # Wind up high on the right, then cut down and across to the left.
        if f < 0.35:
            k = f / 0.35
            return {"upperarm_r": ("aim", (-0.7, 0.1 - 0.2 * k, -0.4 + 1.2 * k)),
                    "lowerarm_r": ("aim", (-0.2, 0.3 - 0.2 * k, 1.0)), "hand_r": ("rot", [(X, -30)]),
                    "spine_02": ("rot", [(Z, -22 * k)]), "spine_03": ("rot", [(Z, -12 * k)]),
                    "upperarm_l": ("aim", (0.45, -0.55, -0.8)), "lowerarm_l": ("aim", (-0.45, -1, 0.25))}
        k = min(1.0, (f - 0.35) / 0.3)
        return {"upperarm_r": ("aim", (-0.7 + 1.0 * k, -0.1 - 0.9 * k, 0.8 - 1.4 * k)),
                "lowerarm_r": ("aim", (-0.2 + 0.7 * k, -0.2 - 0.8 * k, 1.0 - 1.4 * k)), "hand_r": ("rot", [(X, -30 + 20 * k)]),
                "spine_02": ("rot", [(Z, -22 + 40 * k), (X, 8 * k)]), "spine_03": ("rot", [(Z, -12 + 20 * k)]),
                "upperarm_l": ("aim", (0.45, -0.55, -0.8)), "lowerarm_l": ("aim", (-0.45, -1, 0.25))}
    if kit == "wolf":
        # Right claw rakes across, then the left.
        p = arms_wolf()
        k = math.sin(min(1.0, f / 0.5) * math.pi)
        k2 = math.sin(max(0.0, (f - 0.4) / 0.6) * math.pi)
        p["upperarm_r"] = ("aim", (-0.6 + 0.9 * k, -0.6 - 0.4 * k, -0.4 + 0.6 * k))
        p["lowerarm_r"] = ("aim", (-0.3 + 0.9 * k, -1, 0.3 - 0.4 * k))
        p["upperarm_l"] = ("aim", (0.6 - 0.9 * k2, -0.6 - 0.4 * k2, -0.4 + 0.6 * k2))
        p["lowerarm_l"] = ("aim", (0.3 - 0.9 * k2, -1, 0.3 - 0.4 * k2))
        p["spine_02"] = ("rot", [(Z, 16 * k - 16 * k2), (X, 6)])
        return p
    if kit == "archer":
        draw = min(1.0, f / 0.45) if f < 0.7 else max(0.0, 1.0 - (f - 0.7) / 0.3)
        p = arms_archer(0.0, max(0.05, draw))
        if 0.62 < f < 0.8:  # release: the drawing hand flicks back
            p["lowerarm_r"] = ("aim", (1.0, 0.1, 0.25))
        return p
    k = math.sin(min(1.0, f / 0.6) * math.pi * 0.5) if f < 0.6 else max(0.0, 1.0 - (f - 0.6) / 0.4)
    return arms_healer(0.0, k)


# ------------------------------------------------------------------ actions

def _key(rig, local, frame, prev):
    for pb in rig.pose.bones:
        pb.rotation_mode = "QUATERNION"
        q = local.get(pb.name, Quaternion())
        p = prev.get(pb.name)
        if p is not None and p.dot(q) < 0:
            q = -q
        prev[pb.name] = q
        pb.rotation_quaternion = q
        pb.keyframe_insert("rotation_quaternion", frame=frame, group=pb.name)


def _key_pelvis(rig, z, frame):
    pb = rig.pose.bones["pelvis"]
    rest = rig.data.bones["pelvis"].matrix_local.to_quaternion()
    pb.location = rest.inverted() @ V((0, 0, z))
    pb.keyframe_insert("location", frame=frame, group="pelvis")


def idle_pose(rig, kit):
    return merge(legs_stand(), breathe(0, 0), ARMS[kit](0.0))


def make_actions(ctx, kit):
    rig = ctx["rig"]
    key = ctx["spec"]["key"]
    grips = ctx["spec"].get("grips", {"tank": ("r",), "wolf": ("l", "r"), "archer": ("l", "r"),
                                      "healer": ("r",)}[kit])
    hands = merge(*[fist(rig, s, curl=78 if kit != "wolf" else 40) for s in grips])
    arms = ARMS[kit]
    lean = {"tank": 4.0, "wolf": 10.0, "archer": 3.0, "healer": 1.0}[kit]
    ad = rig.animation_data_create()
    bpy.context.scene.render.fps = FPS
    clips = {}

    def clip(name, frames, pose_at, pelvis_at=None):
        act = bpy.data.actions.new(key + "_" + name)
        ad.action = act
        bind_slot(rig)
        prev = {}
        for f in frames:
            _key(rig, solve(rig, pose_at(f)), f, prev)
            _key_pelvis(rig, pelvis_at(f) if pelvis_at else 0.0, f)
        clips[name] = act

    # idle: 2 s breathing loop.
    n = 60
    clip("idle", range(0, n + 1, 6),
         lambda f: merge(legs_stand(), breathe(f / n, lean), arms(f / n), hands))
    # run: 0.6 s stride loop (two steps).
    n = 18
    def run_pose(f):
        ph = 2 * math.pi * f / n
        a = merge(legs_run(ph), breathe(0, lean + 8), arms(0.0), hands)
        # Arms pump against the legs (about the hero's X axis).
        for s, o in (("l", math.pi), ("r", 0.0)):
            up = "upperarm_" + s
            if up in a and a[up][0] == "aim":
                d = V(a[up][1]).normalized()
                q = Quaternion(X, math.radians(22 * math.sin(ph + o) * (0.4 if kit == "archer" else 1.0)))
                a[up] = ("aim", tuple(q @ d))
        a["spine_02"] = ("rot", [(X, 3 + lean * 0.3), (Z, 7 * math.sin(ph))])
        return a
    clip("run", range(0, n + 1, 2), run_pose, lambda f: -0.03 + 0.03 * abs(math.sin(2 * math.pi * f / n)))
    # attack: 0.5 s, then back to the guard.
    n = 15
    clip("attack", range(0, n + 1, 1),
         lambda f: merge(legs_stand(1.3), breathe(0, lean + 4), arms(0.0), attack_pose(kit, f / n), hands))
    # Push the clips into NLA tracks (the exporter writes one glTF animation per track).
    for name, act in clips.items():
        tr = ad.nla_tracks.new()
        tr.name = name
        st = tr.strips.new(name, 0, act)
        if hasattr(st, "action_slot") and act.slots:
            st.action_slot = act.slots[0]
        tr.mute = False
    ad.action = None
    for pb in rig.pose.bones:
        pb.rotation_quaternion = Quaternion()
        pb.location = V()
    ctx["clips"] = clips
    return clips
