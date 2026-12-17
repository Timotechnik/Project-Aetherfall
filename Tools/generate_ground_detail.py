"""Bake periodic soil, sand, grass and rock heights into one linear RGBA tile."""
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter

size = 512
rng = np.random.default_rng(92173)
v, u = np.indices((size, size)) / size


def noise(radius):
    field = gaussian_filter(rng.normal(size=u.shape), radius, mode="wrap")
    return field / field.std()


def grass_blades():
    field = np.zeros_like(u)
    dy, dx = np.mgrid[-10:11, -10:11]
    for _ in range(15000):
        x, y = rng.integers(size, size=2)
        angle = rng.uniform(-1.3, 1.3)
        along = dx * np.sin(angle) + dy * np.cos(angle)
        across = dx * np.cos(angle) - dy * np.sin(angle)
        stroke = np.maximum(0, 1 - abs(along)/9 - abs(across)/1.7)
        field[(y + dy) % size, (x + dx) % size] += stroke * rng.uniform(.25, .75)
    return field


warp = noise(22)
earth = .45 + .10*noise(4) + .065*noise(.7) + .22*np.maximum(0, noise(2)-1)
sand = .50 + .14*np.sin(2*np.pi*(9*v+2*u)+.85*warp) + .055*noise(.45)
grass = .35 + .075*noise(6) + grass_blades()
joints = np.exp(-np.square((noise(13)+.18*noise(4))/.16))
rock = .56 + .10*noise(6) + .06*noise(1) - .30*joints + .06*np.sin(2*np.pi*(4*u+7*v)+warp)
channels = np.stack((earth, sand, grass, rock), axis=-1)
pixels = (np.clip(channels, 0, 1)*255).round().astype(np.uint8)
output = Path(__file__).resolve().parents[1] / 'Assets/Resources/GroundDetail.png'
Image.fromarray(pixels).save(output)
