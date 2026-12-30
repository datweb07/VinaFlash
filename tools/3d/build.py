"""Dựng hình đất nặn (rương, cúp, đá quý, ngọn lửa) bằng Blender, chạy trên CPU.

    blender --background --factory-startup --python tools/3d/build.py -- [--only cup-gold,gem] [--size 512] [--samples 96]
    python tools/3d/pack.py     (nén sang .webp rồi chép vào app)

Mọi hình dùng chung đèn, máy quay và chất liệu; màu lấy từ design/tokens.json. Nền trong suốt.
Rương trong app là một dãy khung hình theo góc mở nắp (LID), mỗi màu gỗ một dãy.
Kết quả: vf-mcp/3d/*.png (đổi chỗ bằng VF_MCP_HOME). Không lưu tệp .blend: kịch bản này là bản gốc duy nhất.
"""
import json
import math
import os
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Matrix, Vector

ROOT = Path(__file__).resolve().parents[2]
OUT = Path(os.environ.get("VF_MCP_HOME") or ROOT.parent / "vf-mcp") / "3d"


def option(name, default):
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    return args[args.index(name) + 1] if name in args else default


def tokens():
    flat = {}
    for group in json.loads((ROOT / "design/tokens.json").read_text(encoding="utf-8"))["color"]:
        flat |= group["items"]

    def of(name):
        v = flat[name]
        return of(v[1:-1]) if isinstance(v, str) else v.get("light") or v["value"]
    return of


token = tokens()


def clay(name, glow=0.0, rough=0.42):
    """Đất nặn: hơi bóng, ánh sáng ngấm nhẹ vào trong. name là tên token hoặc mã màu."""
    mat = bpy.data.materials.get(f"{name}{glow}{rough}")
    if mat:
        return mat
    code = name if name.startswith("#") else token(name)
    srgb = [int(code[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    color = [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in srgb] + [1]
    mat = bpy.data.materials.new(f"{name}{glow}{rough}")
    mat.use_nodes = True
    node = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    node.inputs["Base Color"].default_value = color
    node.inputs["Roughness"].default_value = rough
    node.inputs["Subsurface Weight"].default_value = 0.12
    node.inputs["Subsurface Radius"].default_value = (0.25, 0.18, 0.12)
    node.inputs["Coat Weight"].default_value = 0.25
    node.inputs["Coat Roughness"].default_value = 0.25
    if glow:
        node.inputs["Emission Color"].default_value = color
        node.inputs["Emission Strength"].default_value = glow
    return mat


def add(bm, name, material, bevel=0.0, smooth=2, segments=5):
    mesh = bpy.data.meshes.new(name)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    for p in mesh.polygons:
        p.use_smooth = True
    mesh.materials.append(material)
    if bevel:
        mod = obj.modifiers.new("bo", "BEVEL")
        mod.width, mod.segments, mod.limit_method, mod.angle_limit = bevel, segments, "ANGLE", math.radians(28)
        mod.harden_normals = False
    if smooth:
        sub = obj.modifiers.new("min", "SUBSURF")
        sub.levels = sub.render_levels = smooth
    return obj


def box(size, at, material, bevel, hollow=0.0, name="hop"):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1, matrix=Matrix.Translation(at) @ Matrix.Diagonal((*size, 1)))
    if hollow:
        bm.faces.ensure_lookup_table()
        top = max(bm.faces, key=lambda f: f.calc_center_median().z)
        bmesh.ops.inset_region(bm, faces=[top], thickness=hollow)
        bmesh.ops.translate(bm, verts=bmesh.ops.extrude_discrete_faces(bm, faces=[top])["faces"][0].verts[:], vec=(0, 0, -size[2] + hollow))
    return add(bm, name, material, bevel, smooth=0, segments=8)


def half_tube(radius, height, width, x, material, bevel, name):
    """Nắp rương: nửa hình trụ bẹt nằm dọc trục X."""
    bm = bmesh.new()
    n = 28
    ring = [(radius * math.cos(math.pi * i / n), height * math.sin(math.pi * i / n)) for i in range(n + 1)]
    sides = [[bm.verts.new((x + s * width / 2, y, z)) for y, z in ring] for s in (-1, 1)]
    bm.faces.new(sides[0])
    bm.faces.new(reversed(sides[1]))
    for i in range(n + 1):
        j = (i + 1) % (n + 1)
        bm.faces.new((sides[0][i], sides[1][i], sides[1][j], sides[0][j]))
    return add(bm, name, material, bevel, smooth=0, segments=6)


def lathe(profile, material, at=(0, 0, 0), name="tien", steps=64):
    bm = bmesh.new()
    rings = []
    for i in range(steps):
        a = 2 * math.pi * i / steps
        rings.append([bm.verts.new((at[0] + r * math.cos(a), at[1] + r * math.sin(a), at[2] + z)) for r, z in profile])
    for i in range(steps):
        a, b = rings[i], rings[(i + 1) % steps]
        for j in range(len(profile) - 1):
            bm.faces.new((a[j], b[j], b[j + 1], a[j + 1]))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    return add(bm, name, material, smooth=2)


def star(radius, depth, at, material, turn=(math.pi / 2, 0, 0)):
    bm = bmesh.new()
    pts = [(math.sin(math.pi * i / 5) * (radius if i % 2 == 0 else radius * 0.52), math.cos(math.pi * i / 5) * (radius if i % 2 == 0 else radius * 0.52)) for i in range(10)]
    low, high = ([bm.verts.new((x, y, z)) for x, y in pts] for z in (-depth / 2, depth / 2))
    bm.faces.new(low)
    bm.faces.new(high)
    for i in range(10):
        bm.faces.new((low[i], low[(i + 1) % 10], high[(i + 1) % 10], high[i]))
    obj = add(bm, "sao", material, bevel=radius * 0.13, smooth=0, segments=6)
    obj.location, obj.rotation_euler = at, turn
    return obj


def coin(at, turn, radius=0.27):
    obj = lathe([(0, -0.05), (radius * 0.85, -0.055), (radius, -0.03), (radius, 0.03), (radius * 0.85, 0.055), (radius * 0.72, 0.03), (0, 0.03)], clay("Gold"), name="xu")
    obj.location, obj.rotation_euler = at, turn
    return obj


# Góc mở nắp của từng khung hình. ClayChest trong app chọn khung gần góc đang cần nhất, nên hai danh sách phải khớp nhau.
LID = [0, 1.5, 3, 4.5, 6, 12, 21, 32, 44, 56, 65, 70, 73, 76, 80, 85]
WOOD = {"gold": "#c96a00", "quest": "#7042bc", "event": "#138f5b"}


def chest(wood="#c96a00", coins=False):
    """Rương mở được: trả về hàm đặt góc nắp. coins: có xu và đá quý bên trong, chỉ dùng cho web."""
    wood, trim, hole = clay(wood), clay("Gold"), clay("#7a3f00")
    box((2.3, 1.5, 1.05), (0, 0, 0.525), wood, 0.13, hollow=0.15)
    for x in (-0.72, 0.72):
        box((0.26, 1.6, 0.3), (x, 0, 0.15), trim, 0.07)
        for y in (-0.77, 0.77):
            box((0.26, 0.1, 1.06), (x, y, 0.53), trim, 0.045)
    box((0.56, 0.16, 0.5), (0, -0.79, 0.7), trim, 0.07)
    lathe([(0, -0.03), (0.075, -0.03), (0.085, 0), (0.075, 0.03), (0, 0.03)], hole).matrix_world = Matrix.Translation((0, -0.88, 0.76)) @ Matrix.Rotation(math.pi / 2, 4, "X")
    box((0.07, 0.05, 0.17), (0, -0.88, 0.66), hole, 0.02)
    glow = lathe([(0, 0.16), (0.5, 0.14), (0.86, 0.07), (0.98, 0)], clay("#ffe27a", glow=1.3), (0, 0, 0.74), name="sang")
    glow.scale = (1.0, 0.62, 1)
    if coins:
        for x, y, z, rx, ry in [(-0.62, -0.28, 1.0, 0.5, 0.4), (-0.2, -0.34, 1.08, 0.35, -0.2), (0.28, -0.3, 1.06, 0.45, 0.2), (0.68, -0.22, 1.0, 0.4, -0.5),
                                (-0.42, 0.06, 1.13, 0.2, 0.3), (0.06, 0.02, 1.2, 0.15, -0.2), (0.5, 0.1, 1.12, 0.3, -0.3)]:
            coin((x, y, z), (rx, ry, 0))
        gem_at((-0.02, -0.12, 1.42), 0.34)
    lid = [half_tube(0.77, 0.72, 2.32, 0, wood, 0.11, "nap")]
    lid += [half_tube(0.82, 0.78, 0.26, x, trim, 0.05, "dai") for x in (-0.72, 0.72)]
    lid.append(box((2.38, 1.6, 0.15), (0, 0, 0.03), trim, 0.06))
    lid.append(box((0.34, 0.12, 0.34), (0, -0.83, 0.0), trim, 0.05))
    lid.append(box((2.0, 1.22, 0.06), (0, 0, -0.045), wood, 0.05))
    bpy.context.view_layer.update()
    rest = [obj.matrix_world.copy() for obj in lid]
    hinge = Matrix.Translation((0, 0.76, 1.08))

    def turn(degrees):
        for obj, at in zip(lid, rest):
            obj.matrix_world = hinge @ Matrix.Rotation(math.radians(-degrees), 4, "X") @ Matrix.Translation((0, -0.76, 0)) @ at
    return turn


def gem_at(at, size):
    """Đá quý cắt tám cạnh, cạnh bo tròn như nặn."""
    bm = bmesh.new()
    n = 8
    levels = [(0.62, 0.52), (1.0, 0.2), (0.0, -0.95)]
    top = [bm.verts.new((levels[0][0] * math.cos(2 * math.pi * (i + 0.5) / n), levels[0][0] * math.sin(2 * math.pi * (i + 0.5) / n), levels[0][1])) for i in range(n)]
    belt = [bm.verts.new((math.cos(2 * math.pi * i / n), math.sin(2 * math.pi * i / n), levels[1][1])) for i in range(n)]
    tip = bm.verts.new((0, 0, levels[2][1]))
    bm.faces.new(top)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((top[i], belt[j], top[j]))
        bm.faces.new((top[i], belt[i], belt[j]))
        bm.faces.new((belt[i], tip, belt[j]))
    obj = add(bm, "da", clay("Secondary", rough=0.16), bevel=0.055, smooth=0, segments=5)
    obj.modifiers["bo"].angle_limit = math.radians(8)
    for p in obj.data.polygons:
        p.use_smooth = False
    # Mỗi mặt một sắc lam để nhìn ra khối dù chất liệu là đất nặn
    for shade in ("SecondaryShadow", "#5cc8fa", "#a6e2ff"):
        obj.data.materials.append(clay(shade, rough=0.16))
    for p in obj.data.polygons:
        c = p.center
        p.material_index = 3 if p.normal.z > 0.95 else 2 if c.z > 0.2 and c.x < 0.1 else 1 if c.z < 0 and c.x > 0.25 else 0
    obj.location, obj.scale = at, (size,) * 3
    obj.rotation_euler = (math.radians(-6), 0, math.radians(11))
    return obj


def gem():
    gem_at((0, 0, 1.15), 1.22)
    for x, z, r in ((1.22, 2.02, 0.2), (-1.3, 0.62, 0.14)):
        star(r, 0.1, (x, -0.4, z), clay("Gold", glow=0.2))


TIERS = {"bronze": ("#d48a42", "#a9641f"), "silver": ("#bcc9d0", "#8e9fa8"), "gold": ("#ffc800", "#e09a00"), "platinum": ("#45bff8", "#1690d2"), "diamond": ("#ce82ff", "#a25bd6")}
# Số sao theo hạng, như cúp phẳng: (x, z, cỡ)
STARS = [[(0, 1.86, 0.36)], [(-0.27, 1.86, 0.26), (0.27, 1.86, 0.26)], [(0, 2.08, 0.24), (-0.27, 1.68, 0.24), (0.27, 1.68, 0.24)],
         [(-0.25, 2.08, 0.22), (0.25, 2.08, 0.22), (-0.25, 1.68, 0.22), (0.25, 1.68, 0.22)],
         [(-0.42, 2.1, 0.2), (0, 2.1, 0.2), (0.42, 2.1, 0.2), (-0.22, 1.7, 0.2), (0.22, 1.7, 0.2)]]


def cup(tier):
    main, shade = TIERS[tier]
    metal, dark = clay(main, rough=0.3), clay(shade, rough=0.34)
    lathe([(0, 0.98), (0.2, 1.0), (0.52, 1.14), (0.78, 1.45), (0.88, 1.9), (0.92, 2.3), (1.0, 2.36), (1.0, 2.46), (0.9, 2.48), (0.82, 2.38), (0.78, 1.9), (0.6, 1.45), (0, 1.2)], metal)
    lathe([(0, 0.4), (0.44, 0.4), (0.4, 0.5), (0.17, 0.62), (0.14, 0.85), (0.24, 0.94), (0.24, 1.02), (0, 1.04)], dark)
    lathe([(0, 0), (0.72, 0), (0.78, 0.06), (0.76, 0.36), (0.68, 0.42), (0, 0.42)], clay("WarningText"))
    for side in (-1, 1):
        bpy.ops.mesh.primitive_torus_add(major_radius=0.36, minor_radius=0.095, major_segments=64, minor_segments=24, location=(side * 1.18, 0, 1.88), rotation=(math.pi / 2, 0, 0))
        ring = bpy.context.object
        ring.scale = (0.95, 1.12, 1)
        ring.data.materials.append(dark)
        for p in ring.data.polygons:
            p.use_smooth = True
    for x, z, size in STARS[list(TIERS).index(tier)]:
        bowl = 0.72 + 0.09 * (z - 1.45) / 0.45 + (0.06 if z < 1.8 else 0.07)  # nằm sát mặt cong của lòng cúp
        a = math.asin(x / bowl)
        star(size, 0.14, (x, -bowl * math.cos(a), z), clay("#fff3c4", rough=0.35), (math.radians(94), 0, a))
    box((0.62, 0.08, 0.2), (0, -0.74, 0.21), metal, 0.035)


def flame_part(height, width, lean, at, material, flat=0.72):
    """Giọt lửa: phình ở dưới, ngọn thon và uốn sang một bên."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=48, v_segments=32, radius=1)
    for v in bm.verts:
        t = (v.co.z + 1) / 2
        flat_r = math.hypot(v.co.x, v.co.y)
        r = math.sin(math.pi * min(1, t) ** 0.62) ** 0.9 * (1 - 0.42 * t) if 0 < t < 1 else 0
        if t > 0.82:
            r = max(r, 0.12 * math.sqrt(max(0, 1 - ((t - 0.82) / 0.18) ** 2)))  # đầu ngọn tròn như vê bằng tay
        k = r / flat_r if flat_r > 1e-6 else 0
        bend = lean * (t ** 2.2) - lean * 0.55 * math.sin(math.pi * t)
        v.co = Vector((v.co.x * k * width + bend, v.co.y * k * width * flat, t * height))
    obj = add(bm, "lua", material, smooth=1)
    obj.location = at
    return obj


def flame():
    outer = clay("#ff7d00", glow=0.12)
    flame_part(2.75, 1.04, 0.36, (0, 0, 0), outer)
    flame_part(1.82, 0.52, -0.16, (-0.68, -0.1, 0.12), outer)
    flame_part(1.42, 0.5, 0.2, (0.7, -0.1, 0.12), outer)
    flame_part(1.72, 0.76, 0.26, (0.02, -0.44, 0.3), clay("#ffb400", glow=0.16), 0.6)
    flame_part(1.0, 0.48, 0.1, (0.02, -0.76, 0.44), clay("#fff0b8", glow=0.2), 0.55)


SHAPES = {
    **{f"chest-{name}": (lambda color=color: chest(color), 1.28, 4.0) for name, color in WOOD.items()},
    "chest-open": (lambda: chest(token("WarningText"), coins=True)(72), 1.28, 4.2),
    **{f"cup-{tier}": (lambda tier=tier: cup(tier), 1.22, 3.25) for tier in TIERS},
    "gem": (gem, 1.14, 3.25),
    "flame": (flame, 1.24, 3.3),
}


def stage(middle, width, size, samples):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    scene.render.threads_mode, scene.render.threads = "FIXED", max(2, (os.cpu_count() or 4) - 4)
    scene.render.film_transparent = True
    scene.render.resolution_x = scene.render.resolution_y = size
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.view_settings.view_transform = "Standard"  # giữ đúng màu token, không ngả xám
    world = scene.world or bpy.data.worlds.new("nen")
    scene.world = world
    world.use_nodes = True
    sky = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    sky.inputs[0].default_value, sky.inputs[1].default_value = (0.86, 0.93, 1, 1), 0.55
    target = Vector((0, 0, middle))
    for at, power, area, tint in (((-3.2, -4.2, 5.6), 330, 3.2, (1, 0.97, 0.92)), ((4.4, -3, 2.4), 95, 4, (0.86, 0.94, 1)), ((1.5, 4.2, 4.6), 260, 2.6, (1, 1, 1))):
        data = bpy.data.lights.new("den", "AREA")
        data.energy, data.size, data.color = power, area, tint
        light = bpy.data.objects.new("den", data)
        light.location = at
        light.rotation_euler = (target - Vector(at)).to_track_quat("-Z", "Y").to_euler()
        bpy.context.collection.objects.link(light)
    data = bpy.data.cameras.new("may")
    data.type, data.ortho_scale = "PERSP", width
    data.lens = 70
    camera = bpy.data.objects.new("may", data)
    look = Vector((0.36, -1, 0.42)).normalized()
    camera.location = target + look * width * data.lens / data.sensor_width * 1.06
    camera.rotation_euler = (target - camera.location).to_track_quat("-Z", "Y").to_euler()
    bpy.context.collection.objects.link(camera)
    scene.camera = camera


def main():
    size, samples = int(option("--size", 512)), int(option("--samples", 96))
    only = option("--only", ",".join(SHAPES)).split(",")
    OUT.mkdir(parents=True, exist_ok=True)
    for name in only:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        make, middle, width = SHAPES[name]
        turn_lid = make()
        if name.startswith(("cup", "flame")):  # hình có mặt trước rõ thì xoay cho nhìn thẳng máy quay
            turn = Matrix.Rotation(math.radians(17), 4, "Z")
            bpy.context.view_layer.update()
            for obj in list(bpy.context.scene.objects):
                obj.matrix_world = turn @ obj.matrix_world
        stage(middle, width, size, samples)
        frames = LID if turn_lid else [None]
        wanted = option("--frames", "")
        for i, angle in enumerate(frames):
            if wanted and str(i) not in wanted.split(","):
                continue
            if angle is not None:
                turn_lid(angle)
            file = f"{name}-{i:02}" if turn_lid else name
            bpy.context.scene.render.filepath = str(OUT / f"{file}.png")
            bpy.ops.render.render(write_still=True)
            print("XONG", file, flush=True)


if __name__ == "__main__":
    main()
