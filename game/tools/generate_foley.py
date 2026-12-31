#!/usr/bin/env python3
"""The things in the house: footsteps, wood, metal, paper, water, weather.

Musical and interface sounds come from generate_sfx.py. These are physical, so
they are modelled instead: struck wood and metal ring at their own uneven
pitches, creaks are many tiny slips, grit is hundreds of grains, water is
bubbles, and a small room answers each one.

    python3 tools/generate_foley.py            all of them
    python3 tools/generate_foley.py door       only names containing "door"

Mono 44.1 kHz WAVs into assets/audio/sfx. Needs numpy. Every sound is seeded
from its own name, so the result is the same each time.
"""
import sys
import wave
import zlib
from pathlib import Path

import numpy as np

SR = 44100
OUT = Path(__file__).resolve().parents[1] / "assets" / "audio" / "sfx"
SOUNDS = {}
rng = np.random.default_rng(0)


def sound(seconds, level, loop=False):
    """level: average loudness, kept at what the game was already mixed for."""
    def add(make):
        SOUNDS[make.__name__] = (make, seconds, level, loop)
        return make
    return add


# ------------------------------------------------------------ building blocks

def n(t):
    return int(t * SR)


def time(t):
    return np.arange(n(t)) / SR


def noise(t, low, high, slope=0.0):
    """Noise between two pitches. It repeats without a seam."""
    size = n(t)
    spectrum = np.fft.rfft(rng.standard_normal(size))
    f = np.fft.rfftfreq(size, 1 / SR)
    g = 1 / (1 + (np.maximum(f, 1) / high) ** 6) / (1 + (low / np.maximum(f, 1)) ** 6)
    g *= (np.maximum(f, 20) / 1000) ** slope
    y = np.fft.irfft(spectrum * g, size)
    return y / (np.std(y) + 1e-9)


def decay(t, tau, attack=0.0008):
    x = time(t)
    return np.exp(-x / tau) * np.minimum(1, x / attack)


def put(track, piece, at=0.0, gain=1.0):
    i = n(at)
    if i < len(track):
        k = min(len(piece), len(track) - i)
        piece = piece[:k] * gain
        edge = min(k // 4, n(0.006))                             # never stop dead: that is a click
        if edge:
            piece[-edge:] *= np.linspace(1, 0, edge)
        track[i:i + k] += piece
    return track


def ring(t, pitches, tau, bright=0.6, spread=0.012):
    """A struck thing: uneven pitches, the high ones dying first."""
    x, y = time(t), np.zeros(n(t))
    for i, p in enumerate(pitches):
        p *= 1 + rng.uniform(-spread, spread)
        y += np.sin(2 * np.pi * p * x + rng.uniform(0, 6.28)) * np.exp(-x / (tau / (1 + 0.55 * i))) * bright ** i
    return y * np.minimum(1, x / 0.0004)


WOOD = (1.0, 1.72, 2.61, 3.9, 5.3, 7.1)
METAL = (1.0, 1.53, 2.41, 3.17, 4.62, 6.03, 7.9)


def wood(pitch, t=0.25, tau=0.045, hit=0.5):
    y = ring(t, [pitch * m for m in WOOD], tau, 0.62)
    return put(y, noise(0.03, 300, 5200) * decay(0.03, 0.004), 0, hit)


def metal(pitch, t=0.5, tau=0.12, hit=0.35):
    y = ring(t, [pitch * m for m in METAL], tau, 0.72, 0.02)
    return put(y, noise(0.02, 1500, 11000) * decay(0.02, 0.003), 0, hit)


def slips(t, rate0, rate1, pitches, tau=0.012, rough=0.35, shape=None):
    """A creak: something sticking and letting go many times a second."""
    y, at = np.zeros(n(t) + n(0.1)), 0.01
    while at < t:
        k = at / t
        rate = rate0 * (rate1 / rate0) ** k * (1 + 0.25 * np.sin(k * 9 + rate0))
        g = rng.uniform(1 - rough, 1) * (shape(k) if shape else np.sin(np.pi * min(1, k * 1.02)) ** 0.6)
        put(y, ring(0.06, [p * (1 + 0.10 * k) for p in pitches], tau, 0.75, 0.01), at, g)
        at += rng.uniform(0.8, 1.25) / rate
    return y[:n(t)]


def grains(t, count, low, high, when, tau=(0.001, 0.006)):
    """Grit, leaves, glass: many small breaks. `when` gives each its moment."""
    y = np.zeros(n(t))
    for _ in range(count):
        c = np.exp(rng.uniform(np.log(low), np.log(high)))
        d = rng.uniform(*tau)
        k = np.sin(2 * np.pi * c * time(d * 6) + rng.uniform(0, 6.28)) * np.exp(-time(d * 6) / d)
        k *= 0.5 + 0.5 * rng.standard_normal(len(k))
        put(y, k, when(), rng.exponential(0.5))
    return y


def drop(pitch, tau=0.02, rise=0.35):
    """One bubble closing: a tiny note that slides up."""
    x = time(tau * 7)
    return np.sin(2 * np.pi * pitch * (x + rise * x * x / (tau * 7) / 2)) * np.exp(-x / tau) * np.minimum(1, x / 0.001)


def thud(pitch, t=0.3, tau=0.07, fall=0.5):
    x = time(t)
    f = pitch * (fall + (1 - fall) * np.exp(-x * 28))
    return np.sin(2 * np.pi * np.cumsum(f) / SR) * decay(t, tau, 0.004)


def swell(t, points):
    x, v = zip(*points)
    return np.interp(np.linspace(0, 1, n(t)), x, v)


def room(y, size=0.35, wet=0.16, dark=3800):
    """The room answering: a few near walls, then a short soft tail."""
    tail = noise(size, 120, dark) * np.exp(-time(size) / (size / 5.5)) * 0.05
    for _ in range(7):
        tail[n(rng.uniform(0.004, 0.03))] += rng.uniform(-0.5, 0.5)
    size_fft = len(y) + len(tail)
    w = np.fft.irfft(np.fft.rfft(y, size_fft) * np.fft.rfft(tail, size_fft), size_fft)[:len(y)]
    return y + wet * w / (np.std(w) + 1e-9) * (np.std(y) + 1e-9)


def blank(t):
    return np.zeros(n(t))


# ------------------------------------------------------------------ footsteps

def carpet(board):
    y = blank(0.32)
    for at, g in ((0.0, 1.0), (0.075, 0.55)):                 # heel, then toe
        put(y, thud(board, 0.2, 0.035), at, 0.8 * g)
        put(y, noise(0.1, 90, 1500, -0.5) * decay(0.1, 0.02, 0.004), at, 0.55 * g)
    put(y, wood(board * 2.7, 0.15, 0.02, 0.1), 0.01, 0.12)    # the board underneath
    put(y, slips(0.12, 60, 40, (420, 910), 0.006), 0.09, 0.05)
    return room(y, 0.25, 0.08, 1800)


@sound(0.32, .112)
def footstep_carpet_a(): return carpet(92)
@sound(0.32, .118)
def footstep_carpet_b(): return carpet(81)


def dirt(leaf):
    y = blank(0.42)
    for at, g in ((0.0, 1.0), (0.11, 0.7)):
        put(y, thud(74, 0.16, 0.028), at, 0.9 * g)
        put(y, noise(0.09, 150, 2200, -0.4) * decay(0.09, 0.018, 0.003), at, 0.35 * g)
        put(y, grains(0.2, 130, 900, 7000, lambda: rng.exponential(0.035)), at, 0.55 * g)
    put(y, grains(0.4, leaf, 1800, 9000, lambda: rng.uniform(0.02, 0.33), (0.0006, 0.003)), 0, 0.35)
    return y


@sound(0.42, .074)
def footstep_dirt_a(): return dirt(90)
@sound(0.42, .078)
def footstep_dirt_b(): return dirt(140)


# ----------------------------------------------------------------------- wood

@sound(1.9, .057)
def door_creak():
    y = blank(1.9)
    put(y, slips(1.15, 34, 92, (310, 655, 1180, 2050, 3300)), 0.08, 1.0)
    put(y, slips(0.45, 80, 38, (285, 600, 1100, 1900)), 1.2, 0.6)
    put(y, thud(70, 0.3, 0.06), 0.02, 0.5)
    return room(y, 0.6, 0.35)


@sound(1.1, .16)
def bridge_creak():
    y = blank(1.1)
    put(y, slips(0.8, 22, 41, (165, 352, 610, 1240), 0.02), 0, 1.0)
    put(y, wood(140, 0.3, 0.06), 0.62, 0.9)
    return y


@sound(1.6, .045)
def swing_creak():
    y = blank(1.6)
    put(y, slips(0.5, 45, 75, (690, 1420, 2300), 0.009), 0.05, 1.0)
    put(y, slips(0.55, 70, 40, (610, 1290, 2100), 0.009), 0.85, 0.7)
    return room(y, 0.5, 0.2)


@sound(0.88, .075)
def drawer_open():
    y = blank(0.88)
    put(y, noise(0.55, 180, 3200, -0.6) * swell(0.55, ((0, 0), (.15, 1), (.7, .8), (1, 0))) * (1 + .5 * noise(0.55, 8, 40)), 0.03, 0.5)
    put(y, slips(0.4, 55, 85, (380, 800, 1700), 0.007), 0.08, 0.3)
    put(y, wood(190, 0.25, 0.04), 0.58, 1.6)
    put(y, metal(2300, 0.15, 0.02), 0.6, 0.12)
    return room(y, 0.3, 0.15)


@sound(0.7, .074)
def drawer_close():
    y = blank(0.7)
    put(y, noise(0.26, 180, 3000, -0.6) * swell(0.26, ((0, 0), (.3, .7), (1, 1))) * (1 + .5 * noise(0.26, 8, 40)), 0, 0.4)
    put(y, wood(165, 0.3, 0.045), 0.26, 2.0)
    put(y, thud(85, 0.25, 0.05), 0.26, 1.2)
    put(y, metal(2100, 0.15, 0.02), 0.275, 0.18)
    return room(y, 0.3, 0.18)


@sound(0.4, .13)
def knock_wood():
    y = put(blank(0.4), wood(235, 0.3, 0.04), 0, 1.0)
    return room(put(y, thud(120, 0.15, 0.03), 0, 0.6), 0.35, 0.22)


@sound(0.35, .12)
def hammer_hit():
    y = put(blank(0.35), metal(1850, 0.3, 0.035, 0.6), 0, 0.55)
    put(y, wood(210, 0.3, 0.05, 0.7), 0.001, 1.0)
    return put(y, thud(95, 0.2, 0.04), 0, 0.9)


@sound(0.55, .11)
def hammer_glance():
    y = put(blank(0.55), metal(2650, 0.5, 0.11, 0.7), 0, 1.0)
    put(y, wood(330, 0.2, 0.03, 0.6), 0.012, 0.5)
    return put(y, noise(0.09, 1800, 9000) * decay(0.09, 0.022), 0.01, 0.3)


# ---------------------------------------------------------------------- metal

@sound(0.09, .07)
def clock_tick():
    y = put(blank(0.09), metal(2900, 0.08, 0.006, 0.8), 0, 0.5)
    return put(y, wood(620, 0.08, 0.012, 0.3), 0.001, 1.0)


@sound(0.07, .11)
def dial_tick():
    return put(put(blank(0.07), metal(2400, 0.07, 0.007, 0.9), 0, 0.7), wood(780, 0.06, 0.008), 0.002, 0.6)


@sound(0.6, .09)
def lock_rattle():
    y = blank(0.6)
    for at in (0.0, 0.07, 0.13, 0.22, 0.28, 0.37):
        put(y, metal(rng.uniform(900, 1500), 0.16, 0.022, 0.6), at + rng.uniform(0, .012), rng.uniform(.4, 1))
        put(y, wood(rng.uniform(180, 240), 0.12, 0.02), at, 0.4)
    return room(y, 0.25, 0.12)


@sound(0.85, .1)
def lock_open():
    y = blank(0.85)
    put(y, grains(0.2, 14, 1500, 4000, lambda: rng.uniform(0, 0.18), (0.002, 0.006)), 0, 0.5)
    put(y, metal(1250, 0.25, 0.035, 0.8), 0.2, 0.8)
    put(y, metal(620, 0.4, 0.06, 0.6), 0.33, 1.2)
    put(y, thud(110, 0.25, 0.05), 0.33, 1.1)
    return room(y, 0.4, 0.2)


@sound(0.95, .1)
def door_unlock():
    y = blank(0.95)
    put(y, metal(1700, 0.15, 0.02, 0.8), 0.02, 0.45)
    put(y, slips(0.16, 90, 140, (1100, 2300), 0.004), 0.08, 0.25)
    put(y, metal(480, 0.45, 0.07, 0.7), 0.3, 1.0)
    put(y, wood(130, 0.35, 0.06), 0.3, 1.4)
    put(y, wood(170, 0.3, 0.05), 0.46, 0.5)
    return room(y, 0.5, 0.25)


@sound(0.18, .05)
def flashlight_click():
    y = put(blank(0.18), metal(3300, 0.1, 0.008, 1.0), 0, 0.6)
    put(y, wood(900, 0.08, 0.008), 0, 0.6)
    return put(y, metal(2700, 0.1, 0.009, 0.8), 0.045, 0.35)


@sound(0.18, .046)
def lockpick_tick():
    y = put(blank(0.18), metal(3600, 0.16, 0.022, 0.7), 0, 0.8)
    return put(y, wood(1150, 0.08, 0.009), 0, 0.5)


@sound(0.7, .04)
def lockpick_snap():
    y = blank(0.7)
    put(y, slips(0.12, 120, 260, (1500, 3300), 0.003, shape=lambda k: k), 0, 0.3)
    put(y, metal(2900, 0.4, 0.05, 1.4), 0.12, 1.4)
    for at, g in ((0.33, .5), (0.42, .3), (0.48, .18)):
        put(y, metal(rng.uniform(4200, 5400), 0.15, 0.03, 0.6), at, g)
    return room(y, 0.3, 0.12, 6000)


@sound(3.6, .1)
def vent_crawl():
    y = blank(3.6)
    for at in (0.1, 0.62, 1.05, 1.6, 2.1, 2.55, 3.05):         # elbows and knees
        a = at + rng.uniform(-.04, .04)
        put(y, thud(rng.uniform(62, 80), 0.4, 0.08), a, 0.9)
        put(y, metal(rng.uniform(150, 210), 0.5, 0.13, 0.15), a, 0.6)
        put(y, noise(0.35, 350, 4200, -0.5) * swell(0.35, ((0, 0), (.3, 1), (1, 0))), a + 0.1, 0.16)
        if rng.random() < 0.6:
            put(y, slips(0.18, 40, 60, (520, 1150, 2100), 0.01), a + 0.16, 0.18)
    return room(y, 0.7, 0.4, 2600)


@sound(0.95, .2)
def vent_kick():
    y = put(blank(0.95), metal(172, 0.9, 0.2, 0.6), 0, 1.0)
    put(y, thud(66, 0.35, 0.09), 0, 1.6)
    for at in (0.05, 0.1, 0.17, 0.25):
        put(y, metal(rng.uniform(700, 1100), 0.25, 0.04, 0.5), at, 0.35)
    return room(y, 0.7, 0.35, 3000)


@sound(1.3, .095)
def vent_break():
    y = put(blank(1.3), metal(190, 0.9, 0.18, 1.0), 0, 1.2)
    put(y, thud(60, 0.35, 0.08), 0, 1.4)
    for at, p in ((0.02, 2600), (0.05, 1900), (0.34, 820), (0.5, 1100), (0.6, 960), (0.72, 1400), (0.8, 1250)):
        put(y, metal(p, 0.4, 0.07, 0.8), at, 0.6)
    return room(y, 0.7, 0.3, 4000)


# ---------------------------------------------------------------------- paper

@sound(0.55, .067)
def page_turn():
    y = noise(0.55, 700, 8500, -0.35) * swell(0.55, ((0, 0), (.12, .35), (.4, 1), (.62, .3), (.72, .7), (1, 0)))
    y *= 0.55 + 0.45 * np.abs(noise(0.55, 12, 70))
    return put(y, grains(0.5, 60, 1500, 8000, lambda: np.clip(rng.normal(.24, .1), 0, .45), (.0005, .002)), 0, 0.8)


@sound(0.6, .06)
def photo_pickup():
    y = noise(0.6, 900, 7500, -0.4) * swell(0.6, ((0, 0), (.1, .8), (.3, .2), (.5, .5), (1, 0))) * 0.6
    y *= 0.5 + 0.5 * np.abs(noise(0.6, 10, 60))
    return put(y, wood(700, 0.1, 0.012, 0.8), 0.03, 0.6)


# ---------------------------------------------------------------------- glass

def crack(t, hits, shards):
    y = blank(t)
    for at, g in hits:
        put(y, noise(0.05, 1800, 14000) * decay(0.05, 0.004, .0002), at, g)
        put(y, ring(0.3, [rng.uniform(2300, 3600) * m for m in (1, 1.47, 2.09, 2.8)], 0.035, 0.8), at, 0.35 * g)
    put(y, grains(t, shards, 2500, 12000, lambda: hits[rng.integers(len(hits))][0] + rng.exponential(.09), (.0008, .008)), 0, 0.6)
    return room(y, 0.4, 0.14, 7000)


@sound(0.55, .057)
def screen_crack_1(): return crack(0.55, [(0, 1)], 25)
@sound(0.85, .058)
def screen_crack_2(): return crack(0.85, [(0, .8), (.13, 1), (.31, .5)], 55)
@sound(1.35, .05)
def screen_crack_3(): return crack(1.35, [(0, 1), (.09, .8), (.24, 1.1), (.48, .6)], 120)


# --------------------------------------------------------------- the last day

@sound(5.78, .033)
def truth_bridge_steps():
    y = blank(5.78)
    for i, at in enumerate((0.25, 0.92, 1.58, 2.27, 2.94, 3.65, 4.36)):
        g = 0.9 if i % 2 else 1.0
        put(y, thud(120, 0.12, 0.02), at, 0.7 * g)
        put(y, wood(520, 0.08, 0.01, 1.0), at, 0.6 * g)          # shoe on stone
        put(y, grains(0.2, 50, 1200, 7000, lambda: rng.exponential(0.04)), at, 0.35 * g)
        for _ in range(4):                                       # it has been raining
            put(y, drop(rng.uniform(900, 2600), 0.007), at + rng.uniform(0.01, 0.12), 0.22 * g)
    return room(y, 0.5, 0.2)


@sound(1.8, .071)
def truth_railing_break():
    y = blank(1.8)
    put(y, slips(0.38, 26, 95, (210, 470, 930, 1700), 0.012, shape=lambda k: k ** .7), 0, 0.8)
    for at, g in ((0.18, .4), (0.27, .5), (0.33, .5), (0.38, 1.3), (0.54, 1.8)):
        put(y, wood(rng.uniform(150, 260), 0.35, 0.05, 1.2), at, g)
        put(y, grains(0.2, int(60 * g), 700, 6000, lambda: rng.exponential(.03)), at, 0.5 * g)
    put(y, thud(72, 0.4, 0.09), 0.54, 1.4)
    for at in (0.86, 1.08, 1.29):
        put(y, wood(rng.uniform(260, 420), 0.25, 0.04, 0.6), at, 0.6)
    return room(y, 0.6, 0.18)


@sound(3.6, .055)
def truth_water_splash():
    y = blank(3.6)
    put(y, noise(0.5, 200, 1800, -0.5) * swell(0.5, ((0, 0), (.8, 1), (1, .2))), 0, 0.15)
    put(y, thud(54, 0.7, 0.16, 0.6), 0.55, 1.6)
    put(y, noise(1.6, 150, 6500, -0.5) * decay(1.6, 0.22, 0.004), 0.55, 1.0)
    put(y, noise(2.8, 90, 900, -0.6) * swell(2.8, ((0, 0), (.12, 1), (1, 0))), 0.62, 0.3)
    for _ in range(420):
        at = 0.58 + rng.exponential(0.55)
        put(y, drop(rng.uniform(280, 2600) * np.exp(-.25 * (at - .58)), rng.uniform(.006, .03)), at, rng.exponential(.16))
    return y


# --------------------------------------------------------- the house failing

@sound(2.4, .16)
def crumble_rumble():
    y = noise(2.4, 28, 160, -0.8) * swell(2.4, ((0, 0), (.08, 1), (.5, .7), (1, 0)))
    put(y, noise(2.4, 200, 2500, -0.8) * swell(2.4, ((0, 0), (.15, 1), (1, 0))), 0, 0.12)
    for _ in range(26):
        put(y, wood(rng.uniform(70, 260), 0.3, 0.05, 0.8), rng.beta(1.3, 2.6) * 2.1, rng.exponential(.55))
    return put(y, grains(2.4, 380, 600, 5000, lambda: rng.beta(1.5, 2.2) * 2.3), 0, 0.3)


@sound(2.8, .11)
def wind_gust():
    x = np.linspace(0, 1, n(2.8))
    y = blank(2.8)
    for low, high, peak in ((90, 420, .42), (300, 900, .5), (700, 2600, .55)):
        y += noise(2.8, low, high, -0.3) * np.exp(-((x - peak) / .24) ** 2) * (1 + .3 * noise(2.8, .5, 5)) * (300 / high) ** .3
    return y * np.sin(np.pi * x) ** .5


@sound(1.0, .16)
def fire_whoomph():
    y = noise(1.0, 45, 380, -0.6) * swell(1.0, ((0, 0), (.08, 1), (.35, .5), (1, 0)))
    put(y, noise(1.0, 400, 5000, -0.6) * swell(1.0, ((0, 0), (.12, 1), (.4, .3), (1, 0))), 0, 0.3)
    return put(y, grains(1.0, 45, 900, 6000, lambda: rng.uniform(.1, .9)), 0, 0.6)


@sound(1.0, .15)
def heartbeat():
    y = put(blank(1.0), thud(58, 0.3, 0.055, 0.7), 0.02, 1.0)
    put(y, thud(74, 0.24, 0.04, 0.7), 0.31, 0.62)
    return put(y, noise(0.7, 40, 260, -0.5) * decay(0.7, 0.06, .01), 0.02, 0.1)


# ------------------------------------------------------- in the hedge maze

def voice(pitch, t, formants=(850, 1500, 3100)):
    """One short, breathy, high 'ha'."""
    x = time(t)
    f = pitch * (1 + .08 * np.sin(np.pi * np.linspace(0, 1, n(t))))
    ph = 2 * np.pi * np.cumsum(f) / SR
    y = blank(t)
    for h in range(1, 12):
        c = pitch * h
        g = sum(a * np.exp(-((c - p) / w) ** 2) for p, w, a in zip(formants, (230, 300, 500), (1, .5, .22))) + .03 / h
        y += np.sin(h * ph) * g
    return (y + .22 * noise(t, 1200, 7000)) * np.sin(np.pi * np.minimum(1, x / t)) ** .7


@sound(1.25, .04)
def child_giggle():
    y = blank(1.25)
    at = 0.02
    for p, g in ((470, .7), (540, 1), (520, .9), (585, .85), (510, .55)):
        put(y, voice(p, rng.uniform(.085, .11)), at, g)
        at += rng.uniform(.135, .165)
    return room(y, 0.55, 0.5, 3200)


@sound(1.0, .07)
def hedge_tear():
    y = blank(1.0)
    for at in (0.0, 0.16, 0.4):
        put(y, wood(rng.uniform(300, 480), 0.15, 0.018, 1.4), at, 0.9)
    put(y, grains(1.0, 420, 1200, 9000, lambda: rng.choice((0, .16, .4)) + rng.exponential(.12), (.0006, .004)), 0, 0.8)
    return y


# ------------------------------------------------------------------- weather

def rain(t, drops, near):
    y = noise(t, 500, 9000, -0.45) * .5 + noise(t, 120, 900, -0.6) * .25
    for _ in range(drops):
        k = drop(rng.uniform(900, 5200), rng.uniform(.002, .007), .2) * rng.exponential(near)
        i = rng.integers(len(y))
        j = np.arange(i, i + len(k)) % len(y)                    # round the loop's end
        y[j] += k
    return y


@sound(13.0, .047, True)
def ambience_rain(): return rain(13.0, 5200, .55)


@sound(13.0, .042, True)
def ambience_garden():
    x = np.linspace(0, 2 * np.pi, n(13.0), endpoint=False)
    y = noise(13.0, 120, 700, -0.5) * (.5 + .2 * np.sin(x)) + noise(13.0, 1400, 8000, -0.5) * (.28 + .16 * np.sin(2 * x + 1))
    for _ in range(900):                                         # dry leaves
        k = grains(.03, 2, 1800, 9000, lambda: 0.0, (.0008, .004)) * rng.exponential(.35)
        i = rng.integers(len(y))
        y[np.arange(i, i + len(k)) % len(y)] += k
    return y


def crickets(t, level):
    y = blank(t)
    for pitch, every, chirps, g in ((4350, .62, 3, 1), (3900, .87, 4, .6), (4700, 1.3, 3, .35)):
        count = round(t / every)
        for c in range(count):
            for k in range(chirps):
                p = np.sin(2 * np.pi * pitch * time(.022)) * np.sin(np.pi * np.linspace(0, 1, n(.022)))
                i = n(c * t / count + k * .034)
                y[np.arange(i, i + len(p)) % len(y)] += p * g
    return y * level


@sound(13.0, .038, True)
def ambience_porch():
    x = np.linspace(0, 2 * np.pi, n(13.0), endpoint=False)
    return noise(13.0, 80, 600, -0.7) * (.5 + .15 * np.sin(x)) + noise(13.0, 1500, 7000, -0.6) * .1 + crickets(13.0, .28)


@sound(13.0, .037, True)
def ambience_hedge_maze():
    x = np.linspace(0, 2 * np.pi, n(13.0), endpoint=False)
    y = noise(13.0, 60, 320, -0.8) * (.6 + .25 * np.sin(x)) + noise(13.0, 1200, 6500, -0.6) * (.14 + .1 * np.sin(x + 2))
    y += crickets(13.0, .13)
    for f in (616, 819):                                         # wind finding a gap in the hedge
        y += np.sin(f * 13 * x) * .05 * np.maximum(0, np.sin(x * 2 + f)) ** 2
    return y


@sound(13.0, .04, True)
def ambience_fire():
    y = noise(13.0, 50, 420, -0.6) * .55 + noise(13.0, 500, 4000, -0.7) * .14
    for _ in range(330):
        k = grains(.05, rng.integers(1, 6), 900, 7500, lambda: rng.exponential(.008), (.0006, .004)) * rng.exponential(1.4)
        i = rng.integers(len(y))
        y[np.arange(i, i + len(k)) % len(y)] += k
    return y


@sound(9.0, .06, True)
def ambience_drips():
    y = noise(9.0, 45, 220, -0.7) * .22 + noise(9.0, 400, 3000, -0.9) * .03
    wet = blank(9.0)
    for at in (0.7, 2.15, 3.9, 4.3, 6.05, 7.6):
        p = rng.uniform(750, 1500)
        put(wet, drop(p, .03), at, 1.6)
        put(wet, drop(p * 1.9, .012), at + .03, .5)
    return y + room(np.concatenate([wet, wet]), 1.1, 0.6, 3500)[len(wet):]


@sound(16.0, .08, True)
def ambience_basement():
    x = np.linspace(0, 2 * np.pi, n(16.0), endpoint=False)
    y = noise(16.0, 28, 130, -0.6) * (.8 + .15 * np.sin(2 * x))            # the furnace
    y += .35 * np.sin(16 * 60 * x) * (.8 + .2 * np.sin(x)) + .1 * np.sin(16 * 120 * x) + noise(16.0, 250, 1800, -0.9) * .05
    wet = blank(16.0)
    for at in (2.4, 6.9, 11.7):
        put(wet, drop(rng.uniform(800, 1300), .03), at, .9)
    put(wet, slips(.5, 20, 30, (190, 420, 800), .02), 9.1, .4)
    return y + room(np.concatenate([wet, wet]), 1.2, 0.6, 3000)[len(wet):]


# --------------------------------------------------------------------- output

def main():
    global rng
    wanted = sys.argv[1] if len(sys.argv) > 1 else ""
    for name, (make, seconds, level, loop) in SOUNDS.items():
        if wanted not in name:
            continue
        rng = np.random.default_rng(zlib.crc32(name.encode()))
        y = make()[:n(seconds)]
        y = y - np.mean(y)
        if not loop:
            edge = min(n(0.06), len(y) // 4)
            y[-edge:] *= np.linspace(1, 0, edge) ** 1.5
        y *= level / np.std(y)
        top = np.max(np.abs(y))
        if top > 0.7:                                            # round the peaks, keep the weight
            y = np.where(np.abs(y) > .5, np.sign(y) * (.5 + .4 * np.tanh((np.abs(y) - .5) / .4)), y)
        with wave.open(str(OUT / f"{name}.wav"), "wb") as f:
            f.setparams((1, 2, SR, len(y), "NONE", "not compressed"))
            f.writeframes((np.clip(y, -1, 1) * 32767).astype("<i2").tobytes())
        print(f"{name:24s} {len(y) / SR:5.2f}s  loud {np.std(y):.3f}  peak {np.max(np.abs(y)):.2f}")


if __name__ == "__main__":
    main()
