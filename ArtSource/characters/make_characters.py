"""
Business Empire - stylised low-poly characters (run inside Blender 5.x).

    exec(open(r"H:\\Tycoon-Game\\ArtSource\\characters\\make_characters.py").read())

Builds 6 T-pose base characters facing -Y (Blender front), feet on the ground, ~1.76 m tall:
    Man_Short, Man_Owner (quiff + watch), Woman_Ponytail, Woman_Bob, Person_Cap, Chef
Body: one skin-modifier frame (smooth, rounded) + head with simple cartoon face.
Clothes: every face is UV'd to one cell of a small PALETTE texture (8 x 4 colour cells), by body
region (shirt front / shirt body / sleeves / trousers / shoes ...). Swapping the palette texture in
Unity turns the same mesh into a T-shirt, blazer, uniform or safety vest - cheap on phones.
Export: one FBX per base for Mixamo's auto-rigger (no skeleton here - Mixamo adds it).
"""
import bpy, bmesh, math, os
from mathutils import Vector, Matrix

ROOT = r"H:\Tycoon-Game"
OUT = os.path.join(ROOT, "Imports", "Characters")
os.makedirs(OUT, exist_ok=True)

# ------------------------------------------------------------------ palette layout (8 x 4 cells)
CELLS = ["skin", "hair", "brow", "eyeWhite", "pupil", "mouth", "torsoFront", "torsoBody",
         "upperArm", "forearm", "thigh", "shin", "shoes", "sole", "belt", "badge",
         "accent", "hat", "hat2", "lips", "spare1", "spare2", "spare3", "spare4",
         "spare5", "spare6", "spare7", "spare8", "spare9", "spare10", "spare11", "spare12"]
COLS, ROWS = 8, 4
def cell_uv(name):
    i = CELLS.index(name)
    c, r = i % COLS, i // COLS
    return ((c + 0.5) / COLS, 1.0 - (r + 0.5) / ROWS)

DEFAULT = {  # casual man: blue tee, jeans, white sneakers
    "skin": (0.93, 0.74, 0.60), "hair": (0.22, 0.14, 0.09), "brow": (0.16, 0.10, 0.07),
    "eyeWhite": (0.98, 0.98, 0.98), "pupil": (0.10, 0.08, 0.07), "mouth": (0.55, 0.22, 0.22),
    "torsoFront": (0.20, 0.45, 0.85), "torsoBody": (0.20, 0.45, 0.85), "upperArm": (0.20, 0.45, 0.85),
    "forearm": (0.93, 0.74, 0.60), "thigh": (0.20, 0.27, 0.42), "shin": (0.20, 0.27, 0.42),
    "shoes": (0.95, 0.95, 0.95), "sole": (0.25, 0.25, 0.28), "belt": (0.15, 0.12, 0.10),
    "badge": (0.20, 0.45, 0.85), "accent": (0.95, 0.75, 0.25), "hat": (0.15, 0.2, 0.35),
    "hat2": (0.1, 0.1, 0.12), "lips": (0.8, 0.45, 0.45),
}

PALETTES = os.path.join(OUT, "Palettes")

def palette_image(variant):
    """Palette PNGs come from make_palettes.py (one per outfit)."""
    path = os.path.join(PALETTES, "CharacterPalette_%s.png" % variant)
    img = bpy.data.images.load(path, check_existing=True)
    img.reload()
    return img

# ------------------------------------------------------------------ helpers
def clear_scene():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.meshes): bpy.data.meshes.remove(m)
    for c in list(bpy.data.collections): bpy.data.collections.remove(c)

def link(obj, coll):
    coll.objects.link(obj)
    return obj

def uv_whole(obj, cellname):
    """Every face of obj -> one palette cell."""
    me = obj.data
    if not me.uv_layers: me.uv_layers.new(name="UVMap")
    u, v = cell_uv(cellname)
    for loop in me.uv_layers.active.data: loop.uv = (u, v)

def apply_all(obj):
    bpy.context.view_layer.objects.active = obj
    for o in bpy.context.selected_objects: o.select_set(False)
    obj.select_set(True)
    for mod in list(obj.modifiers):
        bpy.ops.object.modifier_apply(modifier=mod.name)

def ellipsoid(name, coll, loc, scale, cellname, segs=16, rings=10, rot=(0, 0, 0)):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=1.0)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = True
    o = link(bpy.data.objects.new(name, me), coll)
    o.location = loc; o.scale = scale; o.rotation_euler = rot
    uv_whole(o, cellname)
    return o

def box(name, coll, loc, size, cellname, rot=(0, 0, 0)):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = link(bpy.data.objects.new(name, me), coll)
    o.location = loc; o.scale = size; o.rotation_euler = rot
    uv_whole(o, cellname)
    return o

def cylinder(name, coll, loc, radius, depth, cellname, segs=16, scale=(1, 1, 1), rot=(0, 0, 0)):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=segs, radius1=radius, radius2=radius, depth=depth)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = True
    o = link(bpy.data.objects.new(name, me), coll)
    o.location = loc; o.scale = scale; o.rotation_euler = rot
    uv_whole(o, cellname)
    return o

# ------------------------------------------------------------------ body (skin modifier frame)
def body(coll, female):
    sh = 0.215 if female else 0.235          # shoulder joint x
    hipx = 0.098 if female else 0.095
    J = {  # name: (pos, (rx, ry))  - sturdy cartoon proportions (big head, short legs)
        "pelvis": ((0, 0, 0.86), (0.185 if female else 0.175, 0.135)),
        "waist": ((0, 0, 1.0), (0.145 if female else 0.165, 0.125)),
        "chest": ((0, 0, 1.19), (0.19 if female else 0.215, 0.145)),
        "neck0": ((0, 0, 1.33), (0.07, 0.068)),
        "neck1": ((0, 0, 1.41), (0.062, 0.062)),
    }
    f = 0.92 if female else 1.0
    for s, side in ((1, "L"), (-1, "R")):
        # arm: shoulder -> bicep -> elbow (narrower) -> upper forearm -> wrist
        J["sh" + side] = ((s * sh, 0, 1.285), (0.08, 0.08))
        J["bi" + side] = ((s * (sh + 0.11), 0, 1.288), (0.074 * f, 0.07 * f))
        J["el" + side] = ((s * 0.47, 0, 1.285), (0.05 * f, 0.053 * f))
        J["fa" + side] = ((s * 0.53, 0, 1.285), (0.06 * f, 0.056 * f))
        J["wr" + side] = ((s * 0.665, 0, 1.285), (0.04, 0.032))
        # leg: hip -> thigh -> knee (narrower) -> calf (bulges back) -> ankle -> toe
        J["hp" + side] = ((s * hipx, 0, 0.80), (0.1, 0.1))
        J["th" + side] = ((s * (hipx + 0.004), 0, 0.64), (0.094, 0.094))
        J["kn" + side] = ((s * (hipx + 0.01), -0.004, 0.45), (0.064, 0.068))
        J["ca" + side] = ((s * (hipx + 0.01), 0.014, 0.33), (0.072, 0.078))
        J["an" + side] = ((s * (hipx + 0.01), 0.01, 0.12), (0.052, 0.052))
        J["to" + side] = ((s * (hipx + 0.012), -0.14, 0.06), (0.07, 0.068))
    edges = [("pelvis", "waist"), ("waist", "chest"), ("chest", "neck0"), ("neck0", "neck1")]
    for side in "LR":
        edges += [("chest", "sh" + side), ("sh" + side, "bi" + side), ("bi" + side, "el" + side),
                  ("el" + side, "fa" + side), ("fa" + side, "wr" + side),
                  ("pelvis", "hp" + side), ("hp" + side, "th" + side), ("th" + side, "kn" + side),
                  ("kn" + side, "ca" + side), ("ca" + side, "an" + side), ("an" + side, "to" + side)]
    names = list(J.keys())
    me = bpy.data.meshes.new("Body")
    me.from_pydata([J[n][0] for n in names], [(names.index(a), names.index(b)) for a, b in edges], [])
    o = link(bpy.data.objects.new("Body", me), coll)
    sk = o.modifiers.new("Skin", "SKIN")
    sk.branch_smoothing = 0.6
    sk.use_smooth_shade = True
    for i, n in enumerate(names):
        sv = me.skin_vertices[0].data[i]
        sv.radius = J[n][1]
        sv.use_root = (n == "pelvis")
    sub = o.modifiers.new("Sub", "SUBSURF"); sub.levels = 1; sub.render_levels = 1
    apply_all(o)
    # cut clean seams exactly on the clothing lines (otherwise the colour edges zig-zag)
    bm = bmesh.new(); bm.from_mesh(o.data)
    planes = [((0, 0, z), (0, 0, 1)) for z in (0.035, 0.15, 0.47, 0.81, 0.87, 1.33)]
    for x in (0.46, 0.66, sh + 0.015):
        planes += [((x, 0, 0), (1, 0, 0)), ((-x, 0, 0), (1, 0, 0))]
    planes += [((0.035, 0, 0.95), (1, 0, -0.22)), ((-0.035, 0, 0.95), (1, 0, 0.22))]   # V-neck opening
    for co, no in planes:
        geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
        bmesh.ops.bisect_plane(bm, geom=geom, dist=0.0005, plane_co=co, plane_no=no)
    bm.to_mesh(o.data); bm.free()
    for p in o.data.polygons: p.use_smooth = True
    # clothes regions by face position (T-pose)
    me = o.data
    if not me.uv_layers: me.uv_layers.new(name="UVMap")
    uvl = me.uv_layers.active.data
    for p in me.polygons:
        c = p.center; ax = abs(c.x)
        if c.z < 0.035: cell = "sole"
        elif c.z < 0.15 and ax < 0.3: cell = "shoes"
        elif c.z < 0.47 and ax < 0.3: cell = "shin"
        elif c.z < 0.81 and ax < 0.3: cell = "thigh"
        elif c.z < 0.87 and ax < 0.28: cell = "belt"
        elif c.z >= 1.33 and ax < 0.1: cell = "skin"          # neck
        elif ax >= 0.66: cell = "skin"                          # wrist
        elif ax >= 0.46: cell = "forearm"
        elif ax >= sh + 0.015 and c.z > 1.16: cell = "upperArm"
        elif c.y < -0.03 and c.z > 0.87 and ax < 0.035 + 0.22 * (c.z - 0.95): cell = "torsoFront"   # V-neck / open jacket
        else: cell = "torsoBody"
        uv = cell_uv(cell)
        for li in p.loop_indices: uvl[li].uv = uv
    return o

# ------------------------------------------------------------------ head + face
HZ = 1.565        # head centre height (top of head about 1.75 m)
HR = (0.165, 0.152, 0.182)

def surf_y(x, z):
    """Front surface of the head ellipsoid at (x, z) - features sit on it."""
    k = 1 - (x / HR[0]) ** 2 - ((z - HZ) / HR[2]) ** 2
    return -HR[1] * math.sqrt(max(0.0, k))

def head(coll):
    parts = []
    h = ellipsoid("Head", coll, (0, 0, HZ), HR, "skin", 28, 18); parts.append(h)
    for s in (1, -1):
        parts.append(ellipsoid("Ear", coll, (s * 0.162, 0.008, HZ - 0.008), (0.022, 0.035, 0.048), "skin", 10, 6))
        x, z = s * 0.06, HZ + 0.012
        y = surf_y(x, z)
        parts.append(ellipsoid("EyeWhite", coll, (x, y + 0.009, z), (0.033, 0.016, 0.042), "eyeWhite", 14, 8))
        parts.append(ellipsoid("Pupil", coll, (x * 0.97, y - 0.004, z - 0.004), (0.021, 0.009, 0.027), "pupil", 12, 8))
        parts.append(ellipsoid("Shine", coll, (x - s * 0.007, y - 0.011, z + 0.012), (0.006, 0.003, 0.007), "eyeWhite", 6, 4))
        bz = HZ + 0.07
        parts.append(box("Brow", coll, (s * 0.062, surf_y(s * 0.062, bz) - 0.004, bz), (0.055, 0.013, 0.013), "brow", rot=(0, s * 0.12, 0)))
    nz = HZ - 0.035
    parts.append(ellipsoid("Nose", coll, (0, surf_y(0, nz) - 0.006, nz), (0.02, 0.018, 0.022), "skin", 10, 6))
    mz = HZ - 0.092
    parts.append(ellipsoid("Mouth", coll, (0, surf_y(0, mz) + 0.002, mz), (0.036, 0.01, 0.01), "mouth", 12, 6, rot=(0, 0, 0)))
    return parts

def hair_shell(coll, name, cut, face_cut_z=0.065, scale=1.075, cellname="hair"):
    """Hair cap: a slightly bigger head sphere with the face and the lower part removed.
    cut(y) -> lowest z (relative to HZ) kept at that depth (lets the back hang lower)."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=32, v_segments=20, radius=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * HR[0] * scale, v.co.y * HR[1] * scale, v.co.z * HR[2] * scale))
    kill = []
    for f in bm.faces:
        c = f.calc_center_median()
        if c.z < cut(c.y): kill.append(f)
        elif c.y < -0.05 and c.z < face_cut_z: kill.append(f)
    bmesh.ops.delete(bm, geom=kill, context="FACES")
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = True
    o = link(bpy.data.objects.new(name, me), coll)
    o.location = (0, 0, HZ)
    sol = o.modifiers.new("Thick", "SOLIDIFY"); sol.thickness = 0.012; sol.offset = 1
    apply_all(o)
    uv_whole(o, cellname)
    return o

def hair_short(coll):
    p = [hair_shell(coll, "Hair", lambda y: -0.02 + 0.25 * max(0, y))]
    p.append(ellipsoid("Fringe", coll, (0.02, -0.115, HZ + 0.115), (0.12, 0.06, 0.05), "hair", 14, 8, rot=(0.5, 0, 0.15)))
    return p

def hair_quiff(coll):
    p = [hair_shell(coll, "Hair", lambda y: -0.03 + 0.3 * max(0, y), face_cut_z=0.075)]
    # swept-up quiff at the front + volume on top
    p.append(ellipsoid("Quiff", coll, (0.01, -0.1, HZ + 0.155), (0.12, 0.09, 0.075), "hair", 16, 10, rot=(0.6, 0, 0.1)))
    p.append(ellipsoid("Top", coll, (0, 0.01, HZ + 0.155), (0.145, 0.145, 0.065), "hair", 16, 10))
    return p

def hair_ponytail(coll):
    p = [hair_shell(coll, "Hair", lambda y: -0.06 + 0.45 * max(0, y) - 0.05, face_cut_z=0.06)]
    p.append(ellipsoid("Bangs", coll, (-0.03, -0.12, HZ + 0.105), (0.13, 0.06, 0.055), "hair", 14, 8, rot=(0.55, 0, -0.2)))
    for i, (yy, zz, r) in enumerate(((0.18, 0.04, 0.07), (0.215, -0.07, 0.065), (0.205, -0.19, 0.052), (0.18, -0.28, 0.035))):
        p.append(ellipsoid("Tail%d" % i, coll, (0, yy, HZ + zz), (r, r, r * 1.2), "hair", 12, 8))
    p.append(cylinder("Tie", coll, (0, 0.17, HZ + 0.09), 0.036, 0.024, "accent", 12, rot=(1.2, 0, 0)))
    return p

def hair_bob(coll):
    p = [hair_shell(coll, "Hair", lambda y: -0.12, face_cut_z=0.07, scale=1.1)]
    p.append(ellipsoid("Bangs", coll, (0, -0.125, HZ + 0.1), (0.15, 0.06, 0.055), "hair", 16, 8, rot=(0.45, 0, 0)))
    return p

def cap(coll):
    p = [hair_shell(coll, "Hair", lambda y: -0.05 + 0.3 * max(0, y), face_cut_z=0.06)]
    dome = hair_shell(coll, "Cap", lambda y: 0.05, face_cut_z=-1, scale=1.12, cellname="hat")
    p.append(dome)
    p.append(cylinder("Brim", coll, (0, -0.16, HZ + 0.07), 0.12, 0.014, "hat2", 20, scale=(1.0, 0.75, 1.0), rot=(-0.12, 0, 0)))
    p.append(ellipsoid("Button", coll, (0, 0, HZ + 0.205), (0.018, 0.018, 0.012), "hat2", 8, 4))
    return p

def chef_hat(coll):
    p = [hair_shell(coll, "Hair", lambda y: -0.03 + 0.25 * max(0, y), face_cut_z=0.07)]
    p.append(cylinder("Band", coll, (0, 0, HZ + 0.14), 0.17, 0.08, "hat", 24))
    for (x, y, z, r) in ((0, 0, 0.27, 0.14), (0.085, 0.03, 0.235, 0.095), (-0.085, 0.03, 0.235, 0.095), (0, -0.075, 0.235, 0.095), (0, 0.085, 0.235, 0.095)):
        p.append(ellipsoid("Puff", coll, (x, y, HZ + z), (r, r, r * 0.8), "hat", 14, 8))
    return p

# ------------------------------------------------------------------ extras
def capsule(name, coll, a, b, radius, cellname, segs=8, rings=6):
    """Rounded finger segment from point a to point b."""
    a, b = Vector(a), Vector(b)
    d = b - a
    o = ellipsoid(name, coll, (a + b) / 2, (radius, radius, d.length / 2 + radius * 0.6), cellname, segs, rings)
    o.rotation_mode = "QUATERNION"
    o.rotation_quaternion = d.normalized().to_track_quat("Z", "Y")
    return o

def hands(coll):
    """Palm + 4 two-segment fingers + thumb, palms down, fingers along the arm (T-pose)."""
    out = []
    for s in (1, -1):
        cz = 1.285
        out.append(ellipsoid("Palm", coll, (s * 0.712, 0.0, cz), (0.05, 0.05, 0.024), "skin", 14, 8))
        # index .. pinky: front (-y) to back (+y); lengths of the two segments
        for (y, l1, l2, r) in ((-0.032, 0.036, 0.03, 0.0125), (-0.011, 0.04, 0.033, 0.0128),
                               (0.011, 0.037, 0.031, 0.0122), (0.031, 0.03, 0.025, 0.011)):
            x0 = s * 0.752
            x1 = x0 + s * l1
            x2 = x1 + s * l2
            out.append(capsule("Finger", coll, (x0, y, cz + 0.004), (x1, y, cz + 0.002), r, "skin"))
            out.append(capsule("FingerTip", coll, (x1, y, cz + 0.002), (x2, y, cz - 0.004), r * 0.95, "skin"))
        # thumb: from the palm's front edge, angled forward and slightly down
        t0 = (s * 0.69, -0.045, cz - 0.005)
        t1 = (s * 0.725, -0.075, cz - 0.012)
        t2 = (s * 0.755, -0.092, cz - 0.016)
        out.append(capsule("Thumb", coll, t0, t1, 0.0145, "skin"))
        out.append(capsule("ThumbTip", coll, t1, t2, 0.0135, "skin"))
    return out

def joints(coll):
    """Elbow points (back of the arm) and knee caps (front of the leg) for clearer joints."""
    out = []
    for s in (1, -1):
        out.append(ellipsoid("Elbow", coll, (s * 0.472, 0.05, 1.288), (0.034, 0.012, 0.034), "forearm", 12, 8))
    return out

def knees(coll, female):
    hipx = 0.098 if female else 0.095
    out = []
    for s in (1, -1):
        out.append(ellipsoid("KneeCap", coll, (s * (hipx + 0.01), -0.061, 0.455), (0.05, 0.012, 0.056), "shin", 12, 8))
    return out

def chest_y(x, z):
    """Front of the chest (ellipse rx 0.215, ry 0.145 at z 1.19)."""
    k = 1 - (x / 0.215) ** 2
    return -0.145 * math.sqrt(max(0.0, k))

def badge(coll):
    return [box("Badge", coll, (0.1, chest_y(0.1, 1.2) - 0.004, 1.21), (0.06, 0.008, 0.036), "badge")]

def watch(coll):
    return [cylinder("Watch", coll, (0.645, 0, 1.285), 0.041, 0.022, "accent", 16, rot=(0, math.pi / 2, 0))]

def sunglasses(coll):
    out = []
    z = HZ + 0.015
    for s in (1, -1):
        x = s * 0.062
        out.append(ellipsoid("Lens", coll, (x, surf_y(x, z) - 0.012, z), (0.05, 0.012, 0.038), "hat2", 16, 8))
        out.append(box("Arm", coll, (s * 0.15, -0.06, z + 0.01), (0.01, 0.13, 0.012), "hat2"))
    out.append(box("Bridge", coll, (0, surf_y(0, z) - 0.018, z + 0.012), (0.04, 0.01, 0.01), "hat2"))
    return out

def chef_buttons(coll):
    out = []
    for z in (1.26, 1.16, 1.06):
        for x in (-0.055, 0.055):
            out.append(ellipsoid("Btn", coll, (x, chest_y(x, z) - 0.004, z), (0.014, 0.007, 0.014), "accent", 8, 4))
    return out


# ------------------------------------------------------------------ rig (Mixamo-style humanoid skeleton)
P = "mixamorig:"
FINGERS = (("Index", -0.032, 0.036, 0.03), ("Middle", -0.011, 0.04, 0.033),
           ("Ring", 0.011, 0.037, 0.031), ("Pinky", 0.031, 0.03, 0.025))
HEAD_PARTS = ("Head", "Ear", "EyeWhite", "Pupil", "Shine", "Brow", "Nose", "Mouth", "Hair", "Fringe", "Quiff", "Top",
              "Bangs", "Tail", "Tie", "Cap", "Brim", "Button", "Band", "Puff", "Lens", "Arm", "Bridge")

def skeleton(female):
    """Bone name -> (head, tail, parent). Character's left side is +X (it faces -Y)."""
    sh = 0.215 if female else 0.235
    hipx = 0.098 if female else 0.095
    cz = 1.285
    B = {
        "Hips": ((0, 0, 0.86), (0, 0, 0.98), None),
        "Spine": ((0, 0, 0.98), (0, 0, 1.1), "Hips"),
        "Spine1": ((0, 0, 1.1), (0, 0, 1.22), "Spine"),
        "Spine2": ((0, 0, 1.22), (0, 0, 1.33), "Spine1"),
        "Neck": ((0, 0, 1.33), (0, 0, 1.43), "Spine2"),
        "Head": ((0, 0, 1.43), (0, 0, 1.75), "Neck"),
    }
    for s, side in ((1, "Left"), (-1, "Right")):
        B[side + "Shoulder"] = ((s * 0.06, 0, 1.3), (s * sh, 0, cz), "Spine2")
        B[side + "Arm"] = ((s * sh, 0, cz), (s * 0.47, 0, cz), side + "Shoulder")
        B[side + "ForeArm"] = ((s * 0.47, 0, cz), (s * 0.665, 0, cz), side + "Arm")
        B[side + "Hand"] = ((s * 0.665, 0, cz), (s * 0.752, 0, cz), side + "ForeArm")
        for (fname, y, l1, l2) in FINGERS:
            x0, x1, x2 = s * 0.752, s * (0.752 + l1), s * (0.752 + l1 + l2)
            xm = (x1 + x2) / 2
            B["%sHand%s1" % (side, fname)] = ((x0, y, cz + 0.004), (x1, y, cz + 0.002), side + "Hand")
            B["%sHand%s2" % (side, fname)] = ((x1, y, cz + 0.002), (xm, y, cz - 0.001), "%sHand%s1" % (side, fname))
            B["%sHand%s3" % (side, fname)] = ((xm, y, cz - 0.001), (x2, y, cz - 0.004), "%sHand%s2" % (side, fname))
        t0, t1, t2 = (s * 0.69, -0.045, cz - 0.005), (s * 0.725, -0.075, cz - 0.012), (s * 0.755, -0.092, cz - 0.016)
        t3 = (s * 0.77, -0.1, cz - 0.018)
        B[side + "HandThumb1"] = (t0, t1, side + "Hand")
        B[side + "HandThumb2"] = (t1, t2, side + "HandThumb1")
        B[side + "HandThumb3"] = (t2, t3, side + "HandThumb2")
        B[side + "UpLeg"] = ((s * hipx, 0, 0.8), (s * (hipx + 0.01), -0.004, 0.45), "Hips")
        B[side + "Leg"] = ((s * (hipx + 0.01), -0.004, 0.45), (s * (hipx + 0.01), 0.01, 0.12), side + "UpLeg")
        B[side + "Foot"] = ((s * (hipx + 0.01), 0.01, 0.12), (s * (hipx + 0.012), -0.1, 0.045), side + "Leg")
        B[side + "ToeBase"] = ((s * (hipx + 0.012), -0.1, 0.045), (s * (hipx + 0.012), -0.18, 0.045), side + "Foot")
    return B

BODY_BONES = ("Hips", "Spine", "Spine1", "Spine2", "Neck", "Head", "LeftShoulder", "LeftArm", "LeftForeArm", "LeftHand",
              "RightShoulder", "RightArm", "RightForeArm", "RightHand", "LeftUpLeg", "LeftLeg", "LeftFoot", "LeftToeBase",
              "RightUpLeg", "RightLeg", "RightFoot", "RightToeBase")

def seg_dist(p, a, b):
    a, b = Vector(a), Vector(b)
    ab = b - a
    t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.length_squared, 1e-9)))
    return (p - (a + ab * t)).length

def weight_body(obj, B):
    """Smooth skinning for the body: each vertex blends its nearest bones (inverse distance^4),
    never crossing to the other side for legs / arms."""
    groups = {n: obj.vertex_groups.new(name=P + n) for n in BODY_BONES}
    for v in obj.data.vertices:
        p = v.co
        cands = []
        for n in BODY_BONES:
            if n.startswith("Left") and p.x < -0.02: continue
            if n.startswith("Right") and p.x > 0.02: continue
            if p.z < 0.8 and ("UpLeg" in n or "Leg" in n or "Foot" in n or "Toe" in n):
                if (n.startswith("Left") and p.x < 0) or (n.startswith("Right") and p.x > 0): continue
            h, t, _ = B[n]
            cands.append((seg_dist(p, h, t), n))
        cands.sort()
        dmin = cands[0][0]
        use = [(d, n) for d, n in cands[:3] if d <= dmin * 1.6 + 0.01]
        ws = [(1.0 / (d + 0.01) ** 4, n) for d, n in use]
        tot = sum(w for w, _ in ws)
        for w, n in ws:
            groups[n].add([v.index], w / tot, "REPLACE")

def weight_rigid(obj, bone):
    g = obj.vertex_groups.get(P + bone) or obj.vertex_groups.new(name=P + bone)
    g.add([v.index for v in obj.data.vertices], 1.0, "REPLACE")

def rigid_bone_for(obj):
    """Which bone a separate part follows (by its name and where it sits)."""
    n = obj.name.split(".")[0]
    x, y = obj.location.x, obj.location.y
    side = "Left" if x > 0 else "Right"
    if n in HEAD_PARTS or n.startswith("Tail"): return "Head"
    if n == "Palm": return side + "Hand"
    if n in ("Finger", "FingerTip"):
        fname = min(FINGERS, key=lambda f: abs(f[1] - y))[0]
        return "%sHand%s%d" % (side, fname, 1 if n == "Finger" else 2)
    if n == "Thumb": return side + "HandThumb1"
    if n == "ThumbTip": return side + "HandThumb2"
    if n == "Watch": return side + "ForeArm"
    if n in ("Badge", "Btn"): return "Spine2"
    return "Spine2"

def make_armature(name, B, coll):
    arm = bpy.data.armatures.new(name + "_Rig")
    ob = bpy.data.objects.new(name + "_Rig", arm)
    coll.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    for o in bpy.context.selected_objects: o.select_set(False)
    ob.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    eb = {}
    for n, (h, t, parent) in B.items():
        b = arm.edit_bones.new(P + n)
        b.head, b.tail = Vector(h), Vector(t)
        b.roll = 0.0
        eb[n] = b
    for n, (h, t, parent) in B.items():
        if parent:
            eb[n].parent = eb[parent]
            eb[n].use_connect = False
    bpy.ops.object.mode_set(mode="OBJECT")
    return ob

BASES = {  # name: (female, hair / hat, extras, palette shown in the preview + exported with the FBX)
    "Man_Short":      (False, hair_short, [badge], "Cashier"),
    "Man_Owner":      (False, hair_quiff, [watch, sunglasses], "Owner"),
    "Woman_Ponytail": (True, hair_ponytail, [badge], "Customer_05"),
    "Woman_Bob":      (True, hair_bob, [badge], "Waiter_F"),
    "Person_Cap":     (False, cap, [badge], "Guard"),
    "Chef":           (False, chef_hat, [chef_buttons], "Chef"),
}

def material(img):
    name = "M_" + img.name.replace(".png", "")
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    tex = nt.nodes.get("PaletteTex") or nt.nodes.new("ShaderNodeTexImage")
    tex.name = "PaletteTex"; tex.image = img; tex.interpolation = "Closest"
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.6
    return mat

def build(name, female, hair_fn, extras, img, x_offset=0.0):
    coll = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(coll)
    # joints are shaped by the body frame itself (bicep -> elbow -> forearm, thigh -> knee -> calf);
    # separate elbow / knee-cap pieces looked stuck on, so they are not added
    body_obj = body(coll, female)
    parts = [body_obj] + head(coll) + hair_fn(coll) + hands(coll)
    for e in extras: parts += e(coll)
    B = skeleton(female)
    for o in parts:
        if o is body_obj: weight_body(o, B)
        else: weight_rigid(o, rigid_bone_for(o))
    # join into one mesh
    for o in bpy.context.selected_objects: o.select_set(False)
    for o in parts: o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.ops.object.join()
    ch = bpy.context.view_layer.objects.active
    ch.name = name; ch.data.name = name
    # feet on the ground, origin at the feet
    minz = min(v.co.z for v in ch.data.vertices)
    for v in ch.data.vertices: v.co.z -= minz
    ch.data.materials.clear(); ch.data.materials.append(material(img))
    # skeleton (the feet were moved down by minz, move the bones the same way)
    Bs = {n: (tuple(Vector(h) - Vector((0, 0, minz))), tuple(Vector(t) - Vector((0, 0, minz))), par) for n, (h, t, par) in B.items()}
    rig = make_armature(name, Bs, coll)
    ch.parent = rig
    mod = ch.modifiers.new("Armature", "ARMATURE"); mod.object = rig
    rig.location = (x_offset, 0, 0)
    ch.location = (0, 0, 0)
    tris = sum(len(p.vertices) - 2 for p in ch.data.polygons)
    return ch, tris

def export(ch, path):
    """Rigged FBX: armature + skinned mesh, T-pose, ready for Unity's Humanoid avatar."""
    rig = ch.parent
    for o in bpy.context.selected_objects: o.select_set(False)
    ch.select_set(True); rig.select_set(True)
    loc = rig.location.copy(); rig.location = (0, 0, 0)
    bpy.context.view_layer.update()
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                             mesh_smooth_type="FACE", path_mode="COPY", embed_textures=True, add_leaf_bones=False,
                             bake_anim=False, object_types={"MESH", "ARMATURE"}, use_armature_deform_only=True,
                             armature_nodetype="NULL", primary_bone_axis="Y", secondary_bone_axis="X")
    rig.location = loc

def run(export_fbx=True):
    clear_scene()
    report = {}
    chars = []
    for i, (name, (female, hair_fn, extras, pal)) in enumerate(BASES.items()):
        ch, tris = build(name, female, hair_fn, extras, palette_image(pal), x_offset=i * 1.75)
        chars.append(ch)
        report[name] = tris
        if export_fbx: export(ch, os.path.join(OUT, "Rigged", name + ".fbx"))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, "ArtSource", "characters", "characters.blend"))
    return report

result = run()
