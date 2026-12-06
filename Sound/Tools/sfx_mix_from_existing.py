# 기존 효과음을 잘라·늘려·겹쳐서(+필요한 곳만 합성음을 얹어) 비어 있는 SfxPlayer 자리를 채운다.
import os, sys
import numpy as np
import soundfile as sf
from scipy import signal

SR = 44100
SFX = r'c:/Users/dorty/OneDrive/바탕 화면/유니티 게임/RPG-game-main/Assets/Resources/Audio/Sfx/'
OUT = SFX if len(sys.argv) < 2 else sys.argv[1]
rng = np.random.default_rng(7)


# ---------------------------------------------------------------- 기본 도구
def load(name):
    d, sr = sf.read(SFX + name + '.wav', always_2d=True)
    d = d.mean(1)
    if sr != SR:
        d = signal.resample_poly(d, SR, sr)
    return d.astype(np.float64)


def cut(d, a, b=None):
    a = int(a * SR); b = len(d) if b is None else int(b * SR)
    return d[a:b].copy()


def speed(d, f):
    """f>1: 빠르고 높게, f<1: 느리고 낮게(테이프처럼)."""
    up, down = 1000, int(round(1000 * f))
    return signal.resample_poly(d, up, down)


def gain(d, db):
    return d * 10 ** (db / 20)


def fade(d, fin=0.005, fout=0.05):
    d = d.copy(); n = len(d)
    i = min(n, int(fin * SR)); o = min(n, int(fout * SR))
    if i: d[:i] *= np.linspace(0, 1, i)
    if o: d[-o:] *= np.linspace(1, 0, o) ** 1.5
    return d


def lp(d, hz, order=4):
    b, a = signal.butter(order, hz / (SR / 2), 'low'); return signal.lfilter(b, a, d)


def hp(d, hz, order=4):
    b, a = signal.butter(order, hz / (SR / 2), 'high'); return signal.lfilter(b, a, d)


def bp(d, lo, hi, order=3):
    b, a = signal.butter(order, [lo / (SR / 2), hi / (SR / 2)], 'band'); return signal.lfilter(b, a, d)


def env(n, attack, decay_tau):
    t = np.arange(n) / SR
    e = np.minimum(1, t / max(attack, 1e-4)) * np.exp(-np.maximum(0, t - attack) / decay_tau)
    return e


def silence(sec):
    return np.zeros(int(sec * SR))


def mix(length, *layers):
    """layers: (소리, 시작 초, dB)"""
    out = np.zeros(int(length * SR))
    for d, at, db in layers:
        s = int(at * SR)
        if s >= len(out): continue
        seg = gain(d, db)[: len(out) - s]
        out[s:s + len(seg)] += seg
    return out


def reverb(d, wet=0.25, length=1.2, damp=3000):
    n = int(length * SR)
    ir = rng.standard_normal(n) * np.exp(-np.arange(n) / SR / (length / 5))
    ir = lp(ir, damp)
    ir /= np.abs(ir).sum() ** 0.5 * 8
    dry = np.concatenate([d, np.zeros(n)])
    w = signal.fftconvolve(d, ir)[: len(dry)]
    w = np.pad(w, (0, len(dry) - len(w)))
    return dry * (1 - wet) + w * wet * 6


def finish(d, peak=0.85, tail_db=-60):
    d = d - np.mean(d)
    m = np.abs(d).max()
    if m > 0: d = d / m * peak
    # 끝의 무음 잘라 내기
    thr = 10 ** (tail_db / 20)
    idx = np.where(np.abs(d) > thr)[0]
    if len(idx): d = d[: idx[-1] + int(0.02 * SR)]
    return fade(d, 0.002, 0.03)


def save(name, d, peak=0.85):
    d = finish(d, peak)
    sf.write(OUT + name + '.wav', d.astype(np.float32), SR, subtype='PCM_16')
    print(f'{name:22s} {len(d) / SR:5.2f}s')


# ---------------------------------------------------------------- 합성 재료(원본에 없는 소리만)
def noise(sec):
    return rng.standard_normal(int(sec * SR))


def sine(freq, sec, phase=0):
    t = np.arange(int(sec * SR)) / SR
    f = np.broadcast_to(freq, t.shape) if np.ndim(freq) else np.full(t.shape, freq)
    return np.sin(2 * np.pi * np.cumsum(f) / SR + phase)


def bell(freq, sec=1.2, tau=0.35, bright=1.0):
    """종·차임: 배음이 조금씩 어긋난 사인파 + 빠른 감쇠."""
    n = int(sec * SR); out = np.zeros(n)
    for ratio, amp, tm in ((1, 1, 1), (2.01, 0.5 * bright, 0.6), (3.02, 0.25 * bright, 0.4), (4.17, 0.15 * bright, 0.25), (5.43, 0.08 * bright, 0.18)):
        out += amp * sine(freq * ratio, sec) * env(n, 0.002, tau * tm)
    return out


def boom(sec=0.9, f0=70, f1=38):
    n = int(sec * SR)
    f = np.geomspace(f0, f1, n)
    return sine(f, sec) * env(n, 0.004, sec / 4)


def splash(sec=0.6, bright=4000):
    n = int(sec * SR)
    return lp(hp(noise(sec), 300), bright) * env(n, 0.003, sec / 5)


def bubbles(sec, rate=18, lo=300, hi=900, seed=1):
    r = np.random.default_rng(seed)
    out = np.zeros(int(sec * SR))
    t = 0.0
    while t < sec:
        f = r.uniform(lo, hi); dur = r.uniform(0.03, 0.08)
        n = int(dur * SR)
        b = sine(np.linspace(f, f * r.uniform(1.4, 2.2), n), dur) * env(n, 0.002, dur / 3)
        s = int(t * SR); out[s:s + n] += b[: len(out) - s] * r.uniform(0.4, 1)
        t += r.exponential(1 / rate)
    return out


def gulp(f=180):
    n = int(0.16 * SR)
    return sine(np.linspace(f * 1.6, f, n), 0.16) * env(n, 0.01, 0.04) + lp(noise(0.16), 600) * env(n, 0.005, 0.03) * 0.3


def flap(sec=1.0, rate=11):
    out = np.zeros(int(sec * SR)); t = 0.0; k = 0
    while t < sec:
        n = int(0.05 * SR)
        b = bp(noise(0.05), 400, 2600) * env(n, 0.004, 0.012)
        s = int(t * SR); out[s:s + n] += b[: len(out) - s] * (1 - t / sec) ** 0.7
        t += 1 / (rate * (1 - 0.3 * t / sec)) * rng.uniform(0.85, 1.15); k += 1
    return out


# ---------------------------------------------------------------- 재료
A = {n: load(n) for n in (
    'skill_w', 'skill_a', 'skill_d', 'skill_e', 'necrosia_dash', 'necrosia_z_attack', 'monster_hit', 'ui_move',
    'title_cross_strike', 'lunabel_scythe_impact', 'lunabel_scythe_swing', 'lunabel_blood_pillar', 'lunabel_blood_hand',
    'lunabel_transform', 'lunabel_orb_burst', 'lunabel_orb_charge', 'lunabel_teleport', 'lunabel_vortex',
    'lunabel_laser_charge', 'lunabel_laser_fire', 'lunabel_thorn', 'lunabel_tornado', 'lunabel_defeat',
    'alias_finale_start', 'sand_dragon_roar', 'hill_tremor', 'lunabel_orb_throw')}

# ================================================================ 네크로시아
# S 어둠의 주먹: 악마의 손이 모이는 소리(낮춤) → 무거운 주먹 착탄(피의 기둥 머리 + 낮은 붐)
s_whoosh = fade(speed(cut(A['skill_w'], 0.45, 0.95), 0.85), 0.01, 0.12)
s_hit = fade(speed(cut(A['lunabel_blood_pillar'], 0.70, 1.13), 0.8), 0.001, 0.2)
save('skill_s', mix(1.3, (s_whoosh, 0, -3), (lp(speed(A['necrosia_dash'], 0.8), 3000), 0.1, -6),
                   (s_hit, 0.42, 0), (boom(0.8, 80, 35), 0.42, -2), (cut(A['lunabel_scythe_impact'], 0.05, 0.6), 0.44, -8)))

# R 사신 강림: 변신 합창(낮춤) 위로 사신이 솟고 → 낫 두 번 쓸기 → 땅을 찍는 대폭발
r_choir = fade(speed(cut(A['lunabel_transform'], 0.0, 1.6), 0.82), 0.05, 0.4)
r_swing = speed(A['lunabel_scythe_swing'], 0.78)
r_chop = speed(cut(A['title_cross_strike'], 0, 1.4), 0.85)
r_burst = speed(cut(A['lunabel_orb_burst'], 0.2, 2.0), 0.85)
save('skill_r', reverb(mix(3.4, (r_choir, 0, -5), (r_swing, 0.95, 4), (speed(A['lunabel_scythe_swing'], 0.72), 1.45, 4),
                           (r_chop, 2.05, 0), (r_burst, 2.08, -3), (boom(1.3, 75, 30), 2.05, 0)), 0.18, 1.0))

# ================================================================ 아이템·진행
potion = mix(1.1, (hp(bp(noise(0.03), 1500, 6000), 800) * env(int(0.03 * SR), 0.001, 0.006), 0, -2),  # 코르크
             (gulp(190), 0.18, -3), (gulp(170), 0.36, -3),
             (bell(1318, 0.7, 0.25), 0.55, -9), (bell(1760, 0.6, 0.2), 0.62, -11),
             (hp(cut(A['lunabel_orb_charge'], 0.3, 0.9), 3000), 0.5, -16))
save('potion_drink', potion, 0.7)

lv = [bell(f, 1.4, 0.45) for f in (523.3, 659.3, 784.0, 1046.5)]
shimmer = fade(hp(speed(cut(A['lunabel_orb_charge'], 0.1, 1.2), 1.15), 2500), 0.2, 0.5)
save('level_up', reverb(mix(2.2, (lv[0], 0, -4), (lv[1], 0.09, -4), (lv[2], 0.18, -4), (lv[3], 0.27, -2),
                            (bell(1568, 1.6, 0.6, 0.6), 0.36, -6), (shimmer, 0.05, -10)), 0.3, 1.4), 0.75)

save('item_pickup', mix(0.6, (speed(A['ui_move'], 1.6), 0, -6), (bell(1975, 0.5, 0.12), 0.01, -2),
                        (bell(2637, 0.5, 0.1), 0.06, -5)), 0.65)

qc = [bell(f, 2.2, 0.7, 0.8) for f in (392.0, 493.9, 587.3, 784.0)]
save('quest_complete', reverb(mix(2.8, (qc[0], 0, -4), (qc[1], 0.14, -4), (qc[2], 0.28, -4),
                                  (qc[3], 0.5, -2), (qc[1] * 0.6, 0.5, -6), (qc[2] * 0.6, 0.5, -6),
                                  (lp(speed(cut(A['alias_finale_start'], 0.3, 2.2), 1.2), 1800), 0.4, -14)), 0.35, 1.6), 0.75)

# 포탈: 순간이동 웅웅거림 + 소용돌이(점점 높아짐) → 통과하는 펑
vort = cut(A['lunabel_vortex'], 0.0, 1.2)
vort = signal.resample(vort, int(len(vort) * 0.9)) if False else speed(vort, 1.1)
save('portal_enter', mix(1.6, (fade(A['lunabel_teleport'], 0.05, 0.2), 0, -2), (fade(vort, 0.2, 0.2), 0.05, -6),
                         (speed(A['lunabel_orb_throw'] if 'lunabel_orb_throw' in A else A['lunabel_thorn'], 1.0), 1.0, -6),
                         (bell(880, 0.6, 0.15), 1.05, -10)))

# ================================================================ 리듬·연출·마을
save('rhythm_hit', mix(0.32, (cut(A['monster_hit'], 0.15, 0.4), 0, -4), (bell(1568, 0.3, 0.06, 1.2), 0, -4),
                       (speed(A['ui_move'], 1.3), 0, -8)), 0.8)
save('rhythm_miss', mix(0.4, (lp(speed(A['ui_move'], 0.55), 900), 0, 0), (sine(np.linspace(220, 140, int(0.3 * SR)), 0.3) * env(int(0.3 * SR), 0.005, 0.08), 0.02, -8)), 0.55)

save('story_impact', reverb(mix(1.8, (cut(A['title_cross_strike'], 0, 1.6), 0, 0), (cut(A['lunabel_scythe_impact'], 0.05), 0.0, -4),
                                (boom(1.4, 70, 28), 0, 0), (bell(2960, 1.2, 0.5, 0.4), 0.02, -16)), 0.3, 1.5))

save('pigeon_flap', mix(1.1, (flap(1.0, 12), 0, 0), (flap(0.9, 10), 0.08, -4), (flap(0.7, 13), 0.15, -6)), 0.6)
save('npc_greet', reverb(mix(0.7, (bell(784, 0.6, 0.18), 0, -3), (bell(1046.5, 0.6, 0.2), 0.11, -3)), 0.25, 0.8), 0.55)

# 분수 반복음(8초, 끝과 처음을 겹쳐 이음매 없이)
L = 8.0; X = 1.0
water = lp(hp(noise(L + X), 250), 5000)
water = water * (0.8 + 0.2 * lp(noise(L + X), 3) / np.abs(lp(noise(L + X), 3)).max())
drops = bubbles(L + X, rate=14, lo=700, hi=2200, seed=3) * 0.6 + bubbles(L + X, rate=6, lo=300, hi=700, seed=5) * 0.5
fl = water * 0.55 + drops
n, x = int(L * SR), int(X * SR)
loop = fl[:n].copy()
loop[:x] = loop[:x] * np.linspace(0, 1, x) + fl[n:n + x] * np.linspace(1, 0, x)
loop = loop / np.abs(loop).max() * 0.6
sf.write(OUT + 'fountain_loop.wav', loop.astype(np.float32), SR, subtype='PCM_16'); print('fountain_loop          8.00s (loop)')

# ================================================================ 슬라임킹
save('slime_cannon_charge', mix(1.3, (lp(speed(A['lunabel_laser_charge'], 0.75), 1600), 0, 0),
                                (bubbles(1.2, 26, 150, 500, 9), 0.05, -4), (lp(speed(A['lunabel_vortex'], 0.7), 900), 0.1, -10)))
save('slime_cannon_fire', mix(1.2, (lp(cut(A['lunabel_laser_fire'], 0, 1.0), 2500), 0, 0), (splash(0.8, 5000), 0, -2),
                              (boom(0.6, 90, 45), 0, -4), (bubbles(0.6, 30, 200, 600, 11), 0.15, -10)))

# ================================================================ 아쿠아
water_sw = lambda sec: lp(hp(noise(sec), 300), 3500)
save('aqua_drill_charge', mix(1.3, (fade(speed(cut(A['lunabel_vortex'], 0.2, 1.4), 1.05), 0.3, 0.1), 0, -2),
                              (water_sw(1.2) * np.linspace(0.1, 1, int(1.2 * SR)), 0, -8), (bubbles(1.1, 20, 300, 900, 4), 0.1, -10)))
save('aqua_drill_dash', mix(0.8, (cut(A['necrosia_dash'], 0, 0.57), 0, -2), (bp(cut(A['lunabel_tornado'], 0.1, 0.8), 300, 4000), 0, -3),
                            (splash(0.5, 3500), 0.05, -8)))
suck = speed(cut(A['lunabel_vortex'], 0, 1.56), 0.8)
save('aqua_suction', mix(2.2, (fade(lp(suck, 2500), 0.3, 0.4), 0, 0), (fade(speed(A['lunabel_orb_burst'][::-1][: int(1.6 * SR)], 0.9), 0.4, 0.1), 0.1, -8),
                         (water_sw(2.0) * env(int(2 * SR), 0.6, 1.0), 0, -8)))
save('aqua_trap', mix(1.0, (lp(A['lunabel_blood_hand'], 1400), 0, 0), (bubbles(0.8, 30, 200, 700, 13), 0.05, -4),
                      (sine(np.linspace(160, 90, int(0.35 * SR)), 0.35) * env(int(0.35 * SR), 0.01, 0.1), 0.3, -4)))
save('aqua_trap_burst', mix(0.9, (lp(cut(A['lunabel_orb_burst'], 0.25, 1.1), 3000), 0, -2), (splash(0.8, 6000), 0, 0),
                            (bubbles(0.6, 40, 400, 1400, 17), 0.05, -8)))
th = lp(speed(A['lunabel_thorn'], 0.85), 6000)
save('aqua_lance', mix(1.0, *[(th, 0.07 * i, -2 - i) for i in range(5)], (splash(0.4, 5000), 0.0, -12)))
save('aqua_lightning', mix(1.3, (hp(cut(A['lunabel_laser_fire'], 0, 0.5), 1500), 0, 0), (cut(A['title_cross_strike'], 0, 1.2), 0.02, -6),
                           (boom(1.0, 60, 30), 0.02, -3), (hp(noise(0.5), 3000) * env(int(0.5 * SR), 0.001, 0.08), 0.0, -10)))
save('aqua_phase2', reverb(mix(3.0, (lp(speed(cut(A['lunabel_transform'], 0, 2.6), 1.08), 3500), 0, 0),
                                (water_sw(2.8) * env(int(2.8 * SR), 1.2, 1.2), 0, -6), (splash(1.4, 3000), 1.2, -4),
                                (boom(1.2, 60, 30), 1.2, -4)), 0.25, 1.4))
save('aqua_defeat', reverb(mix(2.8, (fade(speed(A['lunabel_defeat'], 1.08), 0.01, 0.4), 0, -2), (splash(1.2, 2500), 0.15, -4),
                                (lp(speed(cut(A['lunabel_transform'], 2.0, 3.5), 1.1), 1500)[::-1] * 0 + fade(lp(speed(cut(A['lunabel_transform'], 2.0, 3.5), 1.1), 1500), 0.3, 0.6), 0.3, -10),
                                (bubbles(2.0, 4, 500, 1300, 21), 0.8, -10)), 0.3, 1.6))
