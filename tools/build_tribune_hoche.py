#!/usr/bin/env python3
"""
Builds a clean, smooth, stylized 1990s-animation 3D character mesh (TribuneHoche.obj/.mtl/.tdcad)
with flat-matched cel colors and modular swappable 2D facial expression regions (eyes, nose, mouth)
mounted flush on a smooth 3D head.

Pure Python 3 + Pillow (2x supersampled 2D artwork).
All coordinates follow TDCAD Human-Scale Real-World Meters (+Y up, soles at Y=0, +Z forward, +X left).
"""

from __future__ import annotations

import math
from pathlib import Path
from typing import Dict, List, Tuple
from PIL import Image, ImageDraw

REPO_ROOT = Path(__file__).resolve().parents[1]
OUT_DIR = REPO_ROOT / "models" / "Characters" / "Tribune Hoche"

# Master turnaround proportions (based on 1024x768 sheet, scaled to 1.80 m crown height)
Y_SOLE_PX = 624.0
Y_CROWN_PX = 140.0
SCALE_M_PER_PX = 1.80 / (Y_SOLE_PX - Y_CROWN_PX)  # ~0.003719008 m/px

# Clean flat-matched 1990s animation color palette sampled directly from the reference image
PALETTE = {
    "skin":       (238, 178, 142),  # #EEB28E
    "skin_shade": (212, 148, 114),  # #D49472
    "skin_deep":  (184, 120,  90),  # #B8785A
    "eye_bag":    (158, 112, 116),  # #9E7074 (sunken violet-brown under-eye shadow)
    "eye_bag_dk": (122,  82,  88),  # #7A5258
    "sclera":     (248, 246, 242),  # #F8F6F2
    "ink":        ( 16,  14,  15),  # #100E0F
    "ink_soft":   ( 62,  42,  34),  # #3E2A22 (interior crease lines)
    "fabric":     ( 24,  24,  26),  # #18181A (tank top & briefs)
    "fabric_hi":  ( 42,  42,  46),  # #2A2A2E (subtle cloth fold highlights)
    "fabric_dk":  ( 12,  12,  14),  # #0C0C0E
    "hair":       ( 14,  13,  15),  # #0E0D0F
    "mouth_in":   ( 44,  18,  22),  # #2C1216
    "tongue":     (178,  78,  82),  # #B24E52
    "teeth":      (245, 242, 236),  # #F5F2EC
}

Vec3 = Tuple[float, float, float]
Vec2 = Tuple[float, float]


# ---------------------------------------------------------------------------
# Vector & spline helpers
# ---------------------------------------------------------------------------

def v_add(a: Vec3, b: Vec3) -> Vec3:
    return (a[0] + b[0], a[1] + b[1], a[2] + b[2])


def v_sub(a: Vec3, b: Vec3) -> Vec3:
    return (a[0] - b[0], a[1] - b[1], a[2] - b[2])


def v_mul(a: Vec3, s: float) -> Vec3:
    return (a[0] * s, a[1] * s, a[2] * s)


def v_dot(a: Vec3, b: Vec3) -> float:
    return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]


def v_cross(a: Vec3, b: Vec3) -> Vec3:
    return (
        a[1] * b[2] - a[2] * b[1],
        a[2] * b[0] - a[0] * b[2],
        a[0] * b[1] - a[1] * b[0],
    )


def v_norm(a: Vec3) -> Vec3:
    l2 = a[0] * a[0] + a[1] * a[1] + a[2] * a[2]
    if l2 < 1e-14:
        return (0.0, 1.0, 0.0)
    inv = 1.0 / math.sqrt(l2)
    return (a[0] * inv, a[1] * inv, a[2] * inv)


def clamp(v: float, lo: float, hi: float) -> float:
    return lo if v < lo else (hi if v > hi else v)


def smoothstep(edge0: float, edge1: float, x: float) -> float:
    t = clamp((x - edge0) / (edge1 - edge0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def lerp(a: float, b: float, t: float) -> float:
    return a + (b - a) * t


def sample_smooth(knots: List[Tuple[float, float]], x: float) -> float:
    if x <= knots[0][0]:
        return knots[0][1]
    if x >= knots[-1][0]:
        return knots[-1][1]
    for i in range(len(knots) - 1):
        x0, y0 = knots[i]
        x1, y1 = knots[i + 1]
        if x0 <= x <= x1:
            t = (x - x0) / max(x1 - x0, 1e-9)
            t = 0.5 - 0.5 * math.cos(t * math.pi)
            return y0 + (y1 - y0) * t
    return knots[-1][1]


def py_to_y(py: float) -> float:
    return (Y_SOLE_PX - py) * SCALE_M_PER_PX


# ---------------------------------------------------------------------------
# Mesh container with position-welded smooth vertex normals
# ---------------------------------------------------------------------------

class MeshBuilder:
    def __init__(self) -> None:
        self.positions: List[Vec3] = []
        self.uvs: List[Vec2] = []
        self.normals: List[Vec3] = []
        self.tris: List[Tuple[int, int, int, str, str]] = []

    def add_vertex(self, p: Vec3, uv: Vec2) -> int:
        idx = len(self.positions)
        self.positions.append(p)
        self.uvs.append(uv)
        self.normals.append((0.0, 1.0, 0.0))
        return idx

    def add_tri(self, i0: int, i1: int, i2: int, group: str, material: str) -> None:
        p0, p1, p2 = self.positions[i0], self.positions[i1], self.positions[i2]
        c = v_cross(v_sub(p1, p0), v_sub(p2, p0))
        if v_dot(c, c) < 1e-18:
            return
        self.tris.append((i0, i1, i2, group, material))

    def add_grid(
        self,
        grid_indices: List[List[int]],
        group: str,
        material: str,
        flip: bool = False,
    ) -> None:
        rows = len(grid_indices)
        cols = len(grid_indices[0])
        for r in range(rows - 1):
            for c in range(cols - 1):
                a = grid_indices[r][c]
                b = grid_indices[r][c + 1]
                d = grid_indices[r + 1][c]
                e = grid_indices[r + 1][c + 1]
                if not flip:
                    self.add_tri(a, b, e, group, material)
                    self.add_tri(a, e, d, group, material)
                else:
                    self.add_tri(a, e, b, group, material)
                    self.add_tri(a, d, e, group, material)

    def finalize_smooth_normals(self) -> None:
        """Averages normals by quantized 3D position so boundaries between swappable face materials stay C1 smooth."""
        accum: Dict[Tuple[int, int, int], Vec3] = {}
        for i0, i1, i2, _, _ in self.tris:
            p0, p1, p2 = self.positions[i0], self.positions[i1], self.positions[i2]
            fn = v_cross(v_sub(p1, p0), v_sub(p2, p0))
            for idx in (i0, i1, i2):
                px, py, pz = self.positions[idx]
                key = (round(px * 10000), round(py * 10000), round(pz * 10000))
                prev = accum.get(key)
                accum[key] = fn if prev is None else v_add(prev, fn)

        for idx, p in enumerate(self.positions):
            key = (round(p[0] * 10000), round(p[1] * 10000), round(p[2] * 10000))
            n = accum.get(key)
            self.normals[idx] = v_norm(n) if n is not None else (0.0, 1.0, 0.0)


# ---------------------------------------------------------------------------
# Smooth Stylized 1990s Anatomy
# ---------------------------------------------------------------------------

def _build_monotonic_knots(start: float, end: float, count: int) -> List[float]:
    return [lerp(start, end, i / (count - 1)) for i in range(count)]


def build_head_with_modular_face(mb: MeshBuilder) -> None:
    """
    Smooth stylized head with ONLY major anatomical protrusions (domed cranium, clean localized hooked nose,
    forward-jutting pointed chin, and smooth ears).
    The front face is cleanly partitioned into three flush, swappable 2D material regions:
      - hoche_face_eyes  (py in [148..176], front az +/-50 deg)
      - hoche_face_nose  (py in [176..184], front az +/-20 deg)
      - hoche_face_mouth (py in [184..201], front az +/-45 deg)
    All region boundary vertices share exact 3D positions so normals are completely seamless!
    """
    # Exact row breakpoints so every region edge lands cleanly on a vertex ring
    py_rows: List[float] = []
    # Crown dome [140..148]
    py_rows.extend(_build_monotonic_knots(140.0, 148.0, 7)[:-1])
    # Eyes region [148..176]
    r_eyes_top = len(py_rows)
    py_rows.extend(_build_monotonic_knots(148.0, 176.0, 15)[:-1])
    # Nose region [176..184]
    r_nose_top = len(py_rows)
    py_rows.extend(_build_monotonic_knots(176.0, 184.0, 7)[:-1])
    # Mouth region [184..201]
    r_mouth_top = len(py_rows)
    py_rows.extend(_build_monotonic_knots(184.0, 201.0, 11)[:-1])
    # Chin cap [201..207]
    r_mouth_bot = len(py_rows)
    py_rows.extend(_build_monotonic_knots(201.0, 207.2, 6))

    # 64 columns wrapping around Y: c=0 -> -Z (0 rad), c=32 -> +Z (pi rad), c=64 -> -Z (2*pi)
    n_cols = 64
    c_eyes_min, c_eyes_max = 32 - 9, 32 + 9    # +/- 50.6 deg
    c_nose_min, c_nose_max = 32 - 4, 32 + 4    # +/- 22.5 deg
    c_mouth_min, c_mouth_max = 32 - 8, 32 + 8  # +/- 45.0 deg

    # Very few, smooth profile knots -> completely wrinkle-free cranium & face!
    head_half_w_px = [
        (140.0, 0.0),
        (143.0, 17.0),
        (149.0, 25.5),
        (160.0, 28.5),  # broad forehead / temples
        (174.0, 27.0),  # smooth cheeks
        (188.0, 22.0),  # tapering jaw
        (198.0, 14.5),
        (204.5, 7.5),   # pointed chin
        (207.2, 0.0),
    ]
    head_z_front_px = [
        (140.0, 28.0),
        (145.0, 46.0),
        (156.0, 58.5),  # smooth sloped forehead / brow plane
        (172.0, 61.5),  # front face plane
        (188.0, 62.5),  # upper lip / muzzle forward tilt
        (200.0, 65.5),  # smooth jutting pointed chin
        (205.0, 59.0),
        (207.2, 42.0),
    ]
    head_z_back_px = [
        (140.0, 28.0),
        (145.0, 4.0),
        (158.0, -6.5),  # rounded occiput
        (178.0, -3.5),
        (194.0, 6.0),
        (203.0, 20.0),
        (207.2, 42.0),
    ]

    # Precompute 3D vertex positions cleanly
    pos_grid: List[List[Vec3]] = []
    for py in py_rows:
        y = py_to_y(py)
        rx = sample_smooth(head_half_w_px, py) * SCALE_M_PER_PX
        zf = sample_smooth(head_z_front_px, py) * SCALE_M_PER_PX
        zb = sample_smooth(head_z_back_px, py) * SCALE_M_PER_PX
        zc = 0.5 * (zf + zb)
        rz = 0.5 * (zf - zb)

        # Single smooth localized hooked nose protrusion (py in [164..184], centered at py~177)
        nose_v = 0.0
        if 164.0 <= py <= 184.0:
            if py <= 178.5:
                t_n = (py - 164.0) / (178.5 - 164.0)
                nose_v = 0.5 - 0.5 * math.cos(t_n * math.pi)
            else:
                t_n = (py - 178.5) / (184.0 - 178.5)
                nose_v = 0.5 + 0.5 * math.cos(t_n * math.pi)

        row_pos: List[Vec3] = []
        for c in range(n_cols + 1):
            theta = (c / n_cols) * 2.0 * math.pi
            sin_t = math.sin(theta)
            cos_t = math.cos(theta)
            x = rx * sin_t
            z = zc - rz * cos_t  # +1 front at theta=pi

            if -cos_t > 0.2 and nose_v > 0.0:
                ang_from_front = abs(theta - math.pi)
                if ang_from_front < 0.36:
                    # Smooth bell curve across nose width -> sharp cartoon hook without wrinkling cheeks!
                    u_n = ang_from_front / 0.36
                    nose_h = (0.5 + 0.5 * math.cos(u_n * math.pi)) ** 1.3
                    z += 0.028 * nose_v * nose_h

            row_pos.append((x, y, z))
        pos_grid.append(row_pos)

    def region_for_quad(r: int, c: int) -> Tuple[str, str]:
        if r_eyes_top <= r < r_nose_top and c_eyes_min <= c < c_eyes_max:
            return ("face_eyes", "hoche_face_eyes")
        if r_nose_top <= r < r_mouth_top and c_nose_min <= c < c_nose_max:
            return ("face_nose", "hoche_face_nose")
        if r_mouth_top <= r < r_mouth_bot and c_mouth_min <= c < c_mouth_max:
            return ("face_mouth", "hoche_face_mouth")
        return ("head", "hoche_skin")

    def uv_for_vertex(r: int, c: int, region: str) -> Vec2:
        if region == "face_eyes":
            # theta c increases from c_eyes_min (+X, viewer right) -> c_eyes_max (-X, viewer left)
            # so u goes 1.0 at c_eyes_min to 0.0 at c_eyes_max!
            u = 1.0 - (c - c_eyes_min) / (c_eyes_max - c_eyes_min)
            v = 1.0 - (r - r_eyes_top) / (r_nose_top - r_eyes_top)
            return (clamp(u, 0.0, 1.0), clamp(v, 0.0, 1.0))
        if region == "face_nose":
            u = 1.0 - (c - c_nose_min) / (c_nose_max - c_nose_min)
            v = 1.0 - (r - r_nose_top) / (r_mouth_top - r_nose_top)
            return (clamp(u, 0.0, 1.0), clamp(v, 0.0, 1.0))
        if region == "face_mouth":
            u = 1.0 - (c - c_mouth_min) / (c_mouth_max - c_mouth_min)
            v = 1.0 - (r - r_mouth_top) / (r_mouth_bot - r_mouth_top)
            return (clamp(u, 0.0, 1.0), clamp(v, 0.0, 1.0))
        return (0.5, 0.5)

    # Emit triangles grouped cleanly by material with region-local UVs and shared 3D vertex positions
    vert_cache: Dict[Tuple[int, int, str], int] = {}

    def get_vert(r: int, c: int, region: str) -> int:
        key = (r, c, region)
        existing = vert_cache.get(key)
        if existing is not None:
            return existing
        idx = mb.add_vertex(pos_grid[r][c], uv_for_vertex(r, c, region))
        vert_cache[key] = idx
        return idx

    for r in range(len(py_rows) - 1):
        for c in range(n_cols):
            grp, mat = region_for_quad(r, c)
            a = get_vert(r, c, grp)
            b = get_vert(r, c + 1, grp)
            d = get_vert(r + 1, c, grp)
            e = get_vert(r + 1, c + 1, grp)
            mb.add_tri(a, b, e, grp, mat)
            mb.add_tri(a, e, d, grp, mat)

    # Smooth stylized ears at temples (+X left and -X right)
    for side in (1.0, -1.0):
        n_rings, n_seg = 7, 14
        ear_grid: List[List[int]] = []
        for ri in range(n_rings):
            tr = ri / (n_rings - 1)
            row_v: List[int] = []
            depth = math.sin(tr * math.pi * 0.5)
            rx_e = 0.009 * math.sin((1.0 - tr * 0.85) * math.pi * 0.5)
            rz_e = 0.014 * math.sin((1.0 - tr * 0.85) * math.pi * 0.5)
            ry_e = 0.030 * (1.0 - tr * 0.55)
            cx = side * (0.092 + 0.014 * depth)
            cy = py_to_y(177.0) + 0.002 * depth
            cz = 0.114 - 0.010 * depth
            for si in range(n_seg + 1):
                ang = (si / n_seg) * 2.0 * math.pi
                px_e = cx + side * rx_e * math.cos(ang) * 0.40
                py_e = cy + ry_e * math.sin(ang)
                pz_e = cz + rz_e * math.cos(ang)
                row_v.append(mb.add_vertex((px_e, py_e, pz_e), (0.5, 0.5)))
            ear_grid.append(row_v)
        mb.add_grid(ear_grid, group="ears", material="hoche_skin", flip=(side < 0))


def _add_hair_spike(
    mb: MeshBuilder,
    root: Vec3,
    mid: Vec3,
    tip: Vec3,
    width_root: float,
    thickness_root: float,
    up_hint: Vec3,
) -> None:
    pts = [
        (root, 1.0, 0.0),
        (v_add(v_mul(root, 0.55), v_mul(mid, 0.45)), 0.85, 0.35),
        (mid, 0.58, 0.65),
        (v_add(v_mul(mid, 0.45), v_mul(tip, 0.55)), 0.28, 0.85),
        (tip, 0.02, 1.0),
    ]
    n_seg = 6
    grid: List[List[int]] = []
    for i, (center, s, vt) in enumerate(pts):
        tang = v_norm(v_sub(pts[i + 1][0], center)) if i < len(pts) - 1 else v_norm(v_sub(center, pts[i - 1][0]))
        right = v_cross(tang, up_hint)
        if v_dot(right, right) < 1e-8:
            right = v_cross(tang, (1.0, 0.0, 0.0))
        right = v_norm(right)
        nrm = v_norm(v_cross(right, tang))
        w = width_root * s
        t = thickness_root * s
        row: List[int] = []
        for k in range(n_seg + 1):
            ang = (k / n_seg) * 2.0 * math.pi
            off = v_add(v_mul(right, math.cos(ang) * w), v_mul(nrm, math.sin(ang) * t))
            row.append(mb.add_vertex(v_add(center, off), (k / n_seg, vt)))
        grid.append(row)
    mb.add_grid(grid, group="hair", material="hoche_hair", flip=False)


def build_hair(mb: MeshBuilder) -> None:
    """Preserves Tribune Hoche's signature horseshoe back/temple spikes and wispy balding crown hairs."""
    cx, cz = 0.0, 0.105

    n_lower = 22
    for i in range(n_lower):
        az = lerp(-92.0, 92.0, i / (n_lower - 1)) * math.pi / 180.0
        dx, dz = math.sin(az), -math.cos(az)
        temple_factor = abs(dx) ** 1.4
        py_root = lerp(156.0, 150.0, temple_factor) + (2.0 if i % 2 == 0 else -1.5)
        y_root = py_to_y(py_root)
        r_skull = lerp(0.088, 0.102, temple_factor)
        root = (cx + dx * r_skull, y_root, cz + dz * 0.125)
        flare_out = lerp(0.028, 0.052, temple_factor) * (0.85 + 0.25 * ((i * 7) % 3) / 2.0)
        dy_tip = lerp(-0.072, -0.022, temple_factor) + (0.014 if i % 3 == 0 else -0.008)
        mid = (root[0] + dx * flare_out * 0.62, y_root + dy_tip * 0.45, root[2] + dz * flare_out * 0.55)
        tip = (root[0] + dx * flare_out, y_root + dy_tip, root[2] + dz * flare_out * 0.85)
        _add_hair_spike(mb, root, mid, tip, width_root=0.015, thickness_root=0.007, up_hint=(0.0, 1.0, 0.0))

    n_upper = 14
    for i in range(n_upper):
        az = lerp(-90.0, 90.0, i / (n_upper - 1)) * math.pi / 180.0
        dx, dz = math.sin(az), -math.cos(az)
        temple_factor = abs(dx) ** 1.2
        py_root = lerp(152.0, 146.0, temple_factor)
        y_root = py_to_y(py_root)
        root = (cx + dx * 0.094, y_root, cz + dz * 0.118)
        flare = lerp(0.022, 0.048, temple_factor) * (0.8 + 0.30 * (i % 2))
        dy = lerp(-0.012, 0.036, temple_factor) if (i % 2 == 0 or abs(dx) > 0.65) else -0.025
        mid = (root[0] + dx * flare * 0.55, y_root + dy * 0.55 + 0.005, root[2] + dz * flare * 0.5)
        tip = (root[0] + dx * flare, y_root + dy, root[2] + dz * flare * 0.8)
        _add_hair_spike(mb, root, mid, tip, width_root=0.012, thickness_root=0.0055, up_hint=(0.0, 1.0, 0.0))

    # Back-of-head horseshoe hair backing cap following head_z_back_px + 4mm offset so it never clips inside the skull
    head_half_w_px = [
        (140.0, 0.0), (143.0, 17.0), (149.0, 25.5), (160.0, 28.5),
        (174.0, 27.0), (188.0, 22.0), (198.0, 14.5), (204.5, 7.5), (207.2, 0.0),
    ]
    head_z_front_px = [
        (140.0, 28.0), (145.0, 46.0), (156.0, 58.5), (172.0, 61.5),
        (188.0, 62.5), (200.0, 65.5), (205.0, 59.0), (207.2, 42.0),
    ]
    head_z_back_px = [
        (140.0, 28.0), (145.0, 4.0), (158.0, -6.5), (178.0, -3.5),
        (194.0, 6.0), (203.0, 20.0), (207.2, 42.0),
    ]
    n_cap_r, n_cap_c = 14, 24
    cap_grid: List[List[int]] = []
    for r in range(n_cap_r):
        tr = r / (n_cap_r - 1)
        py = lerp(151.0, 194.0, tr)
        y = py_to_y(py)
        rx = sample_smooth(head_half_w_px, py) * SCALE_M_PER_PX + 0.004
        zf = sample_smooth(head_z_front_px, py) * SCALE_M_PER_PX
        zb = sample_smooth(head_z_back_px, py) * SCALE_M_PER_PX - 0.004
        zc = 0.5 * (zf + zb)
        rz = 0.5 * (zf - zb)
        # Hairline sweeps back behind ears toward lower nape
        max_az = lerp(102.0, 55.0, tr ** 1.3)
        row_c: List[int] = []
        for c in range(n_cap_c + 1):
            az = lerp(-max_az, max_az, c / n_cap_c) * math.pi / 180.0
            sin_a, cos_a = math.sin(az), math.cos(az)
            row_c.append(mb.add_vertex((rx * sin_a, y, zc - rz * cos_a), (c / n_cap_c, 1.0 - tr)))
        cap_grid.append(row_c)
    mb.add_grid(cap_grid, group="hair", material="hoche_hair", flip=False)

    strands = [
        (-0.054, 146.0, 0.092, -0.020, 0.032,  0.004, -0.036, 0.046, -0.008),
        (-0.036, 143.0, 0.102, -0.008, 0.042,  0.006,  0.004, 0.058, -0.010),
        (-0.014, 141.0, 0.104,  0.012, 0.046,  0.002,  0.038, 0.056, -0.014),
        ( 0.012, 141.0, 0.104,  0.022, 0.044, -0.004,  0.050, 0.050, -0.016),
        ( 0.036, 143.0, 0.100,  0.020, 0.036, -0.006,  0.044, 0.042, -0.018),
        (-0.024, 144.0, 0.072, -0.006, 0.038, -0.014,  0.018, 0.046, -0.034),
        ( 0.022, 144.0, 0.072,  0.016, 0.038, -0.016,  0.038, 0.044, -0.036),
        (-0.062, 148.5, 0.076, -0.022, 0.024, -0.010, -0.044, 0.034, -0.022),
        ( 0.062, 148.5, 0.076,  0.022, 0.024, -0.010,  0.044, 0.034, -0.022),
    ]
    for rx, rpy, rz, mdx, mdy, mdz, tdx, tdy, tdz in strands:
        ry = py_to_y(rpy)
        _add_hair_spike(
            mb,
            (rx, ry, rz),
            (rx + mdx, ry + mdy, rz + mdz),
            (rx + tdx, ry + tdy, rz + tdz),
            width_root=0.0028,
            thickness_root=0.0022,
            up_hint=(0.0, 0.0, 1.0),
        )


def build_neck_and_torso(mb: MeshBuilder) -> None:
    """
    Smooth forward-craning vulture neck, hunched upper back, narrow gaunt ribcage & waist, and rounded briefs pelvis.
    UV u wraps cleanly around back->right->front->left->back; v maps [0.02..0.98] inside torso_undergarments.png.
    """
    n_rows = 42
    n_cols = 40

    torso_rx_px = [
        (198.0, 12.0),
        (210.0, 12.0),
        (220.0, 24.0),
        (230.0, 44.0),
        (246.0, 39.0),
        (272.0, 32.0),
        (316.0, 27.0),
        (356.0, 33.0),
        (374.0, 29.0),
        (385.0, 12.0),
        (389.0, 0.5),
    ]
    torso_z_front_px = [
        (198.0, 52.0),
        (210.0, 34.0),
        (224.0, 19.0),
        (264.0, 24.5),
        (314.0, 19.0),
        (356.0, 25.5),
        (376.0, 20.0),
        (389.0,  2.0),
    ]
    torso_z_back_px = [
        (198.0, 12.0),
        (210.0, -9.0),
        (228.0, -26.5),
        (252.0, -29.5),  # hunched thoracic curve
        (308.0, -19.5),
        (354.0, -26.0),
        (376.0, -19.0),
        (389.0,  2.0),
    ]

    grid: List[List[int]] = []
    for r in range(n_rows):
        tr = r / (n_rows - 1)
        py = lerp(198.0, 389.0, tr)
        y = py_to_y(py)
        rx = sample_smooth(torso_rx_px, py) * SCALE_M_PER_PX
        zf = sample_smooth(torso_z_front_px, py) * SCALE_M_PER_PX
        zb = sample_smooth(torso_z_back_px, py) * SCALE_M_PER_PX
        zc = 0.5 * (zf + zb)
        rz = 0.5 * (zf - zb)

        row_v: List[int] = []
        for c in range(n_cols + 1):
            tc = c / n_cols
            theta = tc * 2.0 * math.pi  # 0=back(-Z), 0.5pi=+X, pi=front(+Z), 1.5pi=-X
            sin_t, cos_t = math.sin(theta), math.cos(theta)
            sq = 1.0 + 0.08 * (sin_t * sin_t) * (cos_t * cos_t)
            x = rx * sin_t * sq
            z = zc - rz * cos_t
            u = lerp(0.02, 0.98, tc)
            v = lerp(0.98, 0.02, tr)
            row_v.append(mb.add_vertex((x, y, z), (u, v)))
        grid.append(row_v)

    mb.add_grid(grid, group="neck_torso", material="hoche_torso", flip=False)


def build_arms_and_hands(mb: MeshBuilder) -> None:
    """Smooth spindly T-pose arms with subtle deltoid, elbow, wrist, open palm, and 5 sculpted fingers."""
    arm_y_px = [
        (0.10, 232.0),
        (0.20, 233.5),
        (0.35, 234.5),
        (0.55, 235.0),
        (0.62, 235.5),
    ]
    arm_ry_px = [
        (0.10, 12.0),
        (0.16,  9.5),
        (0.28,  7.0),
        (0.35,  7.6),  # subtle elbow
        (0.48,  5.6),
        (0.56,  4.4),  # narrow wrist
        (0.625, 5.2),  # flat palm
    ]

    for side in (1.0, -1.0):
        n_rings, n_seg = 24, 18
        arm_grid: List[List[int]] = []
        for ri in range(n_rings):
            tr = ri / (n_rings - 1)
            dist = lerp(0.095, 0.625, tr)
            x = side * dist
            cy = py_to_y(sample_smooth(arm_y_px, dist))
            ry = sample_smooth(arm_ry_px, dist) * SCALE_M_PER_PX
            palm_flat = smoothstep(0.54, 0.625, dist)
            rz = ry * lerp(0.95, 1.42, palm_flat)
            ry_eff = ry * lerp(1.0, 0.52, palm_flat)
            cz = -0.010 * math.exp(-(((dist - 0.35) / 0.12) ** 2)) + 0.008 * palm_flat

            row_a: List[int] = []
            for si in range(n_seg + 1):
                ang = (si / n_seg) * 2.0 * math.pi
                row_a.append(mb.add_vertex((x, cy + ry_eff * math.cos(ang), cz + rz * math.sin(ang)), (0.5, 0.5)))
            arm_grid.append(row_a)

        mb.add_grid(arm_grid, group="arms_hands", material="hoche_skin", flip=(side < 0))

        fingers = [
            (0.585, -0.005,  0.022, 0.72, -0.14,  0.68, 0.056, 0.0072),
            (0.620,  0.001,  0.019, 0.98, -0.04,  0.14, 0.082, 0.0058),
            (0.622,  0.001,  0.006, 0.99, -0.03,  0.03, 0.092, 0.0060),
            (0.620,  0.000, -0.007, 0.99, -0.04, -0.07, 0.084, 0.0056),
            (0.616, -0.001, -0.020, 0.97, -0.05, -0.18, 0.068, 0.0048),
        ]
        y_palm = py_to_y(235.5)
        for sx, syo, szo, dx, dy, dz, flen, r_base in fingers:
            d = v_norm((side * dx, dy, dz))
            side_v = v_norm(v_cross(d, (0.0, 1.0, 0.0)))
            up_v = v_norm(v_cross(side_v, d))
            f_grid: List[List[int]] = []
            for r in range(6):
                t = r / 5.0
                center = (
                    side * sx + d[0] * (flen * t),
                    y_palm + syo + d[1] * (flen * t) - 0.004 * (t * t),
                    0.008 + szo + d[2] * (flen * t),
                )
                rad = r_base * math.sqrt(max(0.05, 1.0 - 0.88 * (t ** 2.2)))
                row_f: List[int] = []
                for k in range(9):
                    ang = (k / 8.0) * 2.0 * math.pi
                    off = v_add(v_mul(side_v, math.cos(ang) * rad), v_mul(up_v, math.sin(ang) * rad * 0.85))
                    row_f.append(mb.add_vertex(v_add(center, off), (0.5, 0.5)))
                f_grid.append(row_f)
            mb.add_grid(f_grid, group="arms_hands", material="hoche_skin", flip=False)


def build_legs(mb: MeshBuilder) -> None:
    """
    Smooth spindly thighs, bony angular knees, sharp backward-flaring calves, and slim ankles blending smoothly into feet.
    Top hip collar (py < 372) uses black briefs material so legs tuck cleanly into the pelvis briefs with zero seam.
    """
    leg_cx_px = [
        (362.0, 16.0),
        (405.0, 17.5),
        (465.0, 17.5),
        (505.0, 20.0),
        (560.0, 19.0),
        (600.0, 19.0),
    ]
    leg_rx_px = [
        (362.0, 15.0),
        (410.0, 12.8),
        (456.0,  8.8),
        (472.0,  9.6),  # knee condyle
        (505.0, 12.6),  # angular calf width
        (555.0,  6.8),
        (586.0,  6.6),
        (602.0,  7.4),  # smooth ankle socket
    ]
    leg_zf_px = [
        (362.0, 23.0),
        (410.0, 17.0),
        (468.0, 19.0),  # bony kneecap
        (500.0, 11.0),
        (565.0,  7.2),
        (602.0,  8.2),
    ]
    leg_zb_px = [
        (362.0, -23.0),
        (420.0, -14.0),
        (470.0, -10.0),
        (508.0, -22.0),  # dramatic calf protrusion!
        (558.0,  -9.5),
        (602.0,  -9.5),
    ]

    n_rows, n_cols = 46, 28
    py_list = _build_monotonic_knots(362.0, 602.0, n_rows)
    for side in (1.0, -1.0):
        pos_grid: List[List[Vec3]] = []
        for py in py_list:
            y = py_to_y(py)
            cx = side * sample_smooth(leg_cx_px, py) * SCALE_M_PER_PX
            rx = sample_smooth(leg_rx_px, py) * SCALE_M_PER_PX
            zf = sample_smooth(leg_zf_px, py) * SCALE_M_PER_PX
            zb = sample_smooth(leg_zb_px, py) * SCALE_M_PER_PX
            zc = 0.5 * (zf + zb)
            rz = 0.5 * (zf - zb)
            knee_b = math.exp(-((py - 470.0) / 8.0) ** 2)
            calf_b = math.exp(-((py - 508.0) / 11.0) ** 2)

            row_p: List[Vec3] = []
            for c in range(n_cols + 1):
                theta = (c / n_cols) * 2.0 * math.pi
                fwd_x, fwd_z = math.sin(theta), -math.cos(theta)
                lx = cx + rx * fwd_x
                lz = zc + rz * fwd_z
                if fwd_z > 0.25:
                    crest = math.exp(-((abs(fwd_x) / 0.35) ** 2))
                    lz += 0.004 * knee_b * crest + 0.0025 * calf_b * crest
                row_p.append((lx, y, lz))
            pos_grid.append(row_p)

        # Smooth skin legs; upper thighs tuck cleanly inside the rounded briefs pelvis without jagged polygon steps
        for r in range(n_rows - 1):
            for c in range(n_cols):
                a = mb.add_vertex(pos_grid[r][c], (0.5, 0.5))
                b = mb.add_vertex(pos_grid[r][c + 1], (0.5, 0.5))
                d = mb.add_vertex(pos_grid[r + 1][c], (0.5, 0.5))
                e = mb.add_vertex(pos_grid[r + 1][c + 1], (0.5, 0.5))
                mb.add_tri(a, b, e, "legs", "hoche_skin")
                mb.add_tri(a, e, d, "legs", "hoche_skin")


def build_feet(mb: MeshBuilder) -> None:
    """Splayed bare feet resting flat at Y=0.000m with smooth ankle blend and 5 toes."""
    splay = math.radians(22.0)
    cos_y, sin_y = math.cos(splay), math.sin(splay)

    for side in (1.0, -1.0):
        yaw_sin = side * sin_y
        ankle_x = side * (19.0 * SCALE_M_PER_PX)
        ankle_z = -0.004

        def to_world(lx: float, ly: float, lz: float) -> Vec3:
            wx = ankle_x + lx * cos_y + lz * yaw_sin
            wz = ankle_z - lx * yaw_sin + lz * cos_y
            return (wx, max(0.0, ly), wz)

        foot_knots_h = [
            (-0.056, 0.008),
            (-0.036, 0.055),
            (-0.014, 0.095),  # smoothly tucks inside leg ankle at y~0.085m
            ( 0.025, 0.072),
            ( 0.080, 0.046),
            ( 0.130, 0.028),
            ( 0.155, 0.020),
        ]
        foot_knots_w = [
            (-0.056, 0.008),
            (-0.036, 0.022),
            (-0.014, 0.025),
            ( 0.035, 0.032),
            ( 0.095, 0.042),
            ( 0.135, 0.045),
            ( 0.155, 0.041),
        ]
        grid: List[List[int]] = []
        for r in range(20):
            lz = lerp(-0.056, 0.155, r / 19.0)
            h_top = sample_smooth(foot_knots_h, lz)
            w_half = sample_smooth(foot_knots_w, lz)
            row_v: List[int] = []
            for c in range(21):
                ang = (c / 20.0) * 2.0 * math.pi
                sx = math.sin(ang) * w_half
                ca = math.cos(ang)
                if ca >= 0.0:
                    sy = 0.008 + (h_top - 0.008) * (ca ** 0.78)
                else:
                    arch = 0.005 * math.exp(-(((lz - 0.045) / 0.030) ** 2)) if sx * side < 0.0 else 0.0
                    sy = max(0.0, arch + 0.008 * (1.0 + ca))
                row_v.append(mb.add_vertex(to_world(sx, sy, lz), (0.5, 0.5)))
            grid.append(row_v)
        mb.add_grid(grid, group="feet", material="hoche_skin", flip=False)

        toes = [
            (-0.030, 0.045, 0.0112, 0.0098),
            (-0.011, 0.041, 0.0080, 0.0082),
            ( 0.006, 0.036, 0.0074, 0.0078),
            ( 0.021, 0.030, 0.0068, 0.0073),
            ( 0.034, 0.023, 0.0062, 0.0068),
        ]
        for med_off, tlen, rx_t, ry_t in toes:
            toe_grid: List[List[int]] = []
            bx = side * med_off
            bz = 0.146 - abs(med_off) * 0.15
            for r in range(6):
                t = r / 5.0
                rad_scale = math.sqrt(max(0.04, 1.0 - 0.90 * (t ** 2.4)))
                lz = bz + tlen * t
                row_t: List[int] = []
                for c in range(11):
                    ang = (c / 10.0) * 2.0 * math.pi
                    lx = bx + math.sin(ang) * rx_t * rad_scale
                    ca = math.cos(ang)
                    ly = max(0.0, (0.005 + (ry_t * 2.0 - 0.005) * (ca ** 0.75) if ca >= 0 else 0.005 * (1.0 + ca)) * rad_scale)
                    row_t.append(mb.add_vertex(to_world(lx, ly, lz), (0.5, 0.5)))
                toe_grid.append(row_t)
            mb.add_grid(toe_grid, group="feet", material="hoche_skin", flip=False)


# ---------------------------------------------------------------------------
# Crisp 2x-Supersampled 1990s Animated 2D Textures
# ---------------------------------------------------------------------------

def _save_ss(img: Image.Image, target_size: Tuple[int, int], path: Path) -> None:
    out = img.resize(target_size, Image.Resampling.LANCZOS)
    out.save(path, format="PNG")


def _draw_thick_curve(draw: ImageDraw.ImageDraw, pts: List[Tuple[float, float]], widths: List[float], color: Tuple[int, int, int]) -> None:
    """Draws a tapered hand-inked calligraphic cartoon stroke across a list of (x, y) control points."""
    for i in range(len(pts) - 1):
        x0, y0 = pts[i]
        x1, y1 = pts[i + 1]
        w = int(round(0.5 * (widths[i] + widths[i + 1])))
        draw.line([(x0, y0), (x1, y1)], fill=color, width=max(1, w))
        r = max(1.0, widths[i] * 0.5)
        draw.ellipse([x0 - r, y0 - r, x0 + r, y0 + r], fill=color)
    r_end = max(1.0, widths[-1] * 0.5)
    draw.ellipse([pts[-1][0] - r_end, pts[-1][1] - r_end, pts[-1][0] + r_end, pts[-1][1] + r_end], fill=color)


def _draw_eyes_variant(tex_dir: Path, variant: str) -> None:
    # 2048x1024 supersampled -> saved as 1024x512
    # u=0.5 is nose bridge center (x=1024); v=1.0 (y=0) is forehead top (py=148), v=0.0 (y=1024) is bridge bottom (py=176)
    W, H = 2048, 1024
    img = Image.new("RGB", (W, H), PALETTE["skin"])
    d = ImageDraw.Draw(img)

    # Arched forehead worry/frown creases across mid forehead
    for y_crease, span_x in [(175, 420), (245, 340)]:
        pts = [(1024 + dx, y_crease + 34 * ((dx / span_x) ** 2)) for dx in range(-span_x, span_x + 1, 40)]
        _draw_thick_curve(d, pts, [7] * len(pts), PALETTE["ink_soft"])

    # Bold 1990s eyes filling the front brow plane (eyes at x = 1024 +/- 445, y = 660)
    # NOTE on sign `s`:
    #   s = -1 is viewer's LEFT eye (cx = 579): inner corner is +x (toward 1024), outer temple is -x!
    #   s = +1 is viewer's RIGHT eye (cx = 1469): inner corner is -x (toward 1024), outer temple is +x!
    # So (cx - s * dist) ALWAYS moves INWARD toward the nose bridge; (cx + s * dist) ALWAYS moves OUTWARD toward the temples!
    for s in (-1.0, 1.0):
        cx = 1024.0 + s * 445.0
        cy = 670.0

        # Prominent plum-violet sunken eye bag below eye
        bag_poly = [
            (cx - s * 205, cy - 20),
            (cx - s * 105, cy + 205),
            (cx + s * 75,  cy + 250),
            (cx + s * 225, cy + 165),
            (cx + s * 235, cy - 35),
            (cx, cy - 55),
        ]
        d.polygon(bag_poly, fill=PALETTE["eye_bag"])
        crease_pts = [
            (cx - s * 175, cy + 140),
            (cx - s * 40,  cy + 225),
            (cx + s * 125, cy + 232),
            (cx + s * 215, cy + 145),
        ]
        _draw_thick_curve(d, crease_pts, [10, 15, 13, 9], PALETTE["ink_soft"])

        if variant == "scowl":
            # Fierce 1990s V-scowl: INNER nose side is LOW, OUTER temple side is HIGH!
            eye_poly = [
                (cx - s * 195, cy + 20),   # inner top (low!)
                (cx + s * 205, cy - 62),   # outer top (high!)
                (cx + s * 180, cy + 88),   # outer bottom
                (cx - s * 25,  cy + 128),  # bottom center
                (cx - s * 195, cy + 68),   # inner bottom
            ]
            d.polygon(eye_poly, fill=PALETTE["sclera"])
            # Heavy upper dark angry eyelid slash: LOW at inner nose (-s), HIGH at outer temple (+s)
            d.polygon([
                (cx - s * 220, cy + 5),
                (cx + s * 225, cy - 102),
                (cx + s * 202, cy - 42),
                (cx - s * 195, cy + 36),
            ], fill=PALETTE["ink"])
            _draw_thick_curve(
                d,
                [(cx - s * 195, cy + 68), (cx - s * 25, cy + 128), (cx + s * 180, cy + 88), (cx + s * 205, cy - 62)],
                [11, 14, 12, 10],
                PALETTE["ink"],
            )
            px_c, py_c = cx + s * 12, cy + 38
            d.ellipse([px_c - 44, py_c - 48, px_c + 44, py_c + 48], fill=PALETTE["ink"])
            d.ellipse([px_c + 10, py_c - 20, px_c + 24, py_c - 6], fill=PALETTE["sclera"])

            # Thick sharp V-shaped black eyebrow: pinched LOW at nose bridge (-s), flaring HIGH toward temples (+s)!
            brow_pts = [
                (cx - s * 275, cy - 28),
                (cx - s * 80,  cy - 105),
                (cx + s * 115, cy - 205),
                (cx + s * 275, cy - 335),
            ]
            _draw_thick_curve(d, brow_pts, [34, 52, 46, 26], PALETTE["ink"])

        elif variant == "neutral":
            eye_poly = [
                (cx - s * 185, cy - 10),
                (cx + s * 190, cy - 10),
                (cx + s * 170, cy + 108),
                (cx - s * 20,  cy + 124),
                (cx - s * 185, cy + 55),
            ]
            d.polygon(eye_poly, fill=PALETTE["sclera"])
            d.line([(cx - s * 195, cy - 10), (cx + s * 198, cy - 10)], fill=PALETTE["ink"], width=26)
            _draw_thick_curve(d, [(cx - s * 185, cy + 55), (cx - s * 20, cy + 124), (cx + s * 170, cy + 108), (cx + s * 190, cy - 10)], [10, 12, 12, 10], PALETTE["ink"])
            px_c, py_c = cx + s * 8, cy + 46
            d.ellipse([px_c - 40, py_c - 44, px_c + 40, py_c + 44], fill=PALETTE["ink"])
            _draw_thick_curve(d, [(cx - s * 255, cy - 150), (cx, cy - 175), (cx + s * 245, cy - 195)], [26, 40, 30], PALETTE["ink"])

        elif variant == "surprised":
            d.ellipse([cx - 185, cy - 98, cx + 185, cy + 144], fill=PALETTE["sclera"], outline=PALETTE["ink"], width=16)
            px_c, py_c = cx + s * 8, cy + 28
            d.ellipse([px_c - 30, py_c - 32, px_c + 30, py_c + 32], fill=PALETTE["ink"])
            _draw_thick_curve(d, [(cx - s * 245, cy - 285), (cx, cy - 385), (cx + s * 235, cy - 255)], [24, 40, 28], PALETTE["ink"])

    # Vertical furrowed glabella wrinkles between eyebrows
    for sx in (-38, 38):
        d.line([(1024 + sx, 515), (1024 + sx * 0.7, 735)], fill=PALETTE["ink_soft"], width=12)

    out_name = {
        "scowl": "face_eyes_scowl.png",
        "neutral": "face_eyes_neutral.png",
        "surprised": "face_eyes_surprised.png",
    }[variant]
    _save_ss(img, (1024, 512), tex_dir / out_name)


def _draw_nose_texture(tex_dir: Path) -> None:
    W, H = 1024, 512
    img = Image.new("RGB", (W, H), PALETTE["skin"])
    d = ImageDraw.Draw(img)

    d.polygon([(310, 225), (512, 365), (714, 225), (650, 425), (512, 465), (374, 425)], fill=PALETTE["skin_shade"])
    _draw_thick_curve(d, [(355, 240), (425, 355), (512, 380), (599, 355), (669, 240)], [10, 14, 17, 14, 10], PALETTE["ink"])
    d.ellipse([392, 265, 472, 320], fill=PALETTE["ink"])
    d.ellipse([552, 265, 632, 320], fill=PALETTE["ink"])
    _draw_thick_curve(d, [(280, 150), (305, 260), (350, 330)], [8, 10, 7], PALETTE["ink_soft"])
    _draw_thick_curve(d, [(744, 150), (719, 260), (674, 330)], [8, 10, 7], PALETTE["ink_soft"])
    _save_ss(img, (512, 256), tex_dir / "face_nose_default.png")


def _draw_mouth_variant(tex_dir: Path, variant: str) -> None:
    W, H = 2048, 1024
    img = Image.new("RGB", (W, H), PALETTE["skin"])
    d = ImageDraw.Draw(img)

    # Strong gaunt nasolabial cheek folds framing the mouth
    for s in (-1.0, 1.0):
        _draw_thick_curve(
            d,
            [(1024 + s * 310, 75), (1024 + s * 425, 280), (1024 + s * 395, 495), (1024 + s * 305, 650)],
            [9, 13, 12, 7],
            PALETTE["ink_soft"],
        )

    if variant == "frown":
        pts = [
            (635, 455),
            (815, 325),
            (1024, 290),
            (1233, 325),
            (1413, 455),
        ]
        _draw_thick_curve(d, pts, [12, 19, 22, 19, 12], PALETTE["ink"])
        d.line([(610, 415), (660, 488)], fill=PALETTE["ink"], width=12)
        d.line([(1438, 415), (1388, 488)], fill=PALETTE["ink"], width=12)
        _draw_thick_curve(d, [(890, 425), (1024, 448), (1158, 425)], [14, 20, 14], PALETTE["skin_shade"])
        _draw_thick_curve(d, [(910, 775), (1024, 795), (1138, 775)], [9, 12, 9], PALETTE["ink_soft"])

    elif variant == "neutral":
        _draw_thick_curve(d, [(715, 360), (1024, 355), (1333, 360)], [13, 19, 13], PALETTE["ink"])
        d.line([(698, 338), (722, 385)], fill=PALETTE["ink"], width=12)
        d.line([(1350, 338), (1326, 385)], fill=PALETTE["ink"], width=12)
        _draw_thick_curve(d, [(920, 775), (1024, 792), (1128, 775)], [8, 11, 8], PALETTE["ink_soft"])

    elif variant == "shouting":
        mouth_pts = [
            (650, 260), (1024, 220), (1398, 260),
            (1445, 505), (1235, 650), (1024, 670), (813, 650), (603, 505),
        ]
        d.polygon(mouth_pts, fill=PALETTE["mouth_in"], outline=PALETTE["ink"], width=18)
        d.polygon([(710, 265), (1024, 238), (1338, 265), (1318, 348), (730, 348)], fill=PALETTE["teeth"], outline=PALETTE["ink"], width=9)
        d.polygon([(745, 585), (1303, 585), (1235, 642), (813, 642)], fill=PALETTE["teeth"], outline=PALETTE["ink"], width=9)
        d.chord([820, 465, 1228, 648], 180, 360, fill=PALETTE["tongue"], outline=PALETTE["ink"], width=9)
        _draw_thick_curve(d, [(920, 795), (1024, 812), (1128, 795)], [9, 12, 9], PALETTE["ink_soft"])

    out_name = {
        "frown": "face_mouth_frown.png",
        "neutral": "face_mouth_neutral.png",
        "shouting": "face_mouth_shouting.png",
    }[variant]
    _save_ss(img, (1024, 512), tex_dir / out_name)


def _draw_torso_texture(tex_dir: Path) -> None:
    """
    Generates crisp flat-color sleeveless tank top + briefs + collarbone ink lines matching
    build_neck_and_torso() UVs with tailored straps, rounded U-scoop neckline, rounded armholes,
    and smooth curved leg-hole cutouts.
    """
    W, H = 2048, 2048
    img = Image.new("RGB", (W, H), PALETTE["skin"])
    d = ImageDraw.Draw(img)

    def py_to_img_y(py: float) -> float:
        tr = (py - 198.0) / (389.0 - 198.0)
        v = lerp(0.98, 0.02, tr)
        return (1.0 - v) * (H - 1)

    def tc_to_img_x(tc: float) -> float:
        u = lerp(0.02, 0.98, tc)
        return u * (W - 1)

    # Start with clean black fabric below py=218 across waist & briefs so straps wrap naturally over top of shoulders
    y_bot = H - 1
    d.rectangle([0, int(py_to_img_y(218.0)), W, y_bot], fill=PALETTE["fabric"])
    d.rectangle([0, 0, W, int(py_to_img_y(218.0))], fill=PALETTE["skin"])

    # Tailored sleeveless armholes + rounded outer shoulders (tc = 0.25 left side, 0.75 right side):
    for tc_arm in (0.25, 0.75):
        arm_pts = []
        for k in range(33):
            f = -1.0 + 2.0 * (k / 32.0)
            tc = tc_arm + f * 0.125
            py = 217.0 + 44.0 * (1.0 - f * f) ** 0.50
            arm_pts.append((tc_to_img_x(tc), py_to_img_y(py)))
        arm_pts.append((tc_to_img_x(tc_arm + 0.125), 0))
        arm_pts.append((tc_to_img_x(tc_arm - 0.125), 0))
        d.polygon(arm_pts, fill=PALETTE["skin"])

    # Front rounded U-shaped scoop neckline (tc in [0.415 .. 0.585], smooth U bottom at py=258)
    scoop_pts = []
    for k in range(33):
        f = -1.0 + 2.0 * (k / 32.0)
        tc = 0.50 + f * 0.088
        py = 217.0 + 42.0 * (1.0 - f * f) ** 0.55
        scoop_pts.append((tc_to_img_x(tc), py_to_img_y(py)))
    scoop_pts.append((tc_to_img_x(0.588), 0))
    scoop_pts.append((tc_to_img_x(0.412), 0))
    d.polygon(scoop_pts, fill=PALETTE["skin"])

    # Back shallow U neckline (tc in [0..0.11] & [0.89..1.0], dropping gently to py=244)
    for tc_edge, sgn in ((0.0, 1.0), (1.0, -1.0)):
        back_pts = []
        for k in range(21):
            f = k / 20.0
            tc = tc_edge + sgn * f * 0.110
            py = 217.0 + 28.0 * (1.0 - f * f) ** 0.55
            back_pts.append((tc_to_img_x(tc), py_to_img_y(py)))
        back_pts.append((tc_to_img_x(tc_edge + sgn * 0.110), 0))
        back_pts.append((tc_to_img_x(tc_edge), 0))
        d.polygon(back_pts, fill=PALETTE["skin"])

    d.rectangle([0, 0, int(tc_to_img_x(0.02)) + 2, int(py_to_img_y(245.0))], fill=PALETTE["skin"])
    d.rectangle([int(tc_to_img_x(0.98)) - 2, 0, W, int(py_to_img_y(245.0))], fill=PALETTE["skin"])

    # Classic straight-leg boxer briefs silhouette: py=372 on outer hips curving smoothly into py=382 center crotch
    for tc_side in (0.25, 0.75):
        cut_pts = []
        for k in range(33):
            f = -1.0 + 2.0 * (k / 32.0)
            tc = tc_side + f * 0.145
            py = 383.0 - 11.0 * (1.0 - f * f) ** 0.80
            cut_pts.append((tc_to_img_x(tc), py_to_img_y(py)))
        cut_pts.append((tc_to_img_x(tc_side + 0.145), H))
        cut_pts.append((tc_to_img_x(tc_side - 0.145), H))
        d.polygon(cut_pts, fill=PALETTE["skin"])

    # Front neck tendons & V-collarbones
    _draw_thick_curve(d, [(tc_to_img_x(0.472), py_to_img_y(206)), (tc_to_img_x(0.490), py_to_img_y(226))], [5, 6], PALETTE["ink_soft"])
    _draw_thick_curve(d, [(tc_to_img_x(0.528), py_to_img_y(206)), (tc_to_img_x(0.510), py_to_img_y(226))], [5, 6], PALETTE["ink_soft"])
    _draw_thick_curve(d, [(tc_to_img_x(0.495), py_to_img_y(228)), (tc_to_img_x(0.418), py_to_img_y(222))], [7, 4], PALETTE["ink_soft"])
    _draw_thick_curve(d, [(tc_to_img_x(0.505), py_to_img_y(228)), (tc_to_img_x(0.582), py_to_img_y(222))], [7, 4], PALETTE["ink_soft"])
    _draw_thick_curve(d, [(tc_to_img_x(0.500), py_to_img_y(236)), (tc_to_img_x(0.500), py_to_img_y(254))], [5, 3], PALETTE["ink_soft"])

    # Subtle fabric folds & briefs waistband
    y_waist = py_to_img_y(332.0)
    d.line([(0, int(y_waist)), (W, int(y_waist))], fill=PALETTE["fabric_hi"], width=6)
    _draw_thick_curve(d, [(tc_to_img_x(0.46), py_to_img_y(316)), (tc_to_img_x(0.54), py_to_img_y(320))], [4, 4], PALETTE["fabric_hi"])
    _draw_thick_curve(d, [(tc_to_img_x(0.47), py_to_img_y(302)), (tc_to_img_x(0.53), py_to_img_y(296))], [4, 4], PALETTE["fabric_hi"])
    _draw_thick_curve(d, [(tc_to_img_x(0.47), py_to_img_y(340)), (tc_to_img_x(0.475), py_to_img_y(372))], [5, 4], PALETTE["fabric_hi"])
    _draw_thick_curve(d, [(tc_to_img_x(0.53), py_to_img_y(340)), (tc_to_img_x(0.525), py_to_img_y(372))], [5, 4], PALETTE["fabric_hi"])

    _save_ss(img, (1024, 1024), tex_dir / "torso_undergarments.png")


def generate_textures(tex_dir: Path) -> None:
    tex_dir.mkdir(parents=True, exist_ok=True)
    # Remove stale legacy photo-baked files if present
    for old in ("tribune_hoche_body.png", "tribune_hoche_hair.png"):
        p = tex_dir / old
        if p.exists():
            p.unlink()

    _draw_torso_texture(tex_dir)
    _draw_nose_texture(tex_dir)
    for var in ("scowl", "neutral", "surprised"):
        _draw_eyes_variant(tex_dir, var)
    for var in ("frown", "neutral", "shouting"):
        _draw_mouth_variant(tex_dir, var)


# ---------------------------------------------------------------------------
# Output writers (.obj, .mtl, .tdcad)
# ---------------------------------------------------------------------------

def write_outputs(mb: MeshBuilder, out_dir: Path) -> Tuple[Vec3, Vec3]:
    out_dir.mkdir(parents=True, exist_ok=True)
    obj_path = out_dir / "TribuneHoche.obj"
    mtl_path = out_dir / "TribuneHoche.mtl"
    tdcad_path = out_dir / "TribuneHoche.tdcad"

    min_x = min(p[0] for p in mb.positions)
    max_x = max(p[0] for p in mb.positions)
    min_y = min(p[1] for p in mb.positions)
    max_y = max(p[1] for p in mb.positions)
    min_z = min(p[2] for p in mb.positions)
    max_z = max(p[2] for p in mb.positions)

    with obj_path.open("w", encoding="utf-8") as f:
        f.write("# Tribune Hoche — Clean Smooth 1990s Animated Character (Baseline Undergarments)\n")
        f.write("# Smooth stylized anatomy with modular swappable 2D facial expression regions\n")
        f.write("# Units: meters | +Y up | +Z forward\n")
        f.write("mtllib TribuneHoche.mtl\n\n")
        for x, y, z in mb.positions:
            f.write(f"v {x:.5f} {y:.5f} {z:.5f}\n")
        f.write("\n")
        for u, v in mb.uvs:
            f.write(f"vt {u:.5f} {v:.5f}\n")
        f.write("\n")
        for nx, ny, nz in mb.normals:
            f.write(f"vn {nx:.5f} {ny:.5f} {nz:.5f}\n")
        f.write("\n")

        cur_group = None
        cur_mat = None
        for i0, i1, i2, grp, mat in mb.tris:
            if grp != cur_group:
                f.write(f"g {grp}\n")
                cur_group = grp
            if mat != cur_mat:
                f.write(f"usemtl {mat}\n")
                cur_mat = mat
            a, b, c = i0 + 1, i1 + 1, i2 + 1
            f.write(f"f {a}/{a}/{a} {b}/{b}/{b} {c}/{c}/{c}\n")

    with mtl_path.open("w", encoding="utf-8") as f:
        f.write("# Tribune Hoche Modular Material Library\n")
        f.write("newmtl hoche_skin\nKd 0.933 0.698 0.557\nd 1\n\n")
        f.write("newmtl hoche_hair\nKd 0.055 0.051 0.059\nd 1\n\n")
        f.write("newmtl hoche_briefs\nKd 0.094 0.094 0.102\nd 1\n\n")
        f.write("newmtl hoche_torso\nKd 1 1 1\nd 1\nmap_Kd textures/torso_undergarments.png\n\n")
        f.write("newmtl hoche_face_eyes\nKd 1 1 1\nd 1\nmap_Kd textures/face_eyes_scowl.png\n\n")
        f.write("newmtl hoche_face_nose\nKd 1 1 1\nd 1\nmap_Kd textures/face_nose_default.png\n\n")
        f.write("newmtl hoche_face_mouth\nKd 1 1 1\nd 1\nmap_Kd textures/face_mouth_frown.png\n")

    with tdcad_path.open("w", encoding="utf-8") as f:
        f.write("// Tribune Hoche — Stylized 1990s Animation Character (Baseline Undergarments)\n")
        f.write(f"// Bounds: {max_x - min_x:.3f}m W x {max_y - min_y:.3f}m H x {max_z - min_z:.3f}m L | Tris: {len(mb.tris)}\n")
        f.write("// Swappable 2D facial expression regions: face_eyes_{scowl|neutral|surprised}.png, face_mouth_{frown|neutral|shouting}.png\n")
        f.write("UNIT meters\n\n")
        f.write("MAT hoche_skin       COLOR #EEB28E ROUGH 0.90 METAL 0.00 EMISSIVE 0.14\n")
        f.write("MAT hoche_hair       COLOR #0E0D0F ROUGH 1.00 METAL 0.00 EMISSIVE 0.02\n")
        f.write("MAT hoche_briefs     COLOR #18181A ROUGH 0.92 METAL 0.00 EMISSIVE 0.04\n")
        f.write('MAT hoche_torso      COLOR #FFFFFF ROUGH 0.90 METAL 0.00 EMISSIVE 0.14 TEXTURE "textures/torso_undergarments.png"\n')
        f.write('MAT hoche_face_eyes  COLOR #FFFFFF ROUGH 0.90 METAL 0.00 EMISSIVE 0.14 TEXTURE "textures/face_eyes_scowl.png"\n')
        f.write('MAT hoche_face_nose  COLOR #FFFFFF ROUGH 0.90 METAL 0.00 EMISSIVE 0.14 TEXTURE "textures/face_nose_default.png"\n')
        f.write('MAT hoche_face_mouth COLOR #FFFFFF ROUGH 0.90 METAL 0.00 EMISSIVE 0.14 TEXTURE "textures/face_mouth_frown.png"\n\n')
        f.write("LAYER character_mesh\n")
        f.write('MESH "TribuneHoche.obj" POS 0 0 0 LAYER character_mesh\n')

    return (min_x, min_y, min_z), (max_x, max_y, max_z)


def main() -> None:
    mb = MeshBuilder()
    build_head_with_modular_face(mb)
    build_hair(mb)
    build_neck_and_torso(mb)
    build_arms_and_hands(mb)
    build_legs(mb)
    build_feet(mb)
    mb.finalize_smooth_normals()

    generate_textures(OUT_DIR / "textures")
    bmin, bmax = write_outputs(mb, OUT_DIR)

    print(f"Generated Clean Tribune Hoche -> {OUT_DIR}")
    print(f"  Vertices: {len(mb.positions):,} | Triangles: {len(mb.tris):,}")
    print(f"  Bounds (m): {bmax[0] - bmin[0]:.3f} W x {bmax[1] - bmin[1]:.3f} H x {bmax[2] - bmin[2]:.3f} L")


if __name__ == "__main__":
    main()
