#!/usr/bin/env python3
"""Convert an ASCII STL into the compact mesh format Eggstended Play loads at runtime.

Usage: convert_stl.py <input.stl> <output.mesh> [--scheme height|plush]

  height  split into four height bands (default)
  plush   split into back / belly / sides by face normal, for plush-style toys

Format (little endian):
  magic  4s  "EGGM"
  version u32 = 1
  bands   u32  number of submeshes
  band[]  u32 start, u32 count   (index offsets into the index buffer)
  vcount  u32
  icount  u32
  verts   vcount * 3 floats  (x, y, z)   Unity space, base at y=0, centred on x/z
  norms   vcount * 3 floats
  indices icount * u32

The STL is Z-up; it is rotated to Unity's Y-up and normalised to unit height so the
game can scale it to whatever the deposit prefab expects.
"""
import struct
import sys
from collections import defaultdict


def read_ascii_stl(path):
    tris = []
    verts = []
    with open(path, "rb") as f:
        for line in f:
            if b"vertex" in line:
                parts = line.split()
                if len(parts) == 4:
                    verts.append((float(parts[1]), float(parts[2]), float(parts[3])))
                    if len(verts) == 3:
                        tris.append(tuple(verts))
                        verts = []
    return tris


def main():
    if len(sys.argv) < 3:
        print(__doc__)
        return 2
    src, dst = sys.argv[1], sys.argv[2]
    scheme = "height"
    if "--scheme" in sys.argv:
        scheme = sys.argv[sys.argv.index("--scheme") + 1]
    bands = 4 if scheme == "plush" else 4

    tris = read_ascii_stl(src)
    if not tris:
        print("no triangles found; only ASCII STL is supported")
        return 1

    # STL is Z-up. Rotate to Y-up and centre the footprint.
    pts = [(x, z, -y) for tri in tris for (x, y, z) in tri]
    min_y = min(p[1] for p in pts)
    cx = (min(p[0] for p in pts) + max(p[0] for p in pts)) / 2.0
    cz = (min(p[2] for p in pts) + max(p[2] for p in pts)) / 2.0
    height = max(p[1] for p in pts) - min_y
    scale = 1.0 / height

    def fix(p):
        # p is still Z-up: rotate first, then centre and normalise.
        rx, ry, rz = p[0], p[2], -p[1]
        return ((rx - cx) * scale, (ry - min_y) * scale, (rz - cz) * scale)

    # Weld vertices so normals can be smoothed and the file stays small.
    key_index = {}
    verts = []
    faces = []
    for tri in tris:
        face = []
        for p in tri:
            q = fix(p)
            key = (round(q[0], 5), round(q[1], 5), round(q[2], 5))
            idx = key_index.get(key)
            if idx is None:
                idx = len(verts)
                key_index[key] = idx
                verts.append(q)
            face.append(idx)
        faces.append(tuple(face))

    normals = [[0.0, 0.0, 0.0] for _ in verts]
    face_normals = []
    for a, b, c in faces:
        ax, ay, az = verts[a]
        bx, by, bz = verts[b]
        cx_, cy, cz_ = verts[c]
        ux, uy, uz = bx - ax, by - ay, bz - az
        vx, vy, vz = cx_ - ax, cy - ay, cz_ - az
        nx, ny, nz = uy * vz - uz * vy, uz * vx - ux * vz, ux * vy - uy * vx
        length = (nx * nx + ny * ny + nz * nz) ** 0.5 or 1.0
        face_normals.append((nx / length, ny / length, nz / length))
        for idx in (a, b, c):
            normals[idx][0] += nx / length
            normals[idx][1] += ny / length
            normals[idx][2] += nz / length
    for n in normals:
        length = (n[0] ** 2 + n[1] ** 2 + n[2] ** 2) ** 0.5 or 1.0
        n[0] /= length
        n[1] /= length
        n[2] /= length

    # Group triangles into height bands so the game can give each a colour.
    band_indices = defaultdict(list)
    band_of = {}
    for number, face in enumerate(faces):
        if scheme == "plush":
            # Plush seal zones, in normalised space (x: 0 tail .. 1 head, y: 0 base .. 1 top):
            # 3 = dark accents (nose, tail flippers), 1 = cream belly, 0 = blue-grey back,
            # 2 = lighter blue-grey flanks.
            ny = face_normals[number][1]
            cx = sum(verts[i][0] for i in face) / 3.0 + 0.5
            cy = sum(verts[i][1] for i in face) / 3.0
            if (cx > 0.93 and 0.12 < cy < 0.48) or cx < 0.10:
                band = 3
            elif ny < -0.25:
                band = 1
            elif ny > 0.30:
                band = 0
            else:
                band = 2
        else:
            y = sum(verts[i][1] for i in face) / 3.0
            band = min(int(y * bands), bands - 1)
        band_of[face] = band
    for face in faces:
        band_indices[band_of[face]].extend(face)

    order = sorted(band_indices)
    submeshes = []
    indices = []
    for band in order:
        start = len(indices)
        indices.extend(band_indices[band])
        submeshes.append((start, len(indices) - start))

    with open(dst, "wb") as f:
        f.write(b"EGGM")
        f.write(struct.pack("<I", 1))
        f.write(struct.pack("<I", len(submeshes)))
        for start, count in submeshes:
            f.write(struct.pack("<II", start, count))
        f.write(struct.pack("<I", len(verts)))
        f.write(struct.pack("<I", len(indices)))
        for v in verts:
            f.write(struct.pack("<3f", *v))
        for n in normals:
            f.write(struct.pack("<3f", *n))
        for i in indices:
            f.write(struct.pack("<I", i))

    print(f"{len(tris)} triangles -> {len(verts)} verts, {len(indices)} indices, "
          f"{len(submeshes)} submeshes, {dst}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
