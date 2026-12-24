"""Bake the two verified V10 water sources. Requires NumPy and source coupled.bin
only when regenerating art, never to build or play. Uses scene metres, Y up.
NFV1 RGBA8 = sqrt(extinction), weighted side visibility X, sky, side visibility Z.
"""
from pathlib import Path
import argparse
import hashlib
import json
import struct
import numpy as np
from bake_volume import rle_encode_rgba, rle_decode_verify

ROOT = Path(__file__).resolve().parents[1]
HASHES = {
    "Shell": "97624fd16886aa91b021f20c3738c6a5aebcac1ddad2a251427b029451ad81b8",
    "Bomb": "fb39ba8d71c63cf2fbf1da71c4ca633a58630c2fcd0bbeb0a6b34342fa74848a",
}
TIERS = {256: 36, 512: 56}


def load_tracks(root, name):
    # Check V10's actual pages against the projection of this transport data.
    book = ROOT / 'assets' / 'Flipbooks' / name
    layout = json.loads((book / 'layout.json').read_text(encoding='utf-8'))
    # Package-local sheets are canonical. Verify the separately generated transport below.
    raw = (root / name / 'coupled.bin').read_bytes()
    assert hashlib.sha256(raw).hexdigest() == HASHES[name]
    tracks = np.frombuffer(raw, '<f4').reshape(-1, 12)
    assert np.isfinite(tracks).all() and np.all(tracks[:, 7] > 0)
    assert np.all(tracks[:, 8] >= tracks[:, 3])
    return tracks.T.copy(), layout['frameCount'] / layout['fps']


def transport(tracks, sec):
    alive = (tracks[3] <= sec) & (tracks[8] > sec) & (tracks[9] > 0)
    x, y, z, born, vx, vy, vz, drag, _, area, phase = tracks[:11, alive]
    age = sec - born
    adv = -np.expm1(-drag * age) / drag
    slip = age - adv
    xyz = np.stack((x + vx*adv + 2.5*slip, y + vy*adv - 9.81*slip/drag, z + vz*adv + .65*slip))
    mist = phase == 2
    ramp = np.minimum(1, age[mist] / .12)
    area[mist] *= np.exp(-age[mist] / 2.15) * ramp*ramp * (3 - 2*ramp)
    # Exclude very isolated droplets from the volume bounds. Preserve the high tips.
    lower, upper = np.quantile(xyz, [.00035, .99965], axis=1).astype('f')
    lower[1] = -.16
    upper[1] = max(.55, np.quantile(xyz[1], .999985))
    return xyz, area, mist, lower, upper


def deposit(xyz, area, mist, lower, upper, dim):
    cell = (upper - lower) / (dim - 5)
    lo = lower - cell * 2.5
    xyz = (xyz - lo[:, None]) / cell[:, None] - .5
    valid = np.all((xyz >= 1) & (xyz < dim-2), axis=0)
    grid = xyz[:, valid]
    q = grid.astype('i')
    frac = grid - q.astype('f')
    base = q[0] + dim * (q[1] + dim*q[2]) + (dim**3) * mist[valid].astype('i')
    field = np.zeros(dim**3 * 2, 'f')
    amt = area[valid] / cell.prod()
    for i in range(8):
        delta = [(i >> d) & 1 for d in range(3)]
        idx = base + delta[0] + dim*(delta[1] + dim*delta[2])
        w = amt
        for d, off in enumerate(delta):
            w = w * (frac[d] if off else 1 - frac[d])
        field += np.bincount(idx, weights=w, minlength=field.size)
    liquid, aerosol = field.reshape(2, dim, dim, dim)
    for axis in range(3):
        aerosol = .5*aerosol + .25*(np.roll(aerosol, 1, axis) + np.roll(aerosol, -1, axis))
    density = liquid + aerosol
    for axis in range(3):
        edge = np.swapaxes(density, 0, axis)
        edge[0] = edge[-1] = 0
    return lo, cell, density


def shade(density, cell):
    # Premultiply visibility by encoded density so that filtering across air
    # does not blacken isolated jets. Local sun direction is applied at render.
    def trans(axis, sign):
        field = density if sign < 0 else np.flip(density, axis)
        tau = (field.cumsum(axis=axis) - .5 * field) * cell[2-axis]
        light = np.exp(-.72 * tau)
        return light if sign < 0 else np.flip(light, axis)
    def signed(axis):
        return .5 + .5 * (trans(axis, 1) - trans(axis, -1))
    a = np.minimum(1, np.sqrt(density / 5.0))
    a[a < .008] = 0
    result = np.stack([a, a*signed(2), a*trans(1, 1), a*signed(0)], axis=3)
    return np.rint(255 * result).astype('u1')


def drops(tracks, name, out):
    # Thin strands get a small, deterministic subset of actual trajectories.
    # One immutable two-triangle footprint per track, integrated in the vertex shader.
    rng = np.random.default_rng(8368 if name == 'Shell' else 276541)
    ok = (tracks[9] > 0) & (tracks[8] - tracks[3] > .18)
    counts = (4500, 1700, 700, 1292)
    ids = np.concatenate([rng.choice(np.flatnonzero(ok & (tracks[10] == k)), count,
                                     replace=False) for k, count in enumerate(counts)])
    rng.shuffle(ids)
    samples = np.column_stack((tracks[:9, ids].T, rng.random(len(ids)))).astype('<f4')
    for tier, count in [(256, 3072), (512, 8192)]:
        blob = struct.pack('<4sI', b'NFD1', count) + samples[:count].tobytes()
        path = out / f'{name}_{tier}.nfxd'
        path.write_bytes(blob)
        print(path.name, count, len(blob), hashlib.sha256(blob).hexdigest(), flush=True)


def bake(root, name, out, drops_only):
    tracks, stop = load_tracks(root, name)
    drops(tracks, name, out)
    if drops_only:
        return
    # Dense launch / ballistic crown, sparser diffuse falloff. Dimensions
    # shrink and expand with the spray. The shader blends in moving coordinates.
    times = np.r_[np.arange(2, 17, 2), np.arange(20, 117, 4), np.arange(122, 171, 6),
                  np.arange(180, 271, 10), 276] * stop / 276.
    times = np.round(times * 24) / 24
    assert np.all(np.diff(times) > 0)
    streams = {tier: ([], bytearray()) for tier in TIERS}
    for j, sec in enumerate(times):
        state = transport(tracks, float(sec))
        for tier, dim in TIERS.items():
            lo, cell, density = deposit(*state, dim)
            rgba = shade(density, cell)
            assert np.max(rgba[..., 0]) > 0
            blob = rle_encode_rgba(rgba)
            rle_decode_verify(blob, dim**3, rgba)
            frames, payload = streams[tier]
            frames.append(struct.pack('<7f2i', sec, *lo, *(cell*dim), len(payload), len(blob)))
            payload.extend(blob)
        if j % 8 == 0:
            print(name, j, round(sec, 3), len(state[1]), 'active', flush=True)
    for tier, dim in TIERS.items():
        frames, payload = streams[tier]
        data = struct.pack('<4sIIf', b'NFV1', dim, len(frames), stop) + b''.join(frames) + payload
        assert len(data) < 32*1024**2
        path = out / f'{name}_{tier}.nfxv'
        path.write_bytes(data)
        print(path.name, len(frames), len(data), hashlib.sha256(data).hexdigest(), flush=True)


if __name__ == '__main__':
    p = argparse.ArgumentParser()
    p.add_argument('--source', type=Path, required=True, help='NavalFX_R2_v9 water transport inherited by V10')
    p.add_argument('--out', type=Path, default=ROOT / 'assets' / 'runtime-art')
    p.add_argument('--drops-only', action='store_true')
    args = p.parse_args()
    args.out.mkdir(exist_ok=True, parents=True)
    for kind in HASHES:
        bake(args.source, kind, args.out, args.drops_only)
