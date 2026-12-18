"""Bake the exported koi at FollowGlaze(0) into bowl UVs. Run after a fresh scene export."""
import json
import struct
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.spatial.transform import Rotation


ART = Path(__file__).resolve().parent
ASSETS = ART.parent / "Porcelain" / "Assets"
SIZE, RADIUS = 4096, .298
SIN, COS = np.sin(np.deg2rad(41)), np.cos(np.deg2rad(41))
REST = {"KoiChest": (0, 23), "KoiFlank": (0, -9), "KoiWaist": (0, -17),
        "KoiStalk": (0, -11), "KoiTail": (0, -5), "KoiFinL": (-43, 0),
        "KoiFinR": (43, 0)}


def read_scene(reverse=False):
    data = (ASSETS / "StreamingAssets/SpatialAdapterExport/Assets/Scenes/SampleScene.unity.glb").read_bytes()
    size = struct.unpack_from("<I", data, 12)[0]
    scene = json.loads(data[20:20 + size])
    buffer = memoryview(data)[28 + size:]
    nodes = scene["nodes"]
    koi = next(n for n in nodes if n["name"] == "Koi")

    def read(index):
        item = scene["accessors"][index]
        view = scene["bufferViews"][item["bufferView"]]
        dtype = np.dtype({5126: "<f4", 5125: "<u4", 5123: "<u2"}[item["componentType"]])
        dim = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}[item["type"]]
        return np.ndarray((item["count"], dim), dtype, buffer,
                          offset=view.get("byteOffset", 0) + item.get("byteOffset", 0),
                          strides=(view.get("byteStride", dim*dtype.itemsize), dtype.itemsize))

    def walk(index, orient, origin):
        node = nodes[index]
        # SpatialAdapter reverses Unity Z and stores the texture origin at the top left.
        origin = origin + orient.apply(np.array(node.get("translation", [0, 0, 0])) * [1, 1, -1])
        pitch, yaw = REST.get(node["name"], (0,0))
        orient = orient * Rotation.from_euler("xy", (pitch,-yaw if reverse else yaw), degrees=True)
        if "mesh" in node:
            for mesh in scene["meshes"][node["mesh"]]["primitives"]:
                faces = read(mesh["indices"]).reshape(-1, 3)
                attr = mesh["attributes"]
                xyz = orient.apply(read(attr["POSITION"]) * [1, 1, -1]) + origin
                scale = [.389, .378, .388*.56]
                x, y, z = (xyz * scale).T
                vertices = np.column_stack([x + .002, -.106 - z, y - .006])
                normals = orient.apply(read(attr["NORMAL"]) * [1, 1, -1]) / scale
                if reverse:
                    vertices[:,0] *= -1
                    vertices[:,1] = -.212 - vertices[:,1]
                    normals[:,(0,2)] *= -1
                normals /= np.maximum(1e-8, np.linalg.norm(normals, axis=1, keepdims=True))
                incidence = np.abs(normals[:, 1]*COS + normals[:, 2]*SIN)
                yield node["name"], vertices, read(attr["TEXCOORD_0"]), faces, incidence
        for child in node.get("children", []):
            yield from walk(child, orient, origin)

    for child in koi["children"]:
        yield from walk(child, Rotation.identity(), np.zeros(3))


def height(x, z):
    r2 = (x*x + z*z) / RADIUS**2
    return .148 * (.72*r2 + .28*r2**2 - 1)


def bake(reverse=False):
    atlas = np.asarray(Image.open(ASSETS / "Art/KoiInk.png").convert("RGB"))
    # Restrict the depth buffer to the painted zone, leaving the lotus and leaves outside.
    left, top = 640, 1248
    depth = np.full((1440, 2816), np.inf, np.float32)
    paint = np.zeros((*depth.shape, 4), np.uint8)
    unit = 2*RADIUS / SIZE
    gx = (np.arange(depth.shape[1]) + .5 + left - SIZE/2) * unit
    gz = (SIZE/2 - top - np.arange(depth.shape[0])[:, None] - .5) * unit
    # The left-facing pigment shares the curved blanking surface, 0.72 mm above the inner wall.
    lift = .00072 if reverse else 0
    r2 = (gx*gx+gz*gz)/RADIUS**2
    slope = .148/RADIUS**2*(1.44 + 1.12*r2)
    rise = lift / np.sqrt(1 + slope*slope*r2*RADIUS**2)
    grid_x = gx*(1 - slope*rise)
    gy = COS * (height(gx, gz)+rise) + SIN * gz*(1-slope*rise)
    count = 0
    for name, vertices, uv, faces, incidence in read_scene(reverse):
        count += len(faces)
        if name.endswith("Gold"):
            continue
        x, y, z = vertices.T
        screen = COS*y + SIN*z
        distance = COS*z - SIN*y
        # Solve the orthographic ray / bowl intersection for raster bounds.
        w = z.copy()
        for _ in range(6):
            slope = .148*w/RADIUS**2 * (1.44 + 1.12*(x*x+w*w)/RADIUS**2)
            w += (screen - COS*height(x, w) - SIN*w)/(COS*slope + SIN)
        assert np.max(np.abs(COS*height(x, w) + SIN*w - screen)) < 1e-6
        assert gx[0] < x.min() and x.max() < gx[-1] and gz[-1, 0] < w.min() and w.max() < gz[0, 0]
        # A curved bowl makes straight triangle edges bend in UV. Evaluate actual screen
        # coordinates per texel instead of interpolating between the projected UV corners.
        px, py = (x-gx[0])/unit, (gz[0, 0]-w)/unit
        lo = np.floor(np.stack((px, py), 1)[faces].min(1)).astype(int)
        hi = np.ceil(np.stack((px, py), 1)[faces].max(1)).astype(int)
        for (a, b, c), (x0, y0), (x1, y1) in zip(faces, lo, hi):
            dx, dy = x[b]-x[a], screen[b]-screen[a]
            ex, ey = x[c]-x[a], screen[c]-screen[a]
            det = dx*ey - ex*dy
            if abs(det) < 1e-13:
                continue
            ys = slice(max(0, y0-19), y1+14)
            xs = slice(max(0, x0-6), x1+7)
            xx, yy = grid_x[ys,xs]-x[a], gy[ys, xs]-screen[a]
            u = (xx*ey - yy*ex)/det
            v = (dx*yy - dy*xx)/det
            d = distance[a] + u*(distance[b]-distance[a]) + v*(distance[c]-distance[a])
            hit = (u >= 0) & (v >= 0) & (u+v <= 1) & (d < depth[ys, xs])
            if not hit.any():
                continue
            depth[ys, xs][hit] = d[hit]
            tex = uv[a] + u[hit, None]*(uv[b]-uv[a]) + v[hit, None]*(uv[c]-uv[a])
            i, j = (tex * [2048, 1024]).astype(int).T
            color = atlas[j % 1024, i % 2048]
            # Accumulate cobalt at grazing angles to keep the white belly legible on glaze.
            weight = incidence[a] + u[hit]*(incidence[b]-incidence[a]) + v[hit]*(incidence[c]-incidence[a])
            edge = (1 - np.clip(weight, 0, 1))**1.55
            paint[ys, xs][hit, :3] = color * (1 - edge[:, None]*[.62, .43, .18])
            paint[ys, xs][hit, 3] = 255
    assert np.isfinite(depth).sum() > 1_000_000
    # Check the near iris on the visible side.
    ix, iy = np.argmin(abs(gx-(-.14654 if reverse else .14654))), np.argmin(abs(gz-.05239))
    assert paint[iy, ix, 3] and paint[iy, ix, 0] < 64, "Check the pose / UV handedness"
    frame = Image.new("RGBA", (SIZE//2, SIZE//2))
    frame.paste(Image.fromarray(paint).resize((1408, 720), Image.Resampling.LANCZOS), (left//2, top//2))
    frame.save(ART / ("KoiWest.png" if reverse else "KoiStamp.png"))
    row, col = np.nonzero(paint[:, :, 3])
    print(f"{count} triangles, ink x={gx[col.min()]:.5f}..{gx[col.max()]:.5f}, "
          f"z={gz[row.max(),0]:.5f}..{gz[row.min(),0]:.5f}")


if __name__ == "__main__":
    bake()
    bake(True)
