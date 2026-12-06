# 3차: 타격음(일반·치명타·처치 변형)과 재질별 발자국. sfxmix.py의 도구를 쓴다.
import sys, os
import numpy as np
import soundfile as sf
from scipy import signal

HERE = os.path.dirname(os.path.abspath(__file__))
src = open(os.path.join(HERE, 'sfxmix.py'), encoding='utf-8').read()
exec(src.split('# ---------------------------------------------------------------- 재료')[0])
OUT = SFX if len(sys.argv) < 2 else sys.argv[1]

A = {n: load(n) for n in ('monster_hit', 'lunabel_scythe_impact', 'necrosia_z_attack', 'lunabel_blood_pillar', 'lunabel_thorn', 'necrosia_jump')}


def onset(d, thr=0.08):
    i = np.argmax(np.abs(d) > thr * np.abs(d).max())
    return d[max(0, i - int(0.003 * SR)):]


hit = onset(A['monster_hit'])
imp = onset(cut(A['lunabel_scythe_impact'], 0.0))
zat = onset(A['necrosia_z_attack'])


def thud(sec=0.18, f0=150, f1=60, tau=0.05):
    n = int(sec * SR)
    return sine(np.geomspace(f0, f1, n), sec) * env(n, 0.002, tau)


# ---------------------------------------------------------------- 타격음
normals = [
    mix(0.4, (hit, 0, 0), (thud(0.2, 160, 70), 0, -8)),
    mix(0.4, (speed(hit, 1.07), 0, 0), (lp(speed(imp, 1.2), 3000)[: int(0.25 * SR)], 0.0, -12), (thud(0.2, 175, 75), 0, -9)),
    mix(0.4, (speed(hit, 0.93), 0, 0), (hp(zat[: int(0.12 * SR)], 2500), 0, -14), (thud(0.2, 140, 60), 0, -7)),
]
for i, d in enumerate(normals): save(f'hit_normal_{i + 1}', fade(d, 0.001, 0.08), 0.8)

crits = [
    mix(0.6, (hit, 0, 0), (speed(imp, 1.05)[: int(0.45 * SR)], 0, -4), (bell(1480, 0.5, 0.12, 1.3), 0, -10),
        (hp(zat[: int(0.15 * SR)], 2000), 0, -8), (thud(0.25, 190, 60, 0.07), 0, -5)),
    mix(0.6, (speed(hit, 1.05), 0, 0), (speed(imp, 0.95)[: int(0.45 * SR)], 0, -4), (bell(1760, 0.5, 0.1, 1.3), 0, -11),
        (speed(A['lunabel_thorn'], 1.1), 0, -12), (thud(0.25, 200, 65, 0.07), 0, -5)),
]
for i, d in enumerate(crits): save(f'hit_critical_{i + 1}', fade(d, 0.001, 0.1), 0.85)

kpill = lp(speed(onset(cut(A['lunabel_blood_pillar'], 0.6)), 0.9), 2500)[: int(0.5 * SR)]
kills = [
    mix(0.8, (speed(hit, 0.9), 0, 0), (boom(0.6, 95, 38), 0, -2), (kpill, 0.02, -8), (speed(imp, 0.85)[: int(0.5 * SR)], 0, -6)),
    mix(0.8, (speed(hit, 0.85), 0, 0), (boom(0.6, 85, 35), 0, -2), (kpill, 0.02, -9), (speed(imp, 0.8)[: int(0.5 * SR)], 0, -6),
        (hp(noise(0.3), 2500) * env(int(0.3 * SR), 0.002, 0.06), 0, -16)),
]
for i, d in enumerate(kills): save(f'hit_kill_{i + 1}', fade(d, 0.001, 0.15), 0.9)


# ---------------------------------------------------------------- 발자국
# 뒤꿈치 → 앞꿈치(30~55ms 뒤) 두 번 닿는 소리에 재질 질감을 입힌다. 변형마다 간격·세기·음색을 조금씩 바꾼다.
def crunch(sec, density, lo, hi, seed, tau):
    r = np.random.default_rng(seed)
    n = int(sec * SR)
    imp_ = np.zeros(n)
    k = int(density * sec)
    pos = np.clip((r.exponential(tau, k) * SR).astype(int), 0, n - 1)
    imp_[pos] += r.uniform(0.3, 1, k) * r.choice([-1, 1], k)
    return bp(imp_, lo, hi, 2)


def contact(surface, seed, strength=1.0):
    r = np.random.default_rng(seed)
    if surface == 'grass':
        sec = 0.16
        body = thud(sec, 120, 70, 0.025) * 0.5
        tex = bp(noise(sec), 1500, 6500) * env(int(sec * SR), 0.004, 0.035) * 0.6 + crunch(sec, 900, 2500, 8000, seed, 0.03) * 0.5
    elif surface == 'stone':
        sec = 0.12
        body = thud(sec, 220, 110, 0.012) * 0.6
        tex = bp(noise(sec), 2000, 9000) * env(int(sec * SR), 0.0005, 0.008) * 0.9
        for f in (r.uniform(1800, 2300), r.uniform(3100, 3600)):
            b, a = signal.iirpeak(f, 25, SR); tex += signal.lfilter(b, a, tex) * 0.6
    elif surface == 'sand':
        sec = 0.2
        body = thud(sec, 100, 55, 0.03) * 0.35
        tex = crunch(sec, 3500, 1500, 7000, seed, 0.05) * 0.9 + bp(noise(sec), 800, 4000) * env(int(sec * SR), 0.01, 0.05) * 0.3
    elif surface == 'wet':
        sec = 0.26
        body = thud(sec, 110, 60, 0.03) * 0.35
        n = int(sec * SR)
        tex = lp(hp(noise(sec), 400), 5000) * env(n, 0.003, 0.05) * 0.7
        tex += bubbles(sec, 25, 600, 1600, seed) * 0.35
    else:  # wood
        sec = 0.16
        n = int(sec * SR)
        body = np.zeros(n)
        for f, a, t in ((r.uniform(180, 210), 1, 0.05), (r.uniform(410, 450), 0.5, 0.035), (r.uniform(780, 860), 0.25, 0.02)):
            body += a * sine(f, sec) * env(n, 0.001, t)
        body *= 0.6
        tex = bp(noise(sec), 1500, 6000) * env(n, 0.0005, 0.006) * 0.5
    d = body + tex
    return d * strength


SURF = ['grass', 'stone', 'sand', 'wet', 'wood']
for si, s in enumerate(SURF):
    for v in range(4):
        r = np.random.default_rng(100 + si * 10 + v)
        heel = contact(s, 1000 + si * 37 + v * 3, 1.0)
        toe = contact(s, 2000 + si * 41 + v * 5, r.uniform(0.45, 0.7))
        gap = r.uniform(0.03, 0.055)
        d = mix(len(heel) / SR + gap + 0.05, (heel, 0, 0), (lp(toe, 6000), gap, 0))
        d = lp(d, {'grass': 3200, 'stone': 6000, 'sand': 4200, 'wet': 4500, 'wood': 5000}[s], 2)
        save(f'footstep_{s}_{v + 1}', fade(d, 0.001, 0.04), 0.7)
