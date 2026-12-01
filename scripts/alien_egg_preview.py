import bpy, math, sys
from mathutils import Vector

import os
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TEX = os.path.join(ROOT, "assets", "decals", "alien_script.png")
OUT = os.path.join(ROOT, "assets", "decals")
H, R = 24.0, 7.5          # overtime egg: 24 m tall, 15 m wide
SEG, RING = 160, 160

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.engine = 'BLENDER_EEVEE'
scene.render.resolution_x = 900
scene.render.resolution_y = 900
scene.eevee.taa_render_samples = 64

# ---------- egg mesh (Y up), rounded poles, narrower top
verts, faces, uvs = [], [], []
V0, V1 = 0.002, 0.998          # trim the poles: an equirectangular map converges to a point
for j in range(RING + 1):
    v = V0 + (V1 - V0) * j / RING
    y = (v - 0.5) * H
    t = 2.0 * v - 1.0
    r = R * math.sqrt(max(0.0, 1.0 - t * t)) * (1.0 - 0.18 * t)
    r = max(r, 0.2)
    for i in range(SEG):
        a = 2 * math.pi * i / SEG
        verts.append((r * math.cos(a), y, r * math.sin(a)))
        uvs.append((i / SEG, v))

for j in range(RING):
    for i in range(SEG):
        a = j * SEG + i
        b = j * SEG + (i + 1) % SEG
        c = (j + 1) * SEG + i
        d = (j + 1) * SEG + (i + 1) % SEG
        faces.append((a, b, d, c))

# small flat caps so the poles do not smear the texture into radial streaks
bot = len(verts); verts.append((0, -H / 2, 0)); uvs.append((0.5, 0.0))
top = len(verts); verts.append((0, H / 2, 0)); uvs.append((0.5, 1.0))
for i in range(SEG):
    faces.append((bot, (i + 1) % SEG, i))
    base = RING * SEG
    faces.append((top, base + i, base + (i + 1) % SEG))

mesh = bpy.data.meshes.new("Egg")
mesh.from_pydata(verts, [], faces)
mesh.validate()
uv = mesh.uv_layers.new(name="UVMap")
# Per-face UVs with an unwrapped seam: the last quad runs to u=1.0 instead of jumping
# back to 0.0, so texture derivatives stay continuous across the wrap (no mip stripe).
for poly in mesh.polygons:
    if poly.loop_total == 4:
        j, i = divmod(poly.index, SEG)
        v0 = V0 + (V1 - V0) * j / RING
        v1 = V0 + (V1 - V0) * (j + 1) / RING
        u0 = i / SEG
        u1 = (i + 1) / SEG
        base = poly.loop_start
        uv.data[base + 0].uv = (u0, v0)
        uv.data[base + 1].uv = (u1, v0)
        uv.data[base + 2].uv = (u1, v1)
        uv.data[base + 3].uv = (u0, v1)
    else:
        for k in range(poly.loop_total):
            vi = mesh.loops[poly.loop_start + k].vertex_index
            x, y, z = mesh.vertices[vi].co
            u = math.atan2(z, x) / (2 * math.pi) + 0.5
            v = min(max((y + H / 2) / H, 0.0), 1.0)
            uv.data[poly.loop_start + k].uv = (u, v)
mesh.update()
for poly in mesh.polygons:
    poly.use_smooth = True

obj = bpy.data.objects.new("Egg", mesh)
bpy.context.collection.objects.link(obj)

# ---------- material: generated decal as albedo
mat = bpy.data.materials.new("AlienEggShell")
mat.use_nodes = True
nt = mat.node_tree
bsdf = nt.nodes.get("Principled BSDF")
bsdf.inputs["Roughness"].default_value = 0.55
bsdf.inputs["Base Color"].default_value = (0.086, 0.019, 0.263, 1)   # #4B2380 alien shell base
bsdf.inputs["Emission Color"].default_value = (0.16, 0.80, 1.0, 1)   # glow-stick blue
tex = nt.nodes.new("ShaderNodeTexImage")
tex.image = bpy.data.images.load(TEX)
tex.interpolation = 'Linear'
tex.extension = 'REPEAT'
# emission strength driven by the decal alpha: only the glyphs glow
mul = nt.nodes.new("ShaderNodeMath")
mul.operation = 'MULTIPLY'
mul.inputs[1].default_value = 6.0
nt.links.new(tex.outputs["Alpha"], mul.inputs[0])
nt.links.new(mul.outputs[0], bsdf.inputs["Emission Strength"])
# glyph colour tints the emission (falls back to the constant when alpha is 0)
mix_em = nt.nodes.new("ShaderNodeMixRGB")
mix_em.blend_type = 'MIX'
nt.links.new(tex.outputs["Alpha"], mix_em.inputs["Fac"])
mix_em.inputs["Color1"].default_value = (0.16, 0.80, 1.0, 1)
nt.links.new(tex.outputs["Color"], mix_em.inputs["Color2"])
nt.links.new(mix_em.outputs["Color"], bsdf.inputs["Emission Color"])
obj.data.materials.append(mat)

# small caps keep the alien base colour instead of a texture-stretched pole
mat_cap = bpy.data.materials.new("AlienCap")
mat_cap.use_nodes = True
cap_bsdf = mat_cap.node_tree.nodes.get("Principled BSDF")
cap_bsdf.inputs["Base Color"].default_value = (0.086, 0.019, 0.263, 1)
cap_bsdf.inputs["Roughness"].default_value = 0.55
obj.data.materials.append(mat_cap)
cap_start = len(faces) - 2 * SEG
for poly in mesh.polygons:
    if poly.index >= cap_start:
        poly.material_index = 1

# ---------- soft even lighting: world + one big key, no rim band
world = bpy.data.worlds.new("W"); scene.world = world
world.use_nodes = True
bg = world.node_tree.nodes["Background"]
bg.inputs[0].default_value = (0.25, 0.27, 0.33, 1)
bg.inputs[1].default_value = 1.2

light_data = bpy.data.lights.new("Key", 'AREA')
light_data.size = 40
light_data.energy = 6000
light = bpy.data.objects.new("Key", light_data)
light.location = (-18, 22, 24)
light.rotation_euler = (math.radians(-30), 0, math.radians(-25))
bpy.context.collection.objects.link(light)

# ---------- fixed camera on -Z, rotate the egg instead (no camera roll ambiguity)
cam_data = bpy.data.cameras.new("Cam"); cam_data.lens = 55
cam = bpy.data.objects.new("Cam", cam_data)
bpy.context.collection.objects.link(cam); scene.camera = cam
D = 62
cam.location = (0, 0, D)
cam.rotation_euler = (0, 0, 0)
cam_data.clip_end = 500

obj.rotation_mode = 'XYZ'
scene.render.film_transparent = False

def shot(name, yaw_deg=0.0, pitch_deg=0.0):
    obj.rotation_euler = (math.radians(pitch_deg), math.radians(yaw_deg), 0.0)
    scene.render.filepath = f"{OUT}/{name}.png"
    bpy.ops.render.render(write_still=True)

shot("alien_script_egg_side", 0, 0)      # plain front
shot("alien_script_egg_seam", -90, 0)   # u-wrap edge centred
shot("alien_script_egg_bottom", 0, -25)   # bottom pole towards camera
print("RENDERED")
