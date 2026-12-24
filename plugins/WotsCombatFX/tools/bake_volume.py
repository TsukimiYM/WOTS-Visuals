"""Shared RLE helpers for the authored water volume baker."""
import struct
import numpy as np

def rle_encode_rgba(rgba: np.ndarray) -> bytes:
    """Simple zero-run + literal-run RLE on RGBA32 voxels (x fastest, then y, then z).
    Packet header byte:
      bit7=1: (tag & 0x7F) + 1 zero voxels (density==0 and heat==0)
      bit7=0: (tag & 0x7F) + 1 literal RGBA32 voxels following immediately.
    """
    flat = rgba.reshape(-1, 4)
    # Treat voxels with both density==0 and heat==0 as empty (transparent).
    empty = (flat[:, 0] == 0) & (flat[:, 1] == 0)
    raw = flat.tobytes()
    n = len(empty)
    out = bytearray()
    i = 0
    while i < n:
        if empty[i]:
            j = i + 1
            lim = min(n, i + 128)
            while j < lim and empty[j]:
                j += 1
            out.append(0x80 | (j - i - 1))
            i = j
        else:
            j = i + 1
            lim = min(n, i + 128)
            while j < lim and not empty[j]:
                j += 1
            out.append(j - i - 1)
            out.extend(raw[i * 4 : j * 4])
            i = j
    return bytes(out)

def rle_decode_verify(blob: bytes, n_voxels: int, expected: np.ndarray):
    out = bytearray(n_voxels * 4)
    pos = 0
    vi = 0
    blen = len(blob)
    while pos < blen:
        tag = blob[pos]
        pos += 1
        cnt = (tag & 0x7F) + 1
        if (tag & 0x80) != 0:
            vi += cnt
        else:
            nb = cnt * 4
            out[vi * 4 : vi * 4 + nb] = blob[pos : pos + nb]
            pos += nb
            vi += cnt
    assert vi == n_voxels, f"RLE voxel count mismatch {vi} != {n_voxels}"
    dec = np.frombuffer(out, dtype=np.uint8).reshape(expected.shape)
    exp_clean = expected.copy()
    mask = (exp_clean[..., 0] == 0) & (exp_clean[..., 1] == 0)
    exp_clean[mask] = 0
    assert np.array_equal(dec, exp_clean), "RLE roundtrip mismatch"
