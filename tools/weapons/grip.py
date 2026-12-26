"""Settles a hand against the real surface of a weapon.

build_hands.py first closes a hand round a simple bar. `settle` then moves the palm and every finger
joint until the glove rests on the metal: nothing goes into it, and nothing hovers beside it.
"""
import numpy as np
from scipy.ndimage import distance_transform_edt, map_coordinates
from scipy.optimize import least_squares
from scipy.spatial import cKDTree

STEP = .002


class Field:
    """Signed distance to a set of closed surfaces on a grid: negative inside, in metres."""

    def __init__(self, tris, low, high):
        self.low = np.asarray(low, float)
        self.shape = np.ceil((np.asarray(high) - low) / STEP).astype(int) + 1
        near = (tris.max(1) > self.low - .03).all(1) & (tris.min(1) < np.asarray(high) + .03).all(1)
        points = [tris[near].mean(1)]
        for t in tris[near]:
            n = max(1, int(np.ceil(max(np.linalg.norm(t[1] - t[0]), np.linalg.norm(t[2] - t[0]), np.linalg.norm(t[2] - t[1])) / .0012)))
            i, j = np.meshgrid(np.arange(n + 1), np.arange(n + 1))
            keep = i + j <= n
            u, v = i[keep] / n, j[keep] / n
            points.append(t[0] + u[:, None] * (t[1] - t[0]) + v[:, None] * (t[2] - t[0]))
        axes = [self.low[k] + np.arange(self.shape[k]) * STEP for k in range(3)]
        grid = np.stack(np.meshgrid(*axes, indexing="ij"), -1)
        # Far away the nearest filled cell will do. Close by it is the distance to the surface itself.
        points = np.unique(np.round(np.concatenate(points) / .0004), axis=0) * .0004
        cell = np.round((points - self.low) / STEP).astype(int)
        cell = cell[((cell >= 0) & (cell < self.shape)).all(1)]
        empty = np.ones(self.shape, bool)
        empty[tuple(cell.T)] = False
        away = distance_transform_edt(empty) * STEP
        close = away < .006
        away[close] = cKDTree(points).query(grid[close])[0]
        # Parts overlap and lost their hidden faces, so three directions vote on what is inside.
        votes = sum(self.wound(tris, axes, k) for k in range(3))
        self.values = np.where(votes >= 2, -away, away)

    def wound(self, tris, axes, k):
        """Counts how many surfaces enclose each grid point, along one axis."""
        a, b = (k + 1) % 3, (k + 2) % 3
        steps = np.zeros((len(axes[a]), len(axes[b]), len(axes[k]) + 1))
        shift = 1.3e-5                                      # off the edges of faces that follow the axes
        for t in tris:
            p, q = t[:, a] - shift, t[:, b] - shift * 1.7
            area = (p[1] - p[0]) * (q[2] - q[0]) - (p[2] - p[0]) * (q[1] - q[0])
            if abs(area) < 1e-13:
                continue
            i0, i1 = np.searchsorted(axes[a], (p.min(), p.max()))
            j0, j1 = np.searchsorted(axes[b], (q.min(), q.max()))
            if i0 == i1 or j0 == j1:
                continue
            x, y = axes[a][i0:i1, None], axes[b][None, j0:j1]
            u = ((x - p[0]) * (q[2] - q[0]) - (p[2] - p[0]) * (y - q[0])) / area
            v = ((p[1] - p[0]) * (y - q[0]) - (x - p[0]) * (q[1] - q[0])) / area
            i, j = np.nonzero((u >= 0) & (v >= 0) & (u + v < 1))
            depth = t[0, k] + u[i, j] * (t[1, k] - t[0, k]) + v[i, j] * (t[2, k] - t[0, k])
            np.add.at(steps, (i + i0, j + j0, np.searchsorted(axes[k], depth)), np.sign(area))
        inside = np.abs(np.cumsum(steps, 2)[:, :, :-1]) > .5
        return np.moveaxis(inside, (0, 1, 2), (a, b, k)).astype(int)

    def __call__(self, p):
        return map_coordinates(self.values, ((p - self.low) / STEP).T, order=1, mode="nearest")


class Skin:
    """The points of a glove that can touch something."""

    def __init__(self, glove, bones, fingers):
        self.glove, self.fingers, self.bones = glove, fingers, bones
        v, w = glove.v, glove.w
        _, first = np.unique(np.round(v / .0035).astype(int), axis=0, return_index=True)
        first = first[(w[first, 1] < .3) & (v[first, 2] > -.01)]
        self.v, self.w = v[first], w[first]
        owner = self.w.argmax(1)
        palmar = self.v[:, 1] < glove.pivot[owner, 1]
        self.pads = {}
        for f in fingers:
            i = bones.index(f + "_01")
            for k in range(3):
                here = owner == i + k
                if f != "thumb":
                    here &= palmar
                self.pads[f, k] = np.nonzero(here)[0]
        x = self.v[:, 0] * -glove.side
        palm = (owner == 0) & (self.v[:, 1] < -.008) & (self.v[:, 2] > .012)
        self.palm = [np.nonzero(palm & (x * s > 0) & (self.v[:, 2] > a) & (self.v[:, 2] <= b))[0]
                     for s in (-1, 1) for a, b in ((0, .05), (.05, .12))]

    def __call__(self, angles):
        return self.glove.skin(angles, self.v, self.w)


def segments(a, b, c, d, count=5):
    s = np.linspace(0, 1, count)[:, None]
    return np.linalg.norm((a + (b - a) * s)[:, None] - (c + (d - c) * s)[None], axis=-1).min()


def settle(skin, field, r0, t0, angles, turn, radius, touch, palm=1., roam=(.16, .2, .16, .012, .012, .012), aims=(), limits=None, rounds=60, firm=1., x=None):
    """touch: finger -> how much each of its joints wants contact. aims: functions of the joints, in millimetres.
    firm: how hard the surface is. A soft one lets a finger through to the side where it belongs.
    x: go on from an earlier result. Returns what is left of the misfit, the result itself and the pose:
    rotation, place and finger angles."""
    fingers = skin.fingers
    low, high = [-.45] * 3 + [-.035] * 3, [.45] * 3 + [.035] * 3
    limits = limits or {}
    start = np.zeros(6 + 4 * len(fingers))
    for n, f in enumerate(fingers):
        lo, hi = limits.get(f, ((-.6, -.3, -.2, -.7), (1., 1.1, 1.2, .7)) if f == "thumb" else ((-.35, 0, 0, -.22), (1.6, 1.85, 1.25, .22)))
        low += lo
        high += hi
        start[6 + 4 * n:10 + 4 * n] = np.clip(angles[f], np.array(lo) + .01, np.array(hi) - .01)
    begin = start[6:].copy()
    roam = np.array(roam)

    def pose(x):
        r = turn((1, 0, 0), x[0]) @ turn((0, 1, 0), x[1]) @ turn((0, 0, 1), x[2]) @ r0
        return r, t0 + x[3:6], {f: tuple(x[6 + 4 * n:10 + 4 * n]) for n, f in enumerate(fingers)}

    def miss(x):
        r, t, a = pose(x)
        gap = field(skin(a) @ r.T + t) * 1000
        out = [np.minimum(gap + .5, 0) * 1.6 * firm, x[:6] / roam]
        for f in fingers:
            for k in range(3):
                g = gap[skin.pads[f, k]].min()
                out.append([touch.get(f, (0, 0, 0))[k] * np.arcsinh(max(g, -.5) / 3) * 3])
        out.append([palm * np.arcsinh(max(gap[p].min(), -.5) / 3) * 3 for p in skin.palm if len(p)])
        joints = {f: [r @ p + t for p in q] for f, q in skin.glove.joints(a).items()}
        # The bones stay well outside, or a fingertip would come out on the far side.
        ways = np.linspace(0, 1, 6)[:, None]
        core = np.concatenate([q[k] + (q[k + 1] - q[k]) * ways for f, q in joints.items() for k in ((1, 2) if f == "thumb" else (0, 1, 2))])
        out.append(np.minimum(field(core) * 1000 - 5, 0) * 1.5 * firm)
        # Fingers lie beside each other, and the last two joints bend together.
        for f, g in zip(fingers[1:], fingers[2:]):
            for k in range(1, 3):
                near = segments(*joints[f][k:k + 2], *joints[g][k:k + 2])
                out.append([min(0, near - (radius[f] + radius[g]) * .92) * 1500, max(0, near - (radius[f] + radius[g]) * 1.15) * 120])
        for g in fingers[1:]:
            for m in (1, 2):
                near = min(segments(*joints["thumb"][m:m + 2], *joints[g][k:k + 2]) for k in range(3))
                out.append([min(0, near - (radius["thumb"] + radius[g]) * .95) * 1500])
        for f in fingers[1:]:
            out.append([(a[f][2] - .6 * a[f][1]) * 1.2, a[f][3] * 1.5])
        out.append((x[6:] - begin) * .35)
        out += [aim(joints) for aim in aims]
        return np.concatenate([np.atleast_1d(np.asarray(o, float)) for o in out])
    best = least_squares(miss, start if x is None else x, bounds=(low, high), diff_step=1e-3, x_scale=np.r_[[.05] * 3, [.003] * 3, [.1] * (4 * len(fingers))], max_nfev=rounds)
    return best.cost, best.x, pose(best.x)
