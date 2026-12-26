# Original procedural "engraving": night mountains, moon, lake. 3360x2100 grey.
import numpy as np,cv2
rng=np.random.default_rng(7);W,H=2520,1575
def noise1(n,oct,rough,seed):
    r=np.random.default_rng(seed);y=np.zeros(n);a=1
    for o in range(oct):
        k=2**(o+1)+1;y+=a*np.interp(np.linspace(0,k-1,n),np.arange(k),r.uniform(-1,1,k));a*=rough
    return y
def noise2(w,h,base,oct,rough,seed,sx=1):
    r=np.random.default_rng(seed);z=np.zeros((h,w),np.float32);a=1
    for o in range(oct):
        k=base*2**o;z+=a*cv2.resize(r.uniform(-1,1,(max(2,int(k*h/w)+2),int(k/sx)+2)).astype(np.float32),(w,h),interpolation=cv2.INTER_CUBIC);a*=rough
    return z
yy,xx=np.mgrid[0:H,0:W].astype(np.float32)
im=np.zeros((H,W),np.float32)
hz=int(H*.70)
sky=.05+.20*np.clip(yy/hz,0,1)**2.2
mx,my,mr=W*.27,H*.27,H*.13
d=np.hypot(xx-mx,yy-my);sky+=.35*np.exp(-(d/(mr*2.4))**1.3)
cl=noise2(W,H,3,6,.55,3,2.2);sky+=np.clip(cl-.15,0,1)*.28*np.exp(-((yy-H*.38)/(H*.17))**2)
im[:]=sky
for _ in range(420):
    x,y=rng.integers(0,W),int(rng.integers(0,int(H*.5)));
    if np.hypot(x-mx,y-my)>mr*1.8:cv2.circle(im,(x,y),int(rng.choice([1,1,2,3])),float(rng.uniform(.4,1)),-1,cv2.LINE_AA)
crat=noise2(W,H,18,4,.6,11);disc=np.clip((mr-d)/3,0,1);im=im*(1-disc)+disc*np.clip(.93+.10*crat-.12*(d/mr)**3,0,1)
def range_(im,base,amp,rough,seed,tone,snow):
    line=base-amp*(.55+.45*noise1(W,10,rough,seed));peak=np.interp(np.arange(W),*snow[0]);line=line-peak
    m=np.clip((yy-line[None,:])/1.5,0,1)
    # ridged relief lit from the moon
    r=1-np.abs(noise2(W,H,9,7,.56,seed+50,1));r=cv2.GaussianBlur(r,(0,0),1.2);gx=cv2.Sobel(r,cv2.CV_32F,1,0,ksize=5)
    lit=np.clip(.5-gx*snow[2],0,1);dep=yy-line[None,:]
    sn=np.clip(1-dep/(snow[1]*(1+.5*noise2(W,H,14,5,.6,seed+9))),0,1)**.7
    t=tone*(.45+.9*lit)+sn*lit**1.4*.85
    t=t*np.clip(1-(dep/(H*.62))**1.0*.45,.2,1)
    return im*(1-m)+m*np.clip(t,0,1)
X=lambda *p:([a*W for a,_ in p],[b*H for _,b in p])
im=range_(im,H*.60,H*.06,.55,21,.16,(X((0,.02),(.2,.05),(.45,.10),(.7,.18),(.85,.10),(1,.05)),H*.10,.9))
im=range_(im,H*.70,H*.07,.52,33,.10,(X((0,.03),(.3,.02),(.5,.13),(.62,.34),(.74,.17),(.9,.23),(1,.10)),H*.30,.8))
# haze at the waterline, then the lake mirrors it
im=im+.16*np.exp(-((yy-hz)/(H*.045))**2)
top=im[:hz];n=H-hz;rows=(hz-1-np.arange(n)*1.35).astype(int).clip(0,hz-1)
wv=noise2(W,n,30,4,.6,77,6);refl=top[rows]
mapx=(np.tile(np.arange(W,dtype=np.float32),(n,1))+wv*np.linspace(2,26,n)[:,None]).astype(np.float32);refl=cv2.remap(refl.astype(np.float32),mapx,np.tile(np.arange(n,dtype=np.float32)[:,None],(1,W)),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REFLECT)
im[hz:]=refl*np.linspace(.72,.35,n)[:,None]*(1+.35*wv)
gl=np.exp(-((xx[hz:]-mx)/(mr*np.linspace(.5,1.1,n)[:,None]))**2)*np.clip(noise2(W,n,60,3,.7,5,10),0,1)*1.1;im[hz:]+=gl
# trees in front
for side in(0,1):
    for i in range(46):
        x=int(abs(rng.normal(0,.11))*W);x=x if side==0 else W-x;h=rng.uniform(.10,.30)*H*(1-min(1,(x if side==0 else W-x)/(W*.42)));b=H+20
        if h<30:continue
        for k in range(int(h/7)):
            t=k/(h/7);w=(t**.9)*h*.17*(1+.35*rng.uniform(-1,1));y=int(b-h-H*.02+t*h);cv2.ellipse(im,(x,y),(max(1,int(w)),6),0,0,360,.012+.03*rng.random(),-1,cv2.LINE_AA)
im=np.clip(im,0,1);v=1-.35*np.clip(np.hypot((xx-W/2)/(W*.62),(yy-H/2)/(H*.62))-.55,0,1);im*=v
cv2.imwrite('scene.png',(im*255).astype(np.uint8))
