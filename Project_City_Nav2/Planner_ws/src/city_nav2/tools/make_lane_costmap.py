#!/usr/bin/env python3
"""Builds the lane cost map (maps/lane_cost.png + .yaml) from the occupancy map exported by Unity.

All the numbers come from the `lane_costmap_generator` section of config/nav2_params.yaml, so the cost
function is tuned there and this script only has to be re-run:

    python3 tools/make_lane_costmap.py [path/to/nav2_params.yaml]

For every road pixel the cost depends on the lateral distance t from the road center line.
With road_width W, each lane is h = W / 4 wide (half-width) and its center is at t = h:

    u = |t - h| / h                                   0 = lane center, 1 = lane boundary
    cost(u) = lane_center_cost + (lane_boundary_cost - lane_center_cost) * u ** boundary_exponent

The painted center line adds divider_cost within +- divider_width / 2. Intersections (free areas wider
than max_road_width in both directions) get no lane cost: only the walls count there.
The PNG is a Nav2 "scale" map: white = cost 0, black = cost 100 (lethal).
"""
import os
import sys

import numpy as np
import yaml
from PIL import Image


def run_lengths(free):
    """For every free pixel, the length of the horizontal run of free pixels it belongs to,
    and the run's first index."""
    length = np.zeros(free.shape, dtype=np.int32)
    first = np.zeros(free.shape, dtype=np.int32)
    for i, row in enumerate(free):
        edges = np.diff(np.concatenate([[0], row.astype(np.int8), [0]]))
        for a, b in zip(np.where(edges == 1)[0], np.where(edges == -1)[0]):
            length[i, a:b] = b - a
            first[i, a:b] = a
    return length, first


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    pkg = os.path.dirname(here)
    params_path = sys.argv[1] if len(sys.argv) > 1 else os.path.join(pkg, 'config', 'nav2_params.yaml')
    with open(params_path) as f:
        p = yaml.safe_load(f)['lane_costmap_generator']['ros__parameters']

    src_yaml = os.path.join(pkg, p['source_map'])
    with open(src_yaml) as f:
        meta = yaml.safe_load(f)
    res = float(meta['resolution'])
    src_png = os.path.join(os.path.dirname(src_yaml), meta['image'])
    free = np.array(Image.open(src_png).convert('L')) > 127

    # Horizontal runs (a horizontal road has a short vertical run) and vertical runs.
    h_len, h_first = run_lengths(free)
    v_len, v_first = [a.T for a in run_lengths(free.T)]

    max_road_px = p['max_road_width'] / res
    horizontal = free & (v_len <= max_road_px) & (h_len > v_len)
    vertical = free & (h_len <= max_road_px) & (v_len > h_len)

    rows, cols = np.indices(free.shape)
    # Road width and lateral distance from the center line, in meters.
    width_px = np.where(horizontal, v_len, h_len).astype(np.float64)
    center = np.where(horizontal, v_first + v_len / 2.0, h_first + h_len / 2.0)
    pos = np.where(horizontal, rows, cols) + 0.5
    t = np.abs(pos - center) * res
    width = width_px * res

    lane_half = np.maximum(width / 4.0, 1e-6)
    u = np.clip(np.abs(t - lane_half) / lane_half, 0.0, 1.0)
    cost = p['lane_center_cost'] + (p['lane_boundary_cost'] - p['lane_center_cost']) * u ** p['boundary_exponent']
    cost = np.where(t < p['divider_width'] / 2.0, np.maximum(cost, p['divider_cost']), cost)

    lane = horizontal | vertical
    cost = np.where(lane, cost, 0.0)
    cost = np.where(free, np.minimum(cost, p['max_cost']), 100.0)

    pixels = np.round(255.0 * (1.0 - cost / 100.0)).astype(np.uint8)
    out_yaml = os.path.join(pkg, p['output_map'])
    out_png = os.path.splitext(out_yaml)[0] + '.png'
    Image.fromarray(pixels, 'L').save(out_png)

    meta_out = {
        'image': os.path.basename(out_png),
        'mode': 'scale',
        'resolution': meta['resolution'],
        'origin': meta['origin'],
        'negate': 0,
        'occupied_thresh': 1.0,  # linear gray -> cost, no trinary thresholds
        'free_thresh': 0.0,
    }
    with open(out_yaml, 'w') as f:
        for k, v in meta_out.items():
            f.write('%s: %s\n' % (k, v))
    print('lane pixels: %.1f%% of the free space -> %s' % (100.0 * lane.sum() / free.sum(), out_png))


if __name__ == '__main__':
    main()
