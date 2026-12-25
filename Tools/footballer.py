"""Builds Assets/Mixamo/player.fbx and the skin textures from MakeHuman's CC0 base mesh.
Usage: python3 footballer.py <makehuman checkout> <mpfb2 checkout> <repo root> [preview dir]
"""
import json, os, random, sys
import bpy, bmesh
import numpy as np
from mathutils import Matrix, Vector

MH, MPFB, ROOT = sys.argv[1:4]
PREVIEW = sys.argv[4] if len(sys.argv) > 4 else None
T = MH + '/makehuman/data/targets/'
RIG = MPFB + '/src/mpfb/data/rigs/standard/'
P = 'mixamorig:'

# ---------- Base mesh ----------
V, UV, groups, g = [], [], {}, None
for l in open(MH + '/makehuman/data/3dobjs/base.obj'):
    s = l.split()
    if not s: continue
    if s[0] == 'v': V.append([float(x) for x in s[1:4]])
    elif s[0] == 'vt': UV.append([float(x) for x in s[1:3]])
    elif s[0] == 'g': g = s[1]
    elif s[0] == 'f': groups.setdefault(g, []).append([[int(k) - 1 for k in x.split('/')[:2]] for x in s[1:]])
V, UV = np.array(V), np.array(UV)

def target(name):
    d = np.zeros_like(V)
    for l in open(T + name + '.target'):
        s = l.split()
        if len(s) == 4 and s[0][0] != '#': d[int(s[0])] = [float(x) for x in s[1:]]
    return d

def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)

m = 'macrodetails/'
races = {r: target(m + r + '-male-young') for r in ('african', 'asian', 'caucasian')}
mean_race = sum(races.values()) / 3
body = V + mean_race
body += 0.6 * target(m + 'universal-male-young-averagemuscle-averageweight') + 0.4 * target(m + 'universal-male-young-maxmuscle-averageweight')
body += 0.5 * target(m + 'proportions/male-young-averagemuscle-averageweight-idealproportions')
for n, w in {'chin/chin-width-incr': .3, 'mouth/mouth-scale-depth-decr': .5, 'mouth/mouth-upperlip-volume-decr': .35, 'mouth/mouth-lowerlip-volume-decr': .35,
             'neck/neck-scale-horiz-incr': .7, 'neck/neck-scale-depth-incr': .5, 'head/head-scale-vert-decr': .25}.items(): body += w * target(n)

# Six faces. Every one is a random mix, not anybody real.
def both(n): return target(n.replace('*', 'l')) + target(n.replace('*', 'r'))
FACES = [
    ({'african': 1.0}, {'nose/nose-scale-horiz-incr': .4, 'chin/chin-prominent-incr': .5, 'cheek/*-cheek-bones-incr': .6}),
    ({'african': .8, 'caucasian': .2}, {'head/head-rectangular': .7, 'mouth/mouth-scale-horiz-incr': .5, 'chin/chin-width-incr': .6}),
    ({'african': .7, 'asian': .3}, {'head/head-oval': .7, 'nose/nose-scale-vert-incr': .4, 'cheek/*-cheek-volume-decr': .7}),
    ({'caucasian': 1.0}, {'nose/nose-hump-incr': .5, 'chin/chin-height-incr': .4, 'eyebrows/eyebrows-trans-down': .5}),
    ({'caucasian': .7, 'asian': .3}, {'head/head-square': .6, 'nose/nose-point-up': .5, 'mouth/mouth-lowerlip-volume-incr': .4}),
    ({'asian': 1.0}, {'head/head-round': .3, 'cheek/*-cheek-bones-incr': .5, 'nose/nose-scale-depth-incr': .3}),
]
head = smooth(5.9, 6.5, body[:, 1])[:, None]
neck_ring = np.unique([v for f in groups['body'] for v, _ in f]); neck_ring = neck_ring[(abs(body[neck_ring, 1] - 6.2) < 0.25) & (abs(body[neck_ring, 0]) < 0.9)]
keys = []
for mix, extra in FACES:
    d = sum(races[r] * w for r, w in mix.items()) - mean_race
    for n, w in extra.items(): d = d + w * (both(n) if '*' in n else target(n))
    keys.append((d - d[neck_ring].mean(0)) * head)          # shape only: races also differ in height, which would lift the head off

# ---------- Skeleton ----------
rig = json.load(open(RIG + 'rig.mixamo_unity.json'))
weights = json.load(open(RIG + 'weights.mixamo_unity.json'))['weights']
def cube(n): return body[np.unique([v for f in groups[n] for v, _ in f])].mean(0)
def joint(e):
    if e['strategy'] == 'CUBE': return cube(e['cube_name'])
    x, y, z = e['default_position']
    return np.array([x, z, -y]) * 10
H = {b: joint(r['head']) for b, r in rig.items()}
TAIL = {b: joint(r['tail']) for b, r in rig.items()}
order = []
def visit(b):
    order.append(b)
    for c in rig:
        if rig[c]['parent'] == b: visit(c)
visit(P + 'Root')
W = np.zeros((len(V), len(order)))
for b, l in weights.items():
    for i, w in l: W[i, order.index(b)] = w
W /= np.maximum(W.sum(1, keepdims=True), 1e-9)                 # face bones are listed on top of the head's own weight

def rot(a, b):
    return np.array(Vector(a).rotation_difference(Vector(b)).to_matrix())
def about(axis, deg): return np.array(Matrix.Rotation(np.radians(deg), 3, Vector(axis)))

# Straighten into a T-pose with relaxed fingers, and make that the rest pose.
R, O = {}, {}
for b in order:
    p = rig[b]['parent']
    Rp, Op = (R[p], O[p]) if p else (np.eye(3), np.zeros(3))
    n, side = b[len(P):], 1 if 'Left' in b else -1
    d = TAIL[b] - H[b]
    if any(n == s + k for s in ('Left', 'Right') for k in ('Arm', 'ForeArm', 'Hand')): r = rot(Rp @ d, (side, 0, 0)) @ Rp
    elif n.endswith('UpLeg') or n in ('LeftLeg', 'RightLeg'): r = rot(Rp @ d, (0, -1, 0)) @ Rp
    elif n in ('LeftFoot', 'RightFoot'): r = rot((d[0], 0, d[2]), (0, 0, 1))
    elif 'Hand' in n and 'Thumb' not in n: r = about((0, 0, 1), -side * (22 if n[-1] == '1' else 28)) @ Rp
    else: r = Rp
    R[b] = r
    O[b] = Rp @ H[b] + Op - r @ H[b]     # x' = R x + O, pivoting on the joint
posed = np.einsum('vb,bij,vj->vi', W, np.array([R[b] for b in order]), body) + W @ np.array([O[b] for b in order])
loose = W.sum(1) < 1e-6
posed[loose] = body[loose]
HJ = {b: R[b] @ H[b] + O[b] for b in order}
TJ = {b: R[b] @ TAIL[b] + O[b] for b in order}
keys = [np.einsum('vb,bij,vj->vi', W, np.array([R[b] for b in order]), k) for k in keys]

# Metres, feet on the ground, 1.82 m tall.
def used(names): return np.unique([v for n in names for f in groups[n] for v, _ in f])
skin_v = used(['body'])
lo, hi = posed[skin_v, 1].min(), posed[skin_v, 1].max()
S = 1.82 / (hi - lo)
def fit(p): return (p - np.array([0, lo, 0])) * S
posed = fit(posed)
HJ = {b: fit(p) for b, p in HJ.items()}; TJ = {b: fit(p) for b, p in TJ.items()}
keys = [k * S for k in keys]
J = lambda n: HJ[P + n]

# Merge the bones we don't animate into the nearest one we do.
KEEP = ['Hips', 'Spine', 'Spine1', 'Spine2', 'Neck', 'Head'] + [s + b for s in ('Left', 'Right') for b in ('Shoulder', 'Arm', 'ForeArm', 'Hand', 'UpLeg', 'Leg', 'Foot', 'ToeBase')]
def kept(b):
    while b and b[len(P):] not in KEEP: b = rig[b]['parent']
    return b or P + 'Hips'
bones = [P + k for k in KEEP]
W2 = np.zeros((len(V), len(bones)))
for i, b in enumerate(order): W2[:, bones.index(kept(b))] += W[:, i]

X, Y, Z = posed.T
knee, ankle, hip = J('LeftLeg')[1], J('LeftFoot')[1], J('LeftUpLeg')[1]
armW = W2[:, [bones.index(P + s + b) for s in ('Left', 'Right') for b in ('Arm', 'ForeArm', 'Hand')]].sum(1)
sleeve = abs(J('LeftArm')[0]) + 0.62 * abs(J('LeftForeArm')[0] - J('LeftArm')[0])
tights = groups['helper-tights']
tv = used(['helper-tights'])
crotch = Y[tv][(abs(X[tv]) < 0.012) & (Y[tv] > knee)].min()
hem, waist, legline = crotch + 0.045, crotch + 0.15, knee + 0.075
sock = knee - 0.075
print('knee %.2f ankle %.2f hip %.2f crotch %.2f sleeve %.2f' % (knee, ankle, hip, crotch, sleeve))

# ---------- Pieces ----------
class Piece:
    def __init__(s, faces, pos, w, uv=None, shape=None):
        s.faces, s.pos, s.w, s.uv, s.shape = faces, pos, w, uv, shape   # uv: per corner

def cut(faces, keep):
    """Sub-mesh of the faces whose every vertex passes keep; returns faces re-indexed, the vertex list."""
    fs = [f for f in faces if all(keep[v] for v, _ in f)]
    ids = np.unique([v for f in fs for v, _ in f])
    at = {v: i for i, v in enumerate(ids)}
    return [[at[v] for v, _ in f] for f in fs], ids, [[UV[t] for _, t in f] for f in fs]

def clip(faces, corner, data, field):
    """Cuts faces cleanly along field == 0 and keeps the positive side. data and corner values are interpolated."""
    data, new, out, co = [d for d in data], {}, [], []
    for f, c in zip(faces, corner):
        nf, nc = [], []
        for i in range(len(f)):
            a, b, ca, cb = f[i], f[(i + 1) % len(f)], np.array(c[i]), np.array(c[(i + 1) % len(f)])
            if field[a] >= 0: nf.append(a); nc.append(ca)
            if (field[a] >= 0) != (field[b] >= 0):
                k = (min(a, b), max(a, b)); t = field[k[0]] / (field[k[0]] - field[k[1]])
                if k not in new: new[k] = len(data); data.append(data[k[0]] * (1 - t) + data[k[1]] * t)
                ta = field[a] / (field[a] - field[b])
                nf.append(new[k]); nc.append(ca * (1 - ta) + cb * ta)
        if len(nf) > 2: out.append(nf); co.append(nc)
    ids = np.unique([v for f in out for v in f]); at = {v: i for i, v in enumerate(ids)}
    return [[at[v] for v in f] for f in out], co, np.array(data)[ids]

def neighbours(faces, n):
    nb = [set() for _ in range(n)]
    count = {}
    for f in faces:
        for a, b in zip(f, f[1:] + f[:1]):
            nb[a].add(b); nb[b].add(a)
            count[frozenset((a, b))] = count.get(frozenset((a, b)), 0) + 1
    edge = np.zeros(n, bool)
    for e, c in count.items():
        if c == 1: edge[list(e)] = True
    return [list(x) for x in nb], edge, [tuple(e) for e, c in count.items() if c == 1]

def relax(p, faces, times, pin=None):
    nb, edge, _ = neighbours(faces, len(p))
    p = p.copy()
    if not faces: raise SystemExit('empty piece')
    for _ in range(times):
        q = np.array([p[n].mean(0) for n in nb])
        for i in np.where(edge)[0]:                       # borders only slide along themselves
            e = [k for k in nb[i] if edge[k]]
            q[i] = p[e].mean(0) if e else p[i]
        if pin is not None: q[pin] = p[pin]
        p = p * 0.5 + q * 0.5
    return p

def normals(p, faces):
    n = np.zeros_like(p)
    for f in faces:
        a = sum(np.cross(p[f[i]] - p[f[0]], p[f[i + 1]] - p[f[0]]) for i in range(1, len(f) - 1))
        for v in f: n[v] += a
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)

def turned_hem(faces, p, w, depth, toward):
    """Folds every open border inwards so cloth has thickness and never shows a hole."""
    _, _, border = neighbours(faces, len(p))
    dirs = {}
    for f in faces:
        for a, b in zip(f, f[1:] + f[:1]): dirs[(a, b)] = True
    new, extra, faces = {}, [], list(faces)
    n = normals(p, faces)
    for a, b in border:
        for v in (a, b):
            if v not in new:
                new[v] = len(p) + len(extra)
                t = toward(p[v]); extra.append(p[v] - n[v] * depth + t if p[v][1] < neck[1] - 0.05 or abs(p[v][0]) > 0.15 else p[v] + (np.array([0, p[v][1] - 0.01, neck[2] + 0.01]) - p[v]) * [0.12, 1, 0.12])
    for a, b in border:
        if (a, b) in dirs: a, b = b, a
        faces.append([a, b, new[b], new[a]])
    src = sorted(new, key=new.get)
    return faces, np.vstack([p, extra]), np.vstack([w, w[src]])

def cloth(fields, times, offset, depth, toward, tidy=None, tail=None, pin=None, source=tights):
    faces, co = [[v for v, _ in f] for f in source], [[[0, 0]] * len(f) for f in source]
    d = np.hstack([posed, W2])
    for fd in fields: faces, co, d = clip(faces, co, d, fd(d[:, :3], d[:, 3:]))
    body_p, w = d[:, :3], d[:, 3:]
    p = flat = relax(body_p, faces, times, pin(body_p) if pin else None)
    # Relaxing shrinks; push anything that sank back outside the body.
    n0 = normals(body_p, faces)
    p = p + n0 * np.maximum(0, -((p - body_p) * n0).sum(1))[:, None]
    p = p + normals(p, faces) * offset(p)[:, None]
    if tidy: p = tidy(p, flat)
    nb, _, _ = neighbours(faces, len(p))
    for _ in range(2): w = 0.5 * w + 0.5 * np.array([w[k].mean(0) for k in nb])   # softer joints than bare skin
    if tail: faces, p, w = tail(faces, p, w)
    faces, p, w = turned_hem(faces, p, w, depth, toward)
    return Piece(faces, p, w)

torso_x = abs(J('LeftArm')[0])
arm_ids = [bones.index(P + s + b) for s in ('Left', 'Right') for b in ('Arm', 'ForeArm', 'Hand')]
legs = lambda q, w: 0.5 - w[:, arm_ids].sum(1)      # positive away from the arms
in_arm = armW > 0.5
# Collar: a circle around the neck, lower at the front.
neck = J('Neck')
collar_y = lambda q: neck[1] + 0.005 - 0.45 * (q[:, 2] - neck[2])   # tilted plane: high at the nape, low at the throat
def shirt_offset(p):
    arm = smooth(torso_x - 0.02, sleeve, abs(p[:, 0]))
    drop = smooth(J('Spine2')[1], hem, p[:, 1])
    collar = 1 - smooth(0.075, 0.14, np.hypot(p[:, 0], p[:, 1] - neck[1] - 0.02))
    return 0.016 + 0.022 * arm + 0.016 * drop - 0.004 * collar
def single_loop(y):
    f, _, d = clip([[v for v, _ in q] for q in groups['body']], [[[0]] * len(q) for q in groups['body']], posed, Y - y)
    link, seen, stack = {}, set(), []
    for a, b in neighbours(f, len(d))[2]:
        if max(abs(d[a][1] - y), abs(d[b][1] - y)) < 1e-4: link.setdefault(a, []).append(b); link.setdefault(b, []).append(a)
    if not link: return False
    stack = [next(iter(link))]
    while stack:
        v = stack.pop()
        if v not in seen: seen.add(v); stack += link[v]
    return len(seen) == len(link)
belt = next(y for y in np.arange(waist, J('LeftArm')[1] - 0.15, 0.01) if single_loop(y)) + 0.015   # just above where the legs part
print('belt %.2f' % belt)
chest_y = J('LeftArm')[1] - 0.13
mid = tv[(abs(X[tv]) < 0.3) & (abs(Y[tv] - chest_y) < 0.03)]
low = tv[(Y[tv] > hem) & (Y[tv] < waist)]
def drape(p, flat):
    """Below the chest the shirt hangs straight down instead of following the body."""
    k = smooth(chest_y + 0.02, chest_y - 0.14, p[:, 1]) * (abs(p[:, 0]) < 0.3)
    f = np.clip((chest_y - p[:, 1]) / (chest_y - hem), 0, 1)
    a = (1 - f) * (abs(X[mid]).max() + 0.006) + f * (abs(X[low]).max() + 0.034)
    zf = (1 - f) * (Z[mid].max() + 0.008) + f * (Z[low].max() + 0.026)
    zb = (1 - f) * (Z[mid].min() - 0.01) + f * (Z[low].min() - 0.022)
    cz, bz = (zf + zb) / 2, (zf - zb) / 2
    t = np.arctan2((flat[:, 2] - cz) / bz, flat[:, 0] / a)
    c, sn = np.cos(t), np.sin(t)
    sq = (abs(c) ** 3 + abs(sn) ** 3) ** (-1 / 3)
    wave = 1 + 0.035 * f * np.sin(t * 7 + 1) + 0.02 * f * np.sin(t * 11)
    q = p.copy(); q[:, 0] = a * c * sq * wave; q[:, 2] = cz + bz * sn * sq * wave
    return p * (1 - k[:, None]) + q * k[:, None]
def shirt_tail(faces, p, w):
    """Rings hanging from the waist to the hem, so the legs never tear the shirt."""
    border = [(a, b) for a, b in neighbours(faces, len(p))[2] if p[a][1] < belt + 0.05 and p[b][1] < belt + 0.05]
    dirs = {(a, b) for f in faces for a, b in zip(f, f[1:] + f[:1])}
    top = sorted({v for e in border for v in e}); at = {v: i for i, v in enumerate(top)}
    faces, prev, y0 = list(faces), top, p[top][:, 1].mean()
    # Even spacing round the waist: the body's own creases would fold the cloth.
    link = {v: [b for e in border for b in e if v in e and b != v] for v in top}
    loop = [top[0], link[top[0]][0]]
    while len(loop) < len(top): loop.append(next(v for v in link[loop[-1]] if v != loop[-2]))
    ang = np.unwrap([np.arctan2(p[v][2], p[v][0] * 0.65) for v in loop]); turn = np.sign(ang[-1] - ang[0]); L = len(loop)
    even = dict(zip(loop, ang[0] + turn * 2 * np.pi * np.arange(L) / L + np.mean(ang - ang[0] - turn * 2 * np.pi * np.arange(L) / L)))
    guide = np.array([[np.cos(even[v]) / 0.65, 0, np.sin(even[v])] for v in top]) * 0.12
    thigh = [bones.index(P + s + 'UpLeg') for s in ('Left', 'Right')]
    for k in range(1, 8):
        f = k / 7
        q = p[top].copy(); q[:, 1] += (hem - y0) * f; q = drape(q, guide)
        side = smooth(-0.07, 0.07, q[:, 0]); share = 0.42 * f
        ww = np.zeros((len(top), w.shape[1])); ww[:, bones.index(P + 'Hips')] = 1 - share
        ww[:, thigh[0]] = share * side; ww[:, thigh[1]] = share * (1 - side)
        ww = w[top] * (1 - min(1, f * 1.6)) + ww * min(1, f * 1.6)
        ids = list(range(len(p), len(p) + len(top))); p = np.vstack([p, q]); w = np.vstack([w, ww])
        for a, b in border:
            if (a, b) in dirs: a, b = b, a
            faces.append([prev[at[a]], prev[at[b]], ids[at[b]], ids[at[a]]])
        prev = ids
    return faces, p, w
shirt = cloth([lambda q, w: q[:, 1] - belt, lambda q, w: sleeve - abs(q[:, 0]), lambda q, w: collar_y(q) - q[:, 1]], 30, shirt_offset, 0.012,
              lambda q: np.array([-np.sign(q[0]) * 0.02, 0, 0]) if abs(q[0]) > sleeve - 0.06 else np.array([0, 0.03 if q[1] < belt else -0.006, 0]), drape, shirt_tail, lambda q: q[:, 1] > collar_y(q) - 0.035, groups['body'])
def shorts_offset(p): return 0.004 + 0.032 * smooth(hem - 0.01, legline, p[:, 1])
def split_legs(p, _):
    low = p[:, 1] < crotch - 0.01
    p[low, 0] = np.where(p[low, 0] >= 0, np.maximum(p[low, 0], 0.006), np.minimum(p[low, 0], -0.006))
    return p
shorts = cloth([legs, lambda q, w: q[:, 1] - legline, lambda q, w: hem + 0.06 - q[:, 1]], 5, shorts_offset, 0.014, lambda q: np.array([0, 0.04 if q[1] < crotch else -0.02, 0]), split_legs)
foot = ankle + 0.005
socks = cloth([legs, lambda q, w: q[:, 1] - foot + 0.05, lambda q, w: sock - q[:, 1]], 2, lambda p: 0.004 + 0.003 * smooth(sock - 0.05, sock - 0.03, p[:, 1]), 0.009, lambda q: np.array([0, -0.02 if q[1] > ankle + .1 else 0.0, 0]))
def boot_shape(p, _):
    p[:, 1] = np.maximum(p[:, 1], 0.004)
    return p
boots = cloth([lambda q, w: foot + 0.012 - q[:, 1]], 3, lambda p: np.full(len(p), 0.009), 0.007, lambda q: np.array([0, -0.01, 0]), boot_shape)

# Skin only where it shows, plus a margin under each hem.
show = ((Y > collar_y(posed) - 0.2) & (abs(X) < 0.2)) | (abs(X) > sleeve - 0.08) | ((Y < legline + 0.1) & (Y > sock - 0.06) & ~in_arm)
lips = target('mouth/mouth-upperlip-volume-incr'), target('mouth/mouth-lowerlip-volume-incr')
lips = sum(np.linalg.norm(t, axis=1) for t in lips); lips /= lips.max()
f, ids, uv = cut(groups['body'], show)
d = np.hstack([posed[ids], W2[ids], lips[ids, None]] + [k[ids] for k in keys])
q = d[:, :3]                                               # trim the shoulders just under the collar
f, uv, d = clip(f, uv, d, np.where(abs(q[:, 0]) > sleeve - 0.1, 1, np.maximum(q[:, 1] - collar_y(q) + 0.035, chest_y - 0.1 - q[:, 1])))
skin = Piece(f, d[:, :3], d[:, 3:3 + len(bones)], uv, [d[:, 4 + len(bones) + 3 * i:][:, :3] for i in range(len(keys))])
skin_lips = d[:, 3 + len(bones)]

# Eyes: flat-projected so the iris sits dead centre.
fe = groups['helper-l-eye'] + groups['helper-r-eye']
f, ids, _ = cut(fe, np.ones(len(V), bool))
ep = posed[ids]
euv = []
cen = {s: ep[np.sign(ep[:, 0]) == s].mean(0) for s in (1, -1)}
rad = max(np.ptp(ep[ep[:, 0] > 0][:, 0]), 1e-3) / 2
for q in f:
    c = cen[np.sign(ep[q[0], 0])]
    euv.append([[0.5 + (ep[v, 0] - c[0]) / rad * 0.5, 0.5 + (ep[v, 1] - c[1]) / rad * 0.5] if ep[q].mean(0)[2] > c[2] - 0.002 else [0.02, 0.02] for v in q])
eyes = Piece(f, ep, W2[ids], euv, [k[ids] for k in keys])

# ---------- Hair: shells grown from the scalp ----------
eye = J('LeftEye') if P + 'LeftEye' in HJ else cen[1]
top = Y[skin_v].max()
ear_z = J('Head')[2]
def hairline(p):
    """Positive on the scalp, in metres from the hairline."""
    z = p[:, 2] - cen[1][2]                                # 0 at the eyes, negative towards the back
    line = np.interp(z, [-0.2, -0.13, -0.095, -0.075, -0.045, -0.02, 0.03], np.array([-0.05, -0.045, -0.012, -0.005, 0.028, 0.05, 0.058]) + cen[1][1])
    return p[:, 1] - line
body_f = groups['body']
def hair(thick, noise, seed, narrow=None, start=0.0):
    keep = (Y > cen[1][1] - 0.09) & (abs(X) < 0.12)
    f, ids, uv = cut(body_f, keep)
    d = np.hstack([posed[ids], W2[ids]] + [k[ids] for k in keys])
    q = d[:, :3]
    # Ears stick out; hair doesn't grow on them.
    fd = np.minimum(hairline(q) - start, np.maximum.reduce([ear_x - 0.004 - abs(q[:, 0]), q[:, 1] - cen[1][1] - 0.028, ear_zmin - q[:, 2]]))
    if narrow: fd = np.minimum(fd, narrow - abs(q[:, 0]))
    f, uv, d = clip(f, uv, d, fd)
    q, w, shp = d[:, :3], d[:, 3:3 + len(bones)], [d[:, 3 + len(bones) + 3 * i:][:, :3] for i in range(len(keys))]
    p = relax(q, f, 3)
    n = normals(p, f)
    _, edge, _ = neighbours(f, len(p))
    rng = np.random.default_rng(seed)
    grow = smooth(-0.004, 0.03, hairline(q) - start) if not narrow else smooth(narrow, narrow * 0.5, abs(p[:, 0]))
    t = thick(p) * grow
    k = rng.normal(size=(14, 3)); k = k / np.linalg.norm(k, axis=1, keepdims=True) * noise[1]
    t = t * (1 + noise[0] * np.mean(np.sin(p @ k.T + rng.uniform(0, 6, 14)), 1) * 2.2)
    p = p + n * (np.maximum(t, 0) + np.where(edge, -0.002, 0.0015))[:, None]
    return Piece(f, p, w, uv, shp)
near_ear = (Y > cen[1][1] - 0.05) & (Y < cen[1][1] + 0.02) & (abs(X) < 0.12)
near_ear &= np.isin(np.arange(len(V)), skin_v)
ear_x = np.percentile(abs(X[near_ear]), 88)
ear_zmin = J('Head')[2] - 0.03
up = lambda p: smooth(cen[1][1] + 0.03, top, p[:, 1])
HAIR = {
    'Hair_Buzz': hair(lambda p: np.full(len(p), 0.003), (0.1, 60), 1),
    'Hair_Short': hair(lambda p: 0.006 + 0.016 * up(p), (0.35, 260), 2),
    'Hair_Afro': hair(lambda p: 0.022 + 0.03 * up(p), (0.12, 420), 3),
    'Hair_Swept': hair(lambda p: 0.005 + 0.02 * up(p) + 0.022 * up(p) * smooth(cen[1][2] - 0.1, cen[1][2] - 0.01, p[:, 2]), (0.3, 180), 4),
    'Hair_Mohawk': hair(lambda p: 0.034 * np.ones(len(p)), (0.2, 300), 5, narrow=0.036),
}

# ---------- UVs for cloth: front on the left half, back on the right ----------
def planar(pc, x0, x1, y0, y1):
    n = normals(pc.pos, pc.faces)
    pc.uv = []
    for f in pc.faces:
        back = n[f][:, 2].mean() < 0
        o = []
        for v in f:
            u = np.clip((pc.pos[v, 0] - x0) / (x1 - x0), 0.004, 0.996)
            if back: u = 1 - u                              # reads left to right from behind
            o.append([u * 0.5 + (0.5 if back else 0), np.clip((pc.pos[v, 1] - y0) / (y1 - y0), 0, 1)])
        pc.uv.append(o)
SHIRT_BOX = (-0.4, 0.4, 0.74, 1.6)   # keep in step with Look.cs
planar(shirt, *SHIRT_BOX)
planar(shorts, -0.26, 0.26, legline - 0.01, waist + 0.02)
planar(socks, -0.26, 0.26, 0.0, sock + 0.02)
planar(boots, -0.26, 0.26, 0.0, 0.2)
print('shirt box', SHIRT_BOX)

# ---------- Skin textures ----------
SZ = 1024
def raster(pc, fields):
    """Interpolates per-vertex fields over the piece's UVs."""
    out = np.zeros((SZ, SZ, fields.shape[1])); hit = np.zeros((SZ, SZ), bool)
    for f, uv in zip(pc.faces, pc.uv):
        for tri in [(0, i, i + 1) for i in range(1, len(f) - 1)]:
            t = np.array([uv[i] for i in tri]) * SZ - 0.5
            a, b = np.floor(t.min(0)).astype(int), np.ceil(t.max(0)).astype(int) + 1
            a, b = np.maximum(a, 0), np.minimum(b, SZ)
            if (b <= a).any(): continue
            gx, gy = np.meshgrid(np.arange(a[0], b[0]), np.arange(a[1], b[1]))
            d = (t[1, 1] - t[2, 1]) * (t[0, 0] - t[2, 0]) + (t[2, 0] - t[1, 0]) * (t[0, 1] - t[2, 1])
            if abs(d) < 1e-9: continue
            l0 = ((t[1, 1] - t[2, 1]) * (gx - t[2, 0]) + (t[2, 0] - t[1, 0]) * (gy - t[2, 1])) / d
            l1 = ((t[2, 1] - t[0, 1]) * (gx - t[2, 0]) + (t[0, 0] - t[2, 0]) * (gy - t[2, 1])) / d
            l2 = 1 - l0 - l1
            ok = (l0 > -0.05) & (l1 > -0.05) & (l2 > -0.05)
            vals = l0[..., None] * fields[f[tri[0]]] + l1[..., None] * fields[f[tri[1]]] + l2[..., None] * fields[f[tri[2]]]
            sl = (slice(a[1], b[1]), slice(a[0], b[0]))
            out[sl][ok] = vals[ok]; hit[sl] |= ok
    return out, hit

fields = np.column_stack([skin.pos, normals(skin.pos, skin.faces), skin_lips])
tex, hit = raster(skin, fields)
x, y, z, nx, ny, nz, lip = np.moveaxis(tex, 2, 0)
ex, ey, ez = cen[1]
rng = np.random.default_rng(7)
def blur(a, k):
    for ax in (0, 1):
        c = np.cumsum(np.pad(a, [(k + 1, k) if i == ax else (0, 0) for i in (0, 1)], mode='wrap'), ax)
        a = (np.take(c, np.arange(2 * k + 1, c.shape[ax]), ax) - np.take(c, np.arange(0, c.shape[ax] - 2 * k - 1), ax)) / (2 * k + 1)
    return a
grain = rng.normal(size=(SZ, SZ)); mottled = blur(blur(rng.normal(size=(SZ, SZ)), 9), 9); mottled /= mottled.std()
front = smooth(ez - 0.055, ez - 0.02, z)
face = front * smooth(ey - 0.16, ey - 0.12, y)
col = np.ones((SZ, SZ, 3)) * (0.93 + 0.012 * mottled + 0.012 * blur(grain, 1))[..., None]
def tint(mask, rgb): 
    global col
    col = col * (1 - mask[..., None] * (1 - np.array(rgb)))
# Warmer cheeks and nose, soft shading in the sockets and under the brow and jaw.
tint(0.5 * face * np.exp(-((abs(x) - 0.036) ** 2 + (y - ey + 0.04) ** 2) / 0.0005), (1, .86, .83))
tint(0.55 * face * np.exp(-((abs(x) - ex) ** 2 / 0.0004 + (y - ey) ** 2 / 0.00018)), (.72, .66, .66))
tint(0.35 * smooth(0.1, -0.8, ny) * smooth(ey + 0.05, ey - 0.02, y) * (y > neck[1]), (.7, .66, .66))
lipm = smooth(0.25, 0.6, lip) * face
tint(0.8 * lipm, (.86, .66, .64))
# Eyebrows: an arched band of short strokes.
arch = ey + 0.0165 + 0.004 * np.sin(np.clip((abs(x) - 0.014) / 0.042, 0, 1) * 2.4)
band = np.exp(-((y - arch) / (0.0036 - 0.0016 * smooth(0.035, 0.056, abs(x)))) ** 2) * smooth(0.011, 0.017, abs(x)) * smooth(0.057, 0.048, abs(x)) * front
tint(np.clip(band * (0.86 + 0.14 * np.clip(blur(grain, 1) * 3, -1, 1)), 0, 1), (.2, .16, .15))
# Lash line.
lash = np.exp(-(((abs(x) - ex) / 0.0165) ** 6)) * np.exp(-((y - ey - 0.0062) / 0.0022) ** 2) * front
tint(0.75 * lash, (.2, .16, .15))
# Scalp shadow so the hair edge isn't a hard line.
scal = np.stack([x, y, z], 2).reshape(-1, 3)
hl = hairline(scal).reshape(SZ, SZ)
clean = col.copy()
# Beard: jaw, chin and upper lip, clear of the lips.
jaw = smooth(ey - 0.052, ey - 0.075, y - 0.35 * np.maximum(abs(x) - 0.045, 0)) * smooth(ey - 0.155, ey - 0.13, y) * smooth(ez - 0.115, ez - 0.095, z)
dots = 0.92 + 0.08 * np.clip(grain, -1, 1)
def save(name, a):
    a = np.where(hit[..., None], a, 0)
    m2 = hit.copy()
    for _ in range(10):                                     # bleed past the UV edges
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            r, rm = np.roll(a, (dy, dx), (0, 1)), np.roll(m2, (dy, dx), (0, 1))
            new = rm & ~m2; a[new] = r[new]; m2 |= new
    a[~m2] = 0.85
    from PIL import Image
    path = f'{ROOT}/Assets/Resources/People/{name}.png'
    os.makedirs(os.path.dirname(path), exist_ok=True)
    Image.fromarray((np.clip(a[::-1], 0, 1) * 255).astype(np.uint8)).save(path)
save('Skin0', clean)
col = clean.copy(); tint(0.45 * jaw * (1 - lipm) * dots, (.45, .42, .42)); save('Skin1', col)
col = clean.copy(); tint(0.8 * jaw * (1 - lipm) * dots, (.2, .17, .16)); save('Skin2', col)
# Eye: white, brown iris, pupil, catchlight.
from PIL import Image
yy, xx = np.mgrid[0:128, 0:128] / 63.5 - 1
r = np.hypot(xx, yy)
e = np.ones((128, 128, 3)) * [.9, .88, .86]
iris, pup = smooth(.47, .42, r)[..., None], smooth(.22, .18, r)[..., None]
e = e * (1 - iris) + np.array([.27, .15, .08]) * (0.75 + 0.5 * r[..., None]) * iris
e = e * (1 - pup) + 0.015 * pup
e += smooth(.1, .05, np.hypot(xx + .13, yy + .16))[..., None]
Image.fromarray((np.clip(e, 0, 1) * 255).astype(np.uint8)).save(f'{ROOT}/Assets/Resources/People/Eye.png')

# ---------- Into Blender ----------
bpy.ops.wm.read_factory_settings(use_empty=True)
B = lambda p: Vector((p[0], -p[2], p[1]))
arm = bpy.data.armatures.new('Armature'); ao = bpy.data.objects.new('Armature', arm)
bpy.context.collection.objects.link(ao); bpy.context.view_layer.objects.active = ao
bpy.ops.object.mode_set(mode='EDIT')
for b in bones:
    e2 = arm.edit_bones.new(b); e2.head = B(HJ[b]); e2.tail = B(TJ[b])
    if (e2.tail - e2.head).length < 0.01: e2.tail = e2.head + Vector((0, 0, 0.05))
for b in bones:
    p = kept(rig[b]['parent']) if b != P + 'Hips' else None
    if p: arm.edit_bones[b].parent = arm.edit_bones[p]
bpy.ops.object.mode_set(mode='OBJECT')
def make(name, pieces):
    """One object from [(material, piece)], skinned, with face shapes where a piece has them."""
    me = bpy.data.meshes.new(name); pos, faces, mats, uvs, ws, base = [], [], [], [], [], 0
    for i, (mat, pc) in enumerate(pieces):
        me.materials.append(bpy.data.materials.get(mat) or bpy.data.materials.new(mat))
        pos += [B(p) for p in pc.pos]; ws.append(pc.w)
        for f, uv in zip(pc.faces, pc.uv): faces.append([v + base for v in f]); mats.append(i); uvs += list(uv)
        base += len(pc.pos)
    me.from_pydata(pos, [], faces)
    me.polygons.foreach_set('material_index', mats); me.polygons.foreach_set('use_smooth', [True] * len(faces))
    lay = me.uv_layers.new(name='UV'); lay.data.foreach_set('uv', np.array(uvs).ravel())
    ob = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(ob)
    w = np.vstack(ws)
    keep4 = np.argsort(-w, 1)[:, :4]
    vg = [ob.vertex_groups.new(name=b) for b in bones]
    for v in range(len(w)):
        t = w[v, keep4[v]]; t = t / t.sum()
        for k, x2 in zip(keep4[v], t):
            if x2 > 0.01: vg[k].add([v], float(x2), 'REPLACE')
    if pieces[0][1].shape is not None:
        ob.shape_key_add(name='Basis')
        for k in range(len(FACES)):
            sk = ob.shape_key_add(name=f'Face{k}'); base = 0
            for _, pc in pieces:
                for i, d in enumerate(pc.shape[k]): sk.data[base + i].co = B(pc.pos[i] + d)
                base += len(pc.pos)
    ob.parent = ao; mod = ob.modifiers.new('Armature', 'ARMATURE'); mod.object = ao
    me.update()
    print(name, len(pos), 'verts', sum(len(f) - 2 for f in faces), 'tris')
    return ob
parts = [make('Body', [('Skin', skin), ('Eyes', eyes)]), make('Kit', [('Shirt', shirt), ('Shorts', shorts), ('Socks', socks), ('Boots', boots)])]
hairs_ob = {n: make(n, [('Hair', p)]) for n, p in HAIR.items()}

for o in bpy.data.objects: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=ROOT + '/Assets/Mixamo/player.fbx', use_selection=True, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False,
                         bake_anim=False, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='OFF', use_mesh_modifiers=False, primary_bone_axis='Y', secondary_bone_axis='X')
if PREVIEW: exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'preview.py')).read())
