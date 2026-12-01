import sys,numpy as np,soundfile as sf,matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
from scipy.signal import stft
p=sys.argv[1]; x,sr=sf.read(p); m=x.mean(1)
seg=m[:int(sr*float(sys.argv[2]))] if len(sys.argv)>2 else m
f,t,Z=stft(seg,sr,nperseg=4096,noverlap=3584); S=20*np.log10(np.abs(Z)+1e-7)
fig,ax=plt.subplots(2,1,figsize=(16,8),gridspec_kw={'height_ratios':[3,1]})
ax[0].pcolormesh(t,f,S,vmin=S.max()-70,vmax=S.max(),cmap='magma',shading='auto'); ax[0].set_yscale('symlog',linthresh=200); ax[0].set_ylim(40,16000)
w=int(sr*.05); r=np.sqrt(np.convolve(m**2,np.ones(w)/w,'same')); ax[1].plot(np.arange(len(m))/sr,20*np.log10(r+1e-6)); ax[1].set_ylim(-50,0)
plt.tight_layout(); plt.savefig(p.replace('.ogg','.png').replace('.wav','.png'),dpi=60)
# band energies
F,_,Z2=stft(m,sr,nperseg=4096); P=(np.abs(Z2)**2).mean(1)
for lo,hi in[(20,120),(120,400),(400,1500),(1500,5000),(5000,12000),(12000,22000)]:
    print(f"{lo}-{hi}Hz {10*np.log10(P[(F>=lo)&(F<hi)].sum()/P.sum()+1e-12):6.1f}dB")
print('seam jump', np.abs(x[0]-x[-1]).max(), 'rms', 20*np.log10(np.sqrt((x**2).mean())))
