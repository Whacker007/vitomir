# The sample's files, made from the items' broadsword: each level's glTF brought down to what the 1.1 look draws (its
# triangles, its sockets and one texture), its texture as a 512-square .tga, and its inventory icon drawn from the model,
# 64 x 128 with the artwork in the bottom-left 54 x 96 as 1.1's are, and its hover picture (_R, 54 x 96, a red edge).
#
#   python make_assets.py <the items' assets/weapons/sword_x01 folder> Data      (needs Pillow and NumPy)
import json, struct, sys, os, io
import numpy as np
from PIL import Image

LEVELS = [("rusty", "sword_x01_rusty.glb", "vbswordRustyIcon"), ("plain", "sword_x01.glb", "vbswordPlainIcon"),
          ("fine", "sword_x01_fine.glb", "vbswordFineIcon"), ("exquisite", "sword_x01_exquisite.glb", "vbswordExqIcon")]
TEXTURE = 512
GLTF, JSON_CHUNK, BIN_CHUNK = (int.from_bytes(tag, "little") for tag in (b"glTF", b"JSON", b"BIN\0"))

def read_glb(path):
    data = open(path, "rb").read()
    magic, version, length = struct.unpack_from("<III", data, 0)
    assert magic == GLTF and version == 2, path
    at, gltf, binary = 12, None, b""
    while at < length:
        size, kind = struct.unpack_from("<II", data, at)
        chunk = data[at + 8: at + 8 + size]
        if kind == JSON_CHUNK: gltf = json.loads(chunk)
        elif kind == BIN_CHUNK: binary = chunk
        at += 8 + size
    return gltf, binary

def view(gltf, binary, index):
    v = gltf["bufferViews"][index]
    return binary[v.get("byteOffset", 0): v.get("byteOffset", 0) + v["byteLength"]]

def accessor(gltf, binary, index):
    a = gltf["accessors"][index]
    comps = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}[a["type"]]
    dtype = {5126: np.float32, 5125: np.uint32, 5123: np.uint16, 5121: np.uint8}[a["componentType"]]
    raw = view(gltf, binary, a["bufferView"])
    stride = gltf["bufferViews"][a["bufferView"]].get("byteStride", 0)
    item = np.dtype(dtype).itemsize * comps
    if stride and stride != item:
        rows = [np.frombuffer(raw, dtype, comps, a.get("byteOffset", 0) + i * stride) for i in range(a["count"])]
        return np.array(rows)
    out = np.frombuffer(raw, dtype, a["count"] * comps, a.get("byteOffset", 0))
    return out.reshape(a["count"], comps) if comps > 1 else out

def slim(gltf, binary):
    """The glTF with only what the 1.1 look reads: positions, normals, the first coordinates, the triangles; no pictures."""
    out = {"asset": {"version": "2.0"}, "scene": 0,
           "scenes": gltf["scenes"], "nodes": gltf["nodes"], "meshes": [], "accessors": [], "bufferViews": [],
           "buffers": [], "materials": [{"name": m.get("name", "material")} for m in gltf.get("materials", [{}])]}
    blob = bytearray()
    def put(array, kind, target):
        array = np.ascontiguousarray(array)
        while len(blob) % 4: blob.append(0)
        out["bufferViews"].append({"buffer": 0, "byteOffset": len(blob), "byteLength": array.nbytes, "target": target})
        blob.extend(array.tobytes())
        acc = {"bufferView": len(out["bufferViews"]) - 1, "count": len(array), "type": kind,
               "componentType": 5125 if array.dtype == np.uint32 else 5126}
        if kind == "VEC3": acc["min"], acc["max"] = array.min(0).tolist(), array.max(0).tolist()
        out["accessors"].append(acc)
        return len(out["accessors"]) - 1
    for mesh in gltf["meshes"]:
        prims = []
        for p in mesh["primitives"]:
            a = p["attributes"]
            attrs = {"POSITION": put(accessor(gltf, binary, a["POSITION"]).astype(np.float32), "VEC3", 34962)}
            if "NORMAL" in a: attrs["NORMAL"] = put(accessor(gltf, binary, a["NORMAL"]).astype(np.float32), "VEC3", 34962)
            if "TEXCOORD_0" in a: attrs["TEXCOORD_0"] = put(accessor(gltf, binary, a["TEXCOORD_0"]).astype(np.float32), "VEC2", 34962)
            prim = {"attributes": attrs, "mode": 4}
            if "indices" in p: prim["indices"] = put(accessor(gltf, binary, p["indices"]).astype(np.uint32), "SCALAR", 34963)
            if "material" in p: prim["material"] = p["material"]
            prims.append(prim)
        out["meshes"].append({"name": mesh.get("name", "mesh"), "primitives": prims})
    while len(blob) % 4: blob.append(0)
    out["buffers"] = [{"byteLength": len(blob)}]
    text = json.dumps(out, separators=(",", ":")).encode()
    while len(text) % 4: text += b" "
    total = 12 + 8 + len(text) + 8 + len(blob)
    return (struct.pack("<III", GLTF, 2, total) + struct.pack("<II", len(text), JSON_CHUNK) + text
            + struct.pack("<II", len(blob), BIN_CHUNK) + bytes(blob))

def base_colour(gltf, binary):
    m = gltf["materials"][0]["pbrMetallicRoughness"]["baseColorTexture"]["index"]
    image = gltf["images"][gltf["textures"][m]["source"]]
    return Image.open(io.BytesIO(view(gltf, binary, image["bufferView"]))).convert("RGB")

def mesh_of(gltf, binary):
    p = gltf["meshes"][0]["primitives"][0]
    return (accessor(gltf, binary, p["attributes"]["POSITION"]), accessor(gltf, binary, p["attributes"]["NORMAL"]),
            accessor(gltf, binary, p["attributes"]["TEXCOORD_0"]), accessor(gltf, binary, p["indices"]).reshape(-1, 3))

def icon(gltf, binary, picture):
    """The sword on its flat, point up and to the left as 1.1's icons have it, lit from the upper left, in 54 x 96."""
    pos, nrm, uv, tri = mesh_of(gltf, binary)
    a, b = np.radians(26.3), np.radians(-30)             # 1.1's broadsword icon leans this far off upright, point left
    roll = np.array([[np.cos(b), 0, np.sin(b)], [0, 1, 0], [-np.sin(b), 0, np.cos(b)]])  # the blade turned on its length: its bevels catch the light
    lean = np.array([[np.cos(a), -np.sin(a), 0], [np.sin(a), np.cos(a), 0], [0, 0, 1]])
    turn = lean @ roll
    p = pos @ turn.T
    n = nrm @ turn.T
    S, W, H, M = 4, 54, 96, 1.5
    lo, hi = p[:, :2].min(0), p[:, :2].max(0)
    scale = min((W - 2 * M) / (hi[0] - lo[0]), (H - 2 * M) / (hi[1] - lo[1])) * S
    mid = (lo + hi) / 2
    sx = (p[:, 0] - mid[0]) * scale + W * S / 2
    sy = H * S / 2 - (p[:, 1] - mid[1]) * scale
    depth = np.full((H * S, W * S), -1e9); rgb = np.zeros((H * S, W * S, 3)); cover = np.zeros((H * S, W * S))
    tex = np.asarray(picture, dtype=np.float32) / 255.0
    th, tw = tex.shape[:2]
    light = np.array([-0.45, 0.55, 0.70]); light /= np.linalg.norm(light)
    for t in tri:
        x, y, z = sx[t], sy[t], p[t, 2]
        x0, x1 = int(max(0, np.floor(x.min()))), int(min(W * S - 1, np.ceil(x.max())))
        y0, y1 = int(max(0, np.floor(y.min()))), int(min(H * S - 1, np.ceil(y.max())))
        if x0 > x1 or y0 > y1: continue
        area = (x[1] - x[0]) * (y[2] - y[0]) - (x[2] - x[0]) * (y[1] - y[0])
        if abs(area) < 1e-12: continue
        gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        w0 = ((x[1] - gx) * (y[2] - gy) - (x[2] - gx) * (y[1] - gy)) / area
        w1 = ((x[2] - gx) * (y[0] - gy) - (x[0] - gx) * (y[2] - gy)) / area
        w2 = 1 - w0 - w1
        inside = (w0 >= 0) & (w1 >= 0) & (w2 >= 0)
        if not inside.any(): continue
        zz = w0 * z[0] + w1 * z[1] + w2 * z[2]
        sub = depth[y0:y1 + 1, x0:x1 + 1]
        nearer = inside & (zz > sub)
        if not nearer.any(): continue
        u = w0 * uv[t[0], 0] + w1 * uv[t[1], 0] + w2 * uv[t[2], 0]
        v = w0 * uv[t[0], 1] + w1 * uv[t[1], 1] + w2 * uv[t[2], 1]
        colour = tex[np.clip((v * th).astype(int), 0, th - 1), np.clip((u * tw).astype(int), 0, tw - 1)]
        nn = w0[..., None] * n[t[0]] + w1[..., None] * n[t[1]] + w2[..., None] * n[t[2]]
        nn /= np.maximum(np.linalg.norm(nn, axis=-1, keepdims=True), 1e-9)
        lit = 0.25 + 0.75 * np.clip(nn @ light, 0, 1) + 0.5 * np.clip(nn @ light, 0, 1) ** 16
        sub[nearer] = zz[nearer]
        rgb[y0:y1 + 1, x0:x1 + 1][nearer] = np.clip(colour[nearer] * lit[nearer][:, None], 0, 1)
        cover[y0:y1 + 1, x0:x1 + 1][nearer] = 1
    small = rgb.reshape(H, S, W, S, 3).mean((1, 3)); alpha = cover.reshape(H, S, W, S).mean((1, 3))
    small = np.where(alpha[..., None] > 0, small / np.maximum(alpha[..., None], 1e-9), 0)
    art = np.zeros((H, W, 4), np.uint8)
    art[..., :3] = (small * 255).round().astype(np.uint8)
    art[..., 3] = np.where(alpha >= 0.5, 255, 0)
    art[art[..., 3] == 0, :3] = 0
    whole = np.zeros((128, 64, 4), np.uint8); whole[128 - H:, :W] = art             # bottom left, as 1.1's are
    hover = art.copy()
    solid = art[..., 3] > 0
    edge = np.zeros_like(solid)
    edge[1:] |= solid[:-1]; edge[:-1] |= solid[1:]; edge[:, 1:] |= solid[:, :-1]; edge[:, :-1] |= solid[:, 1:]
    edge &= ~solid
    hover[edge] = (255, 0, 0, 255)
    return Image.fromarray(whole, "RGBA"), Image.fromarray(hover, "RGBA")

def main(source, data):
    models, materials, icons = (os.path.join(data, *p) for p in (("3d", "models"), ("3d", "materials"), ("ui", "Icons")))
    for d in (models, materials, icons): os.makedirs(d, exist_ok=True)
    for level, file, icon_name in LEVELS:
        gltf, binary = read_glb(os.path.join(source, file))
        stem = f"vbsword_{level}"
        open(os.path.join(models, stem + ".glb"), "wb").write(slim(gltf, binary))
        picture = base_colour(gltf, binary)
        picture.resize((TEXTURE, TEXTURE), Image.LANCZOS).save(os.path.join(materials, stem + ".tga"))
        whole, hover = icon(gltf, binary, picture.resize((1024, 1024), Image.LANCZOS))
        whole.save(os.path.join(icons, icon_name + ".tga")); hover.save(os.path.join(icons, icon_name + "_R.tga"))
        print(stem, "made")

if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
