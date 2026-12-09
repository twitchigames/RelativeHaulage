#!/usr/bin/env python3
"""
Bake the HYG catalogue (hyg_v42.csv) into a compact binary the game loads at runtime.

Usage:  python3 BakeStars.py [path/to/hyg_v42.csv] [path/to/stars.bytes]
Defaults: SourceData/hyg_v42.csv  ->  ../Assets/Data/stars.bytes

What it does
  * keeps stars with a real parallax distance, within MAX_LY light-years of Sol
  * drops the placeholder rows (dist = 100000 pc, bogus velocities)
  * converts to the game's units: light-years, years, c = 1
  * caps implausible speeds at MAX_SPEED_KMS (keeping direction)
  * fills missing radial velocities (HYG stores them as 0) by resampling radial velocities
    from stars that have them, with a small random +-10% variation, and flags those stars
  * names every star: proper name, else Bayer/Flamsteed, Gliese, HD, HIP, HR or HYG id
  * writes Sol first, then everything else nearest-first

File layout (little-endian)
  header : 4 bytes "STRS" | int32 version (1) | int32 starCount
  records: starCount * 49 bytes
             float64 x, y, z        position in light-years at epoch J2000 (equatorial frame)
             float32 vx, vy, vz     velocity in light-years per year (fraction of c)
             float32 absMag
             float32 colourIndex    (B-V)
             int32   hygId
             uint8   flags          bit0 = radial velocity estimated, bit1 = colour index missing, bit2 = has a proper name
  names  : int32 nameCount, then per name: int32 starIndex | uint8 byteLength | UTF-8 bytes
"""
import os, struct, sys
import numpy as np
import pandas as pd

MAX_LY = 3000.0
MAX_SPEED_KMS = 600.0     # cap for bad-looking proper motions at long range (about 40 stars)
PC_TO_LY = 3.26156377716743
C_KM_S = 299792.458
RV_JITTER = 0.10          # +-10 percent
DEFAULT_COLOUR = 0.65     # roughly solar, used where B-V is missing
SEED = 20260202           # fixed, so every bake gives identical output

here = os.path.dirname(os.path.abspath(__file__))
src = sys.argv[1] if len(sys.argv) > 1 else os.path.join(here, "hyg_v42.csv")
dst = sys.argv[2] if len(sys.argv) > 2 else os.path.join(here, "..", "Assets", "Data", "stars.bytes")

df = pd.read_csv(src, low_memory=False)
n_all = len(df)

# 1. Keep real, nearby stars (Sol is id 0 and always kept).
valid = (df.dist > 0) & (df.dist < 99999) & (df.dist * PC_TO_LY <= MAX_LY)
df = df[valid | (df.id == 0)].copy()
n_kept = len(df)

is_sol = df.id == 0
pos_pc = df[["x", "y", "z"]].to_numpy(float).copy()
pos_pc[is_sol.to_numpy()] = 0.0
vel_pc_yr = df[["vx", "vy", "vz"]].to_numpy(float).copy()
vel_ly = vel_pc_yr * PC_TO_LY        # pc/yr -> ly/yr
vel_ly[is_sol.to_numpy()] = 0.0

# 2. Fill missing radial velocities.
rv = df.rv.to_numpy(float).copy()
missing = (rv == 0.0) & (~is_sol.to_numpy())
have = (~missing) & (~is_sol.to_numpy())
rng = np.random.default_rng(SEED)
pool = rv[have]
draw = rng.choice(pool, size=int(missing.sum()), replace=True)
draw = draw * (1.0 + rng.uniform(-RV_JITTER, RV_JITTER, size=draw.shape))

r = np.linalg.norm(pos_pc[missing], axis=1)
rhat = pos_pc[missing] / r[:, None]
vel_ly[missing] += (draw / C_KM_S)[:, None] * rhat     # HYG's velocity held only the transverse part

# 2b. Cap implausible speeds (usually a poor parallax at long range), keeping the direction.
spd = np.linalg.norm(vel_ly, axis=1) * C_KM_S
too_fast = spd > MAX_SPEED_KMS
vel_ly[too_fast] *= (MAX_SPEED_KMS / spd[too_fast])[:, None]

# 3. Order: Sol first, then nearest first.
order = np.lexsort((np.linalg.norm(pos_pc, axis=1), ~is_sol.to_numpy()))
pos_ly = pos_pc * PC_TO_LY
absmag = df.absmag.to_numpy(float)
ci = df.ci.to_numpy(float)
ci_missing = np.isnan(ci)
ci = np.where(ci_missing, DEFAULT_COLOUR, ci)
ids = df.id.to_numpy(int)


def clean(v):
    """A catalogue text field as a tidy string, or '' if it is empty."""
    if v is None or (isinstance(v, float) and np.isnan(v)):
        return ""
    return " ".join(str(v).split())


def number(v):
    """A catalogue numeric field as an integer string, or '' if it is empty."""
    return "" if v is None or (isinstance(v, float) and np.isnan(v)) else str(int(v))


# Every star gets a readable name: a proper name if it has one, otherwise the best catalogue designation.
# Order of preference: proper name, Bayer/Flamsteed, Gliese, HD, HIP, HR, then the HYG id.
has_proper = np.array([clean(v) != "" for v in df.proper.to_numpy(object)])
name_list = []
for row in df.itertuples(index=False):
    nm = clean(row.proper) or clean(row.bf)
    if not nm and clean(row.gl): nm = clean(row.gl)
    if not nm and number(row.hd): nm = "HD " + number(row.hd)
    if not nm and number(row.hip): nm = "HIP " + number(row.hip)
    if not nm and number(row.hr): nm = "HR " + number(row.hr)
    if not nm: nm = "HYG " + str(int(row.id))
    name_list.append(nm)
names = np.array(name_list, dtype=object)
flags = missing.astype(np.uint8) | (ci_missing.astype(np.uint8) << 1) | (has_proper.astype(np.uint8) << 2)

pos_ly, vel_ly, absmag, ci, ids, flags, names = (a[order] for a in (pos_ly, vel_ly, absmag, ci, ids, flags, names))

os.makedirs(os.path.dirname(os.path.abspath(dst)), exist_ok=True)
rec = struct.Struct("<3d3f2fiB")
assert rec.size == 49
with open(dst, "wb") as f:
    f.write(b"STRS")
    f.write(struct.pack("<ii", 1, len(ids)))
    for i in range(len(ids)):
        f.write(rec.pack(*pos_ly[i], *vel_ly[i], absmag[i], ci[i], int(ids[i]), int(flags[i])))
    named = [(i, str(nm)) for i, nm in enumerate(names)]      # every star has a name
    f.write(struct.pack("<i", len(named)))
    for i, nm in named:
        b = nm.encode("utf-8")[:255]
        f.write(struct.pack("<iB", i, len(b)))
        f.write(b)

speed_kms = np.linalg.norm(vel_ly, axis=1) * C_KM_S
print(f"read {n_all} rows, kept {n_kept} (within {MAX_LY:.0f} ly, real parallax)")
print(f"radial velocity: {int(have.sum())} measured, {int(missing.sum())} estimated "
      f"(pool mean {pool.mean():.2f} km/s, spread {pool.std():.1f} km/s)")
print(f"colour index missing for {int(ci_missing.sum())} stars (set to {DEFAULT_COLOUR})")
print(f"speeds capped at {MAX_SPEED_KMS:.0f} km/s: {int(too_fast.sum())} stars")
print(f"speed after fill: median {np.median(speed_kms):.1f} km/s, max {speed_kms.max():.1f} km/s")
print(f"names written: {len(named)} (proper names: {int(has_proper.sum())})")
print(f"wrote {dst}: {os.path.getsize(dst)/1e6:.2f} MB")
