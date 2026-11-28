"""A short servo whir ending in a metal plate snapping shut (original, synthesized)."""
import sys, numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfilt
SR=44100; rng=np.random.default_rng(7)
t=np.arange(int(SR*0.45))/SR; out=np.zeros_like(t)
# servo whir: a buzzy rising tone over the first 0.16 s
w=(t<0.16)*np.sin(2*np.pi*np.cumsum(900+1400*t/0.16)/SR)*0.18*np.clip(t/0.02,0,1)
w=np.sign(w)*np.abs(w)**0.6*0.25
out+=w
# the snap at 0.16 s
ts=np.clip(t-0.16,0,None); on=(t>=0.16)
for f,a,d in [(1830,.5,.09),(2710,.4,.07),(4120,.3,.05),(640,.5,.12)]:
    out+=on*a*np.sin(2*np.pi*f*ts)*np.exp(-ts/d)
n=sosfilt(butter(4,2500,'highpass',fs=SR,output='sos'),rng.standard_normal(len(t)))
out+=on*n*np.exp(-ts/0.006)*0.9
out=np.tanh(out*1.5); out/=np.abs(out).max(); out*=10**(-3/20)
wavfile.write(sys.argv[1],SR,(out*32767).astype(np.int16))
