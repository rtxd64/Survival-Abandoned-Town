"""Generate original, royalty-free procedural ambience clips for the Unity project."""
import array
import math
import random
import wave
from pathlib import Path

RATE = 22050
OUT = Path(__file__).resolve().parent / "Assets/Resources/Ambience"

def write(name, samples, loop=False):
    if loop:
        n = min(int(RATE * .18), len(samples) // 4)
        for i in range(n):
            t = i / n
            value = samples[-n+i] * (1-t) + samples[i] * t
            samples[-n+i] = value
        samples[0] = samples[-1]
    peak = max(abs(x) for x in samples) or 1
    data = array.array("h", (int(max(-1, min(1, x / peak * .72)) * 32767) for x in samples))
    if __import__("sys").byteorder != "little": data.byteswap()
    with wave.open(str(OUT / (name + ".wav")), "wb") as f:
        f.setnchannels(1); f.setsampwidth(2); f.setframerate(RATE); f.writeframes(data.tobytes())

def wind():
    r = random.Random(71); low = mid = 0; out = []
    for i in range(RATE * 12):
        t = i / RATE; white = r.uniform(-1, 1)
        low += .009 * (white-low); mid += .045 * (white-mid)
        gust = .65 + .22*math.sin(2*math.pi*t/6) + .13*math.sin(2*math.pi*t/3)
        out.append(gust * (2.8*low + .7*mid + .045*white))
    write("Wind", out, True)

def rain():
    r = random.Random(21); low = prev = 0
    drops = [0.0] * (RATE*10)
    for _ in range(2200):
        start = r.randrange(len(drops)-100); amp = r.uniform(.1,.7)
        for j in range(90):
            drops[start+j] += amp * math.exp(-j/22) * math.sin(j * .85)
    out = []
    for i in range(len(drops)):
        white = r.uniform(-1,1); low += .16*(white-low)
        high = white-low
        out.append(.22*high + .15*(high-prev) + drops[i]*.45); prev = high
    write("Rain", out, True)

def city():
    r = random.Random(19); low = 0; out = []
    for i in range(RATE*12):
        t = i/RATE; low += .025*(r.uniform(-1,1)-low)
        out.append(.8*low + .045*math.sin(2*math.pi*55*t) +
                   .018*math.sin(2*math.pi*110*t + .5*math.sin(2*math.pi*t/4)))
    write("DistantCity", out, True)

def creak():
    r = random.Random(33); out = []; phase = 0; low = 0
    for i in range(int(RATE*2.4)):
        t = i/RATE; u = t/2.4; env = math.sin(math.pi*u)**1.6
        freq = 160 + 45*math.sin(8*u) + 19*math.sin(31*u)
        phase += 2*math.pi*freq/RATE
        low += .08*(r.uniform(-1,1)-low)
        out.append(env * (.22*math.sin(phase) + .11*math.sin(phase*2.03) +
                          .05*math.sin(phase*3.17) + low*.5))
    write("MetalCreak", out)

def step(index):
    r = random.Random(110+index); out=[]; low = 0
    for i in range(int(RATE*.38)):
        t=i/RATE; white=r.uniform(-1,1); low += .14*(white-low)
        thud=math.sin(2*math.pi*(85*t-65*t*t))*math.exp(-t*24)
        crunch=(white-low)*math.exp(-t*17) * (.55+.45*math.sin(2*math.pi*37*t)**2)
        fade=min(1,t*180)*min(1,(.38-t)*50)
        out.append(fade*(.55*thud+.27*crunch))
    write("Footstep"+str(index),out)

if __name__ == "__main__":
    OUT.mkdir(parents=True,exist_ok=True)
    wind(); rain(); city(); creak()
    for i in range(4): step(i)
