"""The 24-joint game skeleton, in Unity axes (left handed, y up, facing +z, left side on -x).

Every joint has a frame in which a zero rotation means "stand to attention": arms and legs hang
straight down. The runtime can then add plain Euler angles without knowing the modelling pose.
"""
import numpy as np

BONES = ["pelvis", "spine_01", "spine_02", "spine_03", "neck_01", "head", "jaw"]
for side in "lr":
    BONES += [b + "_" + side for b in ("clavicle", "upperarm", "lowerarm", "hand", "thigh", "calf", "foot", "ball")]
PARENT = {"pelvis": None, "spine_01": "pelvis", "spine_02": "spine_01", "spine_03": "spine_02",
          "neck_01": "spine_03", "head": "neck_01", "jaw": "head"}
for side in "lr":
    PARENT.update({f"clavicle_{side}": "spine_03", f"upperarm_{side}": f"clavicle_{side}",
                   f"lowerarm_{side}": f"upperarm_{side}", f"hand_{side}": f"lowerarm_{side}",
                   f"thigh_{side}": "pelvis", f"calf_{side}": f"thigh_{side}",
                   f"foot_{side}": f"calf_{side}", f"ball_{side}": f"foot_{side}"})
NEXT = {"upperarm": "lowerarm", "lowerarm": "hand", "hand": "middle_01", "thigh": "calf", "calf": "foot"}
DOWN = np.array([0., -1, 0])


def turn(a, b):
    """The shortest rotation taking direction a to direction b."""
    a, b = a / np.linalg.norm(a), b / np.linalg.norm(b)
    v, c = np.cross(a, b), a @ b
    k = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return np.eye(3) + k + k @ k / (1 + c)


def axis_angle(axis, degrees):
    axis = axis / np.linalg.norm(axis)
    r = np.radians(degrees)
    k = np.array([[0, -axis[2], axis[1]], [axis[2], 0, -axis[0]], [-axis[1], axis[0], 0]])
    return np.eye(3) + np.sin(r) * k + (1 - np.cos(r)) * k @ k


class Skeleton:
    def __init__(self, joints):
        """joints: world positions (Unity axes, metres) by MakeHuman game bone name."""
        self.at = np.array([joints[b] for b in BONES])
        self.frame = np.zeros((len(BONES), 3, 3))
        for i, bone in enumerate(BONES):
            stem, side = bone.rsplit("_", 1) if bone[-2:] in ("_l", "_r") else (bone, "")
            r = np.eye(3)
            if stem in NEXT:
                ahead = joints[NEXT[stem] + "_" + side] - joints[bone]
                parent = self.frame[BONES.index(PARENT[bone])]
                r = parent @ turn(DOWN, parent.T @ ahead)
            elif stem in ("foot", "ball"):
                # Flat on the floor, but turned out with the modelled foot.
                ahead = joints["ball_" + side] - joints["foot_" + side]
                r = turn(np.array([0., 0, 1]), np.array([ahead[0], 0, ahead[2]]))
            self.frame[i] = r
        self.local = self.at.copy()
        for i, bone in enumerate(BONES):
            if PARENT[bone]:
                p = BONES.index(PARENT[bone])
                self.local[i] = self.frame[p].T @ (self.at[i] - self.at[p])


def curl_fingers(human, amounts, thumb=18, spread=0):
    """Rotate the finger chains of a Human in place, then hand their weights to the palm.

    amounts: degrees at the three knuckles, or a dict finger -> three angles."""
    names = human.bones
    for side in "lr":
        def at(n):
            return human.head[f"{n}_{side}"]
        across = at("index_01") - at("pinky_01")
        along = at("middle_01") - at("hand")
        palm = np.cross(across, along) * (1 if side == "l" else -1)
        palm /= np.linalg.norm(palm)
        # The thumb sits on the palm side of the knuckles.
        if palm @ (at("thumb_03") - at("index_01")) < 0:
            palm = -palm
        for finger in ("index", "middle", "ring", "pinky", "thumb"):
            chain = [f"{finger}_0{k}_{side}" for k in (1, 2, 3)]
            angles = amounts.get(finger, (0, 0, 0)) if isinstance(amounts, dict) else amounts
            if finger == "thumb" and not isinstance(amounts, dict):
                angles = (thumb * .3, thumb, thumb)
            for k, bone in enumerate(chain):
                pivot = human.head[bone]
                along = human.tail[bone] - pivot
                inward = palm if finger != "thumb" else (at("middle_01") + palm * .1 - at("thumb_01"))
                axis = np.cross(along, inward)
                r = axis_angle(axis, angles[k])
                share = human.w[:, [names.index(b) for b in chain[k:]]].sum(1)[:, None]
                moved = (human.v - pivot) @ r.T + pivot
                human.v = human.v * (1 - share) + moved * share
                for b in chain[k:]:
                    human.head[b] = r @ (human.head[b] - pivot) + pivot
                    human.tail[b] = r @ (human.tail[b] - pivot) + pivot
    return human


def collapse(names, w):
    """Weights over all MakeHuman bones -> weights over BONES."""
    out = np.zeros((len(w), len(BONES)))
    for i, name in enumerate(names):
        if name in BONES:
            target = name
        elif name == "Root":
            target = "pelvis"
        elif name.startswith("eye"):
            target = "head"
        else:
            target = "hand_" + name[-1]
        out[:, BONES.index(target)] += w[:, i]
    return out / np.maximum(out.sum(1, keepdims=True), 1e-9)


def top_four(w):
    order = np.argsort(-w, 1)[:, :4]
    value = np.take_along_axis(w, order, 1)
    value /= value.sum(1, keepdims=True)
    whole = np.round(value * 255).astype(int)
    whole[:, 0] += 255 - whole.sum(1)
    return order, whole
