import sys, numpy as np, matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
from sfx import load, env, SR
names=sys.argv[1:]
fig,axs=plt.subplots(len(names),1,figsize=(14,1.6*len(names)))
for ax,n in zip(axs,names):
    x=load(n); e=20*np.log10(env(x,8)+1e-6); t=np.arange(len(x))/SR
    ax.plot(t,e,lw=.6); ax.set_ylim(-70,0); ax.set_title(n,fontsize=8,loc='left'); ax.grid(alpha=.3)
plt.tight_layout(); plt.savefig('env.png',dpi=55)
