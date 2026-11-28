#!/usr/bin/env python3
"""Capture BlackHole (or default input) and write spectrum levels for Unity."""
import math
import os
import struct
import sys
import time

import numpy as np
import sounddevice as sd

OUT_PATH = "/tmp/dropglitch_levels.bin"
TMP_PATH = OUT_PATH + ".tmp"
BAR_COUNT = 64
FFT_SIZE = 2048
GAIN = 25.0


def find_blackhole_input():
    devices = sd.query_devices()
    for i, d in enumerate(devices):
        name = str(d.get("name", "")).lower()
        if "blackhole" in name and int(d.get("max_input_channels", 0)) > 0:
            return i, d
    # fallback: default input
    return None, sd.query_devices(kind="input")


def log_map_spectrum(mags, bars=BAR_COUNT):
    n = len(mags)
    out = np.zeros(bars, dtype=np.float32)
    usable = max(1, n - 1)
    for i in range(bars):
        t0 = i / bars
        t1 = (i + 1) / bars
        i0 = 1 + int((t0 ** 2.2) * usable)
        i1 = 1 + int((t1 ** 2.2) * usable)
        i0 = min(max(1, i0), n - 1)
        i1 = min(max(i0 + 1, i1), n)
        peak = float(np.max(mags[i0:i1])) if i1 > i0 else 0.0
        out[i] = min(1.0, peak * GAIN)
    return out


def write_levels(rms, bands):
    payload = struct.pack("<IIIf", 0x44474154, 1, BAR_COUNT, float(rms))
    payload += struct.pack("<%df" % BAR_COUNT, *[float(x) for x in bands])
    # Unique tmp avoids races if previous callback still finishing.
    tmp = f"{OUT_PATH}.{os.getpid()}.{time.time_ns()}.tmp"
    try:
        with open(tmp, "wb") as f:
            f.write(payload)
            f.flush()
            os.fsync(f.fileno())
        os.replace(tmp, OUT_PATH)
    finally:
        if os.path.exists(tmp):
            try:
                os.remove(tmp)
            except OSError:
                pass


def main():
    idx, info = find_blackhole_input()
    if idx is None:
        idx = sd.default.device[0]
        info = sd.query_devices(idx)

    name = info["name"] if isinstance(info, dict) else str(info)
    sr = int(info.get("default_samplerate", 44100)) if isinstance(info, dict) else 44100
    ch = min(2, int(info.get("max_input_channels", 1)) if isinstance(info, dict) else 1)
    print(f"DropGlitch audio_tap: device={idx} '{name}' sr={sr} ch={ch}", flush=True)

    window = np.hanning(FFT_SIZE).astype(np.float32)
    last_log = 0.0

    def callback(indata, frames, time_info, status):
        nonlocal last_log
        if status:
            print("status:", status, file=sys.stderr, flush=True)
        mono = indata[:, 0]
        if indata.shape[1] > 1:
            mono = indata.mean(axis=1)
        # take last FFT_SIZE samples from block or pad
        if len(mono) >= FFT_SIZE:
            chunk = mono[-FFT_SIZE:]
        else:
            chunk = np.zeros(FFT_SIZE, dtype=np.float32)
            chunk[-len(mono) :] = mono
        chunk = chunk.astype(np.float32) * window
        rms = float(np.sqrt(np.mean(chunk * chunk)) + 1e-12)
        spec = np.fft.rfft(chunk)
        mags = (np.abs(spec) / FFT_SIZE).astype(np.float32)
        bands = log_map_spectrum(mags[1:])  # skip DC by shifting in mapper via i0>=1
        # remap using full mags
        bands = log_map_spectrum(mags)
        write_levels(rms, bands)
        now = time.time()
        if now - last_log > 1.0:
            last_log = now
            print(f"rms={rms:.6f} peak_bar={float(np.max(bands)):.4f}", flush=True)

    with sd.InputStream(
        device=idx,
        channels=ch,
        samplerate=sr,
        blocksize=FFT_SIZE,
        dtype="float32",
        callback=callback,
    ):
        print("RUNNING — writing", OUT_PATH, flush=True)
        while True:
            time.sleep(1.0)


if __name__ == "__main__":
    try:
        main()
    except Exception as e:
        print("ERROR:", e, file=sys.stderr, flush=True)
        raise
