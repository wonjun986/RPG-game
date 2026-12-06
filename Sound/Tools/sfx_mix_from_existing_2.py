# 2차: 보스 패턴·방 장치 효과음. sfxmix.py의 도구를 그대로 쓴다(그 파일의 재료 로드/1차 생성은 건너뛴다).
import sys, os
import numpy as np
import soundfile as sf
from scipy import signal

HERE = os.path.dirname(os.path.abspath(__file__))
src = open(os.path.join(HERE, 'sfxmix.py'), encoding='utf-8').read()
tools = src.split('# ---------------------------------------------------------------- 재료')[0]
exec(tools)
OUT = SFX if len(sys.argv) < 2 else sys.argv[1]

A = {n: load(n) for n in (
    'hill_tremor', 'lunabel_scythe_impact', 'lunabel_blood_pillar', 'lunabel_laser_charge', 'lunabel_laser_fire',
    'lunabel_orb_charge', 'lunabel_orb_burst', 'lunabel_tornado', 'lunabel_teleport', 'lunabel_thorn', 'lunabel_defeat',
    'lunabel_blood_hand', 'lunabel_orb_throw', 'lunabel_scythe_swing', 'sand_dragon_roar', 'alias_finale_start',
    'alias_attack', 'title_cross_strike', 'monster_hit', 'skill_e', 'skill_a', 'ui_move')}


def sand_hiss(sec, lo=900, hi=7000):
    n = int(sec * SR)
    wob = 0.7 + 0.3 * np.sin(2 * np.pi * np.cumsum(np.full(n, 3.3)) / SR) * np.sin(2 * np.pi * np.arange(n) / SR * 0.7)
    return bp(noise(sec), lo, hi) * wob


def creak(sec=0.7, f0=170, f1=260):
    """나무 경첩 삐걱임: 마찰(빠른 펄스 열)을 공명 필터로."""
    n = int(sec * SR); out = np.zeros(n)
    f = np.linspace(f0, f1, n) * (1 + 0.08 * np.sin(np.arange(n) / SR * 2 * np.pi * 7))
    ph = np.cumsum(f) / SR
    pulses = (np.diff(np.floor(ph), prepend=0) > 0).astype(float) * rng.uniform(0.5, 1, n)
    for fr, q in ((620, 8), (1300, 10), (2400, 12)):
        b, a = signal.iirpeak(fr, q, SR); out += signal.lfilter(b, a, pulses)
    return out * env(n, 0.05, sec / 2)


# ================================================================ 모래룡
save('sand_dragon_slam', mix(1.5, (cut(A['hill_tremor'], 0, 1.4), 0, -2), (speed(cut(A['lunabel_scythe_impact'], 0.05), 0.7), 0, -3),
                             (boom(1.0, 65, 30), 0, 0), (lp(sand_hiss(1.0), 4000) * env(int(SR), 0.01, 0.3), 0.02, -6)))
tail_rumble = fade(lp(speed(cut(A['hill_tremor'], 0, 0.8), 0.7), 900), 0.25, 0.05)
save('sand_dragon_tail', mix(1.6, (tail_rumble, 0, -6), (speed(cut(A['lunabel_blood_pillar'], 0.55), 0.75), 0.45, 0),
                             (sand_hiss(0.9) * env(int(0.9 * SR), 0.005, 0.3), 0.5, -4), (boom(0.7, 70, 35), 0.5, -4)))
save('sand_dragon_beam_charge', mix(1.3, (speed(A['lunabel_laser_charge'], 1.1), 0, 0),
                                    (fade(hp(cut(A['lunabel_orb_charge'], 0.1, 1.2), 2500), 0.3, 0.1), 0, -6),
                                    (sand_hiss(1.1) * np.linspace(0, 1, int(1.1 * SR)), 0.1, -14)))
beam_body = speed(A['lunabel_laser_fire'], 0.85)
save('sand_dragon_beam', mix(1.8, (beam_body, 0, 0), (sand_hiss(1.6) * env(int(1.6 * SR), 0.05, 0.9), 0, -5),
                             (boom(1.2, 60, 30), 0.05, -3), (lp(cut(A['hill_tremor'], 0.2, 1.6), 1200), 0.1, -8)))
whirl = fade(lp(speed(A['lunabel_tornado'], 0.8), 3500), 0.25, 0.5)
save('sand_whirlwind', mix(2.0, (whirl, 0, -2), (fade(sand_hiss(1.9, 1200, 8000), 0.4, 0.8), 0, -6)))
roar_tail = fade(lp(speed(cut(A['sand_dragon_roar'], 2.6, 5.1), 0.82), 2500), 0.05, 1.2)
save('sand_dragon_defeat', reverb(mix(3.6, (roar_tail, 0, 0), (cut(A['hill_tremor'], 0, 2.2), 0.6, -5),
                                      (fade(lp(sand_hiss(2.8, 500, 5000), 3000), 0.5, 1.5), 0.5, -6), (boom(1.5, 55, 25), 0.6, -2)), 0.2, 1.4))

# ================================================================ 알리아스
save('alias_awaken', reverb(mix(2.6, (speed(A['alias_finale_start'], 0.9), 0, 0), (speed(cut(A['lunabel_orb_burst'], 0.2, 2.0), 0.8), 0.05, -4),
                                (boom(1.4, 70, 28), 0.05, 0)), 0.25, 1.5))
save('alias_dark_pillar', mix(0.9, (lp(speed(cut(A['lunabel_blood_pillar'], 0.6), 0.85), 2800), 0, 0), (boom(0.6, 75, 40), 0.02, -6)))
circle = mix(2.0, (fade(speed(A['lunabel_laser_charge'], 0.7), 0.3, 0.3), 0, -2), (fade(A['lunabel_teleport'], 0.1, 0.3), 0, -3),
             (bell(98, 2.0, 0.9, 0.5), 0.1, -8), (bell(146.8, 2.0, 0.9, 0.5), 0.2, -10))
save('alias_magic_circle', reverb(circle, 0.3, 1.6))
save('alias_sword_fall', mix(1.0, (fade(speed(A['lunabel_orb_throw'], 0.8), 0.05, 0.05)[: int(0.35 * SR)], 0, -6),
                             (cut(A['title_cross_strike'], 0, 0.7), 0.28, 0), (boom(0.6, 90, 40), 0.28, -4)))
save('alias_sword_break', mix(0.8, (cut(A['monster_hit'], 0.12, 0.5), 0, -3), (speed(A['lunabel_thorn'], 0.8), 0, -2),
                              (hp(noise(0.5), 3500) * env(int(0.5 * SR), 0.001, 0.08), 0, -8),
                              (bell(1480, 0.6, 0.15, 1.4), 0, -12), (bell(2210, 0.5, 0.12, 1.4), 0.02, -14)))
save('alias_chain_bind', mix(1.3, (fade(cut(A['skill_e'], 2.3, 3.4), 0.01, 0.3), 0, 0), (speed(A['ui_move'], 0.6), 0.02, -10)))
save('alias_ritual_slash', mix(0.45, (fade(speed(cut(A['skill_a'], 0.1, 0.55), 1.12), 0.002, 0.12), 0, 0)), 0.7)
save('alias_defeat', reverb(mix(2.8, (fade(speed(A['lunabel_defeat'], 0.72), 0.01, 0.3), 0, -2),
                                (speed(cut(A['lunabel_scythe_impact'], 0.05), 0.9), 0.55, -4), (speed(cut(A['lunabel_scythe_impact'], 0.05), 1.15), 0.78, -7),
                                (speed(cut(A['lunabel_scythe_impact'], 0.05), 1.0), 1.0, -9), (boom(1.0, 60, 30), 0.55, -4)), 0.25, 1.4))

# ================================================================ 슬라임킹
bloop = sine(np.geomspace(420, 90, int(0.6 * SR)), 0.6) * env(int(0.6 * SR), 0.01, 0.18)
save('slime_defeat', mix(1.6, (lp(speed(A['lunabel_blood_hand'], 0.65), 1200), 0, 0), (bloop, 0.15, -2), (splash(0.9, 3000), 0.3, -3),
                         (bubbles(1.1, 18, 120, 450, 31), 0.35, -6)))

# ================================================================ 방 장치
save('chest_open', mix(1.4, (creak(0.65), 0, -2), (lp(speed(A['ui_move'], 0.5), 2000), 0.62, -4),
                       (bell(1568, 0.8, 0.2), 0.7, -10), (bell(2093, 0.8, 0.2), 0.76, -12)), 0.7)
stone_bell = sum(a * sine(f, 2.6) * env(int(2.6 * SR), 0.002, t) for f, a, t in ((262, 1, 1.2), (523.5, 0.5, 0.8), (681, 0.35, 0.5), (1046, 0.2, 0.35), (1393, 0.12, 0.2)))
save('bell_ring', reverb(mix(2.6, (stone_bell, 0, 0), (lp(cut(A['monster_hit'], 0.15, 0.3), 1500), 0, -14)), 0.25, 1.6), 0.75)
save('shell_chime', reverb(mix(1.6, (bell(1318, 1.2, 0.4), 0, -2), (bell(1975, 1.0, 0.3), 0.05, -5), (bubbles(0.5, 20, 600, 1600, 41), 0.02, -12)), 0.3, 1.2), 0.65)
save('gate_close', mix(1.3, (lp(cut(A['hill_tremor'], 0, 0.35), 1500), 0, -6), (lp(cut(A['title_cross_strike'], 0, 1.0), 2500), 0.3, 0),
                       (boom(0.8, 80, 40), 0.3, 0)))
save('gate_open', mix(1.5, (fade(lp(speed(cut(A['hill_tremor'], 0, 1.3), 0.75), 1400), 0.1, 0.2), 0, -2),
                      (fade(lp(cut(A['skill_e'], 2.4, 3.3), 3000), 0.05, 0.2), 0.05, -12), (lp(speed(A['ui_move'], 0.45), 1200), 1.2, -4)))
