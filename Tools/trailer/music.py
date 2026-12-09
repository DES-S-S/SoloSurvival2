# Original background track for the trailer (generated, no third-party music): dark drone + slow pulse + sparse plucks.
import numpy as np, wave, sys
sr=44100; dur=float(sys.argv[1]) if len(sys.argv)>1 else 110
t=np.arange(int(sr*dur))/sr
rng=np.random.default_rng(7)
def env(a,d,n): x=np.ones(n); a=int(a*sr); d=int(d*sr); x[:a]=np.linspace(0,1,a); x[-d:]=np.linspace(1,0,d); return x
# drone: A minor, detuned saws filtered by averaging
def saw(f): return 2*((t*f)%1)-1
drone=(saw(55)+saw(55.3)+0.6*saw(82.4)+0.5*saw(110.2))*0.18
k=np.ones(200)/200; drone=np.convolve(drone,k,'same')
drone*=0.6+0.4*np.sin(2*np.pi*t/9)**2
# pulse (heartbeat-like kick) every 0.75 s, stronger after 20 s
pulse=np.zeros_like(t)
for start in np.arange(2.0,dur-3,0.75):
    i=int(start*sr); n=int(0.25*sr)
    if i+n>len(t): break
    tt=np.arange(n)/sr
    amp=0.5 if start<20 else 0.9
    pulse[i:i+n]+=amp*np.sin(2*np.pi*(55+60*np.exp(-tt*30))*tt)*np.exp(-tt*14)
# plucks: minor pentatonic notes
notes=[220,261.6,293.7,329.6,392,440]
pl=np.zeros_like(t)
for start in np.arange(4.0,dur-4,1.5):
    if rng.random()<0.35: continue
    f=rng.choice(notes); i=int(start*sr); n=int(1.2*sr)
    if i+n>len(t): break
    tt=np.arange(n)/sr
    pl[i:i+n]+=0.22*np.sin(2*np.pi*f*tt)*np.exp(-tt*3.5)*(1+0.3*np.sin(2*np.pi*f*2*tt))
# noise wind
wind=np.convolve(rng.standard_normal(len(t)),np.ones(400)/400,'same')*0.6
mix=drone+pulse+pl+wind
mix*=env(2.5,4.0,len(t))
mix/=np.abs(mix).max()*1.15
st=np.stack([mix, np.roll(mix,300)],1)
w=wave.open('music.wav','wb'); w.setnchannels(2); w.setsampwidth(2); w.setframerate(sr)
w.writeframes((st*32767).astype(np.int16).tobytes()); w.close()
