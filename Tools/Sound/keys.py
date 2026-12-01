import numpy as np, soundfile as sf, os
from sfx import load, win, hits, norm, filt, SR, OUT
# keyboard taps: the Varco button clicks, shortened to a key's clack, plus a soft thock underneath
out=[]
for name in ('button_click(GEN_2).wav','button_click(GEN_1).wav'):
    for y in hits(name, .07, 5, thresh=.3, min_len=.02):
        n=len(y); t=np.arange(n)/SR
        thock=np.sin(2*np.pi*190*t)*np.exp(-t*90)*.25
        out.append(filt(y,'highpass',600)+thock)
for i,y in enumerate(out[:6]):
    y=norm(y,-8); sf.write(os.path.join(OUT,f'key_{i+1}.wav'),y.astype(np.float32),SR,subtype='PCM_16'); print(i+1,len(y)/SR)
