"""Puts all pictures of one person's moves into one small file, for Folk.cs. Reads the .mesh files that realtime.export wrote.

int32 count of colors, then 12 bytes each; int32 count of pictures, then each: a byte and that many letters of its name, and two models, the
second for far away. A model: int32 corners, triangles, edges; a corner is 3 int16 (1/8000 m), 3 int8 for its normal, a byte for its lift (1/255 of .05 m) and
one for its color; three uint16 for a triangle; an edge is 2 uint16 (corners, whose places it takes) and the normals of its two sides. All of it gzipped."""
import gzip
import struct

import numpy as np

from kit import MATERIALS


def read(path):
    """Corners with the three colors of each, triangles and edges."""
    d = open(path, "rb").read()
    v, i, e = struct.unpack("<3i", d[:12])
    c = np.frombuffer(d, np.dtype([("p", "<f4", 3), ("n", "<i2", 4), ("m", "<i4")]), v, 36)
    at = 36 + v * 24
    names = d[at + i * 4 + e * 64 + 4:].decode().split("\n")
    colors = [b"".join(bytes.fromhex(h[1:]) + b"\xff" for h in (MATERIALS[w[1]] if len(w) == 2 else w[1:])) for w in map(str.split, names)]
    return c, [colors[m] for m in c["m"]], np.frombuffer(d, "<i4", i, at), np.frombuffer(d, "<f4", e * 16, at + i * 4).reshape(-1, 16)


def pack(out, pictures):
    """pictures: name, file of the model, file of the one for far away."""
    colors, body = {}, b""
    for name, *files in pictures:
        body += bytes([len(name)]) + name.encode()
        for f in files:
            c, own, tris, edges = read(f)
            p = np.round(c["p"] * 8000).astype("<i2")
            n = np.round(c["n"][:, :3] / 32767 * 127).astype("i1")
            rows = np.concatenate([p.view("u1").reshape(-1, 6), n.view("u1"), np.clip(np.round(c["n"][:, 3:] / 32767 * 255), 0, 255).astype("u1"),
                                   np.array([[colors.setdefault(x, len(colors))] for x in own], "u1")], 1)
            at = {tuple(q): i for i, q in enumerate(p.tolist())}
            ends = [[at[tuple(q)] for q in np.round(edges[:, k:k + 3] * 8000).astype("i2").tolist()] for k in (0, 3)]
            body += struct.pack("<3i", len(c), len(tris) // 3, len(edges)) + rows.tobytes() + tris.astype("<u2").tobytes()
            body += np.concatenate([np.array(ends, "<u2").T.copy().view("u1").reshape(-1, 4), np.round(edges[:, 6:12] * 127).astype("i1").view("u1")], 1).tobytes()
    with open(out, "wb") as f:
        f.write(gzip.compress(struct.pack("<i", len(colors)) + b"".join(colors) + struct.pack("<i", len(pictures)) + body, 9, mtime=0))
    print("PEOPLE", out, len(pictures), "pictures")
