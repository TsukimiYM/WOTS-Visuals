// Shared by the two volume passes. Bounds use positive camera-space Z, not
// radial distance. (0,0) means a single draw. The grid belongs to the original
// scene-clipped ray, so the minimum step count is paid once, not per slab.
float4 _DepthSlice;

float2 SliceCells(float entryZ, float exitZ, float count) {
    if (_DepthSlice.y <= 0) return float2(0, count);
    if (exitZ <= _DepthSlice.x || entryZ >= _DepthSlice.y) discard;
    return saturate((_DepthSlice.xy - entryZ) / max(exitZ - entryZ, 1e-7)) * count;
}

// Keep the same sample position on both sides of a cut and split its optical
// depth continuously. Duplicate evaluation is limited to the boundary cells.
float CellWeight(float2 cells, int index) {
    return saturate(min(cells.y, index+1.0) - max(cells.x, (float)index));
}
