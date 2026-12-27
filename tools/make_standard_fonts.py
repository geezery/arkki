#!/usr/bin/env python3
"""Makes src/Arkki.Pdf/Rendering/Fonts/standard-fonts.bin: the letters a page's picture uses for fonts its file only names,
taken from the open fonts in samples/fonts, and the widths of the 14 standard fonts, from pypdf (pip install pypdf)."""
import os, struct, sys, zlib
sys.stdout.reconfigure(encoding='utf-8')
from pypdf._codecs import core_font_metrics as cm
ROOT=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..')
R=os.path.join(ROOT,'samples','fonts','')
want=set(range(0x20,0x7F))|set(range(0xA0,0x180))|set(range(0x391,0x3CF))-{0x3A2}|set(range(0x410,0x450))|{0x401,0x451,0x404,0x406,0x407,0x454,0x456,0x457,0x490,0x491}
want|={0x192,0x2C6,0x2C7,0x2D8,0x2D9,0x2DA,0x2DB,0x2DC,0x2DD,0x218,0x219,0x21A,0x21B,0x3D1,0x3D5,0x3D6}
want|=set(range(0x2013,0x2015))|set(range(0x2018,0x201F))|{0x2020,0x2021,0x2022,0x2026,0x2030,0x2032,0x2033,0x2039,0x203A,0x2044,0x20AC,0x2116,0x2122,0x2126}
want|={0x2190,0x2191,0x2192,0x2193,0x2194,0x2195,0x2202,0x2206,0x220F,0x2211,0x2212,0x2215,0x2219,0x221A,0x221E,0x222B,0x2248,0x2260,0x2261,0x2264,0x2265,0x25A0,0x25A1,0x25AA,0x25AB,0x25B2,0x25BA,0x25BC,0x25C4,0x25C6,0x25CA,0x25CB,0x25CF,0x2660,0x2663,0x2665,0x2666,0xFB01,0xFB02}
def make(name):
    d=open(R+name,'rb').read(); n=struct.unpack('>H',d[4:6])[0]; T={}
    for i in range(n):
        t,_,o,l=struct.unpack('>4sIII',d[12+16*i:28+16*i]); T[t.decode()]=d[o:o+l]
    cmap=T['cmap']; m={}
    for i in range(struct.unpack('>H',cmap[2:4])[0]):
        p,e,o=struct.unpack('>HHI',cmap[4+8*i:12+8*i])
        if (p,e)!=(3,1): continue
        size=struct.unpack('>H',cmap[o+6:o+8])[0]; U=lambda a:struct.unpack('>H',cmap[a:a+2])[0]
        for k in range(0,size,2):
            end,start,delta,ro=U(o+14+k),U(o+16+size+k),U(o+16+2*size+k),U(o+16+3*size+k)
            for c in range(start,end+1):
                if c==0xFFFF: continue
                g=(c+delta)&0xFFFF if ro==0 else U(o+16+3*size+k+ro+2*(c-start))
                if ro and g: g=(g+delta)&0xFFFF
                if g: m[c]=g
    long=struct.unpack('>h',T['head'][50:52])[0]; glyf=T['glyf']
    loca=struct.unpack('>%dI'%(len(T['loca'])//4),T['loca']) if long else [2*x for x in struct.unpack('>%dH'%(len(T['loca'])//2),T['loca'])]
    hm=struct.unpack('>H',T['hhea'][34:36])[0]
    adv=lambda g:struct.unpack('>H',T['hmtx'][4*min(g,hm-1):4*min(g,hm-1)+2])[0]
    chars={c:m[c] for c in sorted(want) if c in m}
    order=[0]; seen={0}
    def add(g):
        if g not in seen: seen.add(g); order.append(g)
    for c in chars: add(chars[c])
    out=[]; i=0
    while i<len(order):
        g=bytearray(glyf[loca[order[i]]:loca[order[i]+1]]); i+=1
        if not g: out.append(b''); continue
        nc=struct.unpack('>h',g[:2])[0]
        if nc>=0:
            e=10+2*nc; il=struct.unpack('>H',g[e:e+2])[0]
            g=g[:e]+b'\0\0'+g[e+2+il:]
            # the trailing padding of the old glyph goes: walk the flags
            pts=struct.unpack('>H',g[e-2:e])[0]+1 if nc else 0; p=e+2; k=0; xl=yl=0
            while k<pts:
                f=g[p]; p+=1; r=1
                if f&8: r+=g[p]; p+=1
                k+=r; xl+=r*(1 if f&2 else 0 if f&16 else 2); yl+=r*(1 if f&4 else 0 if f&32 else 2)
            g=g[:p+xl+yl]
        else:
            p=10
            while True:
                f,ci=struct.unpack('>HH',g[p:p+4]); add(ci); g[p:p+4]=struct.pack('>HH',f&~0x100,order.index(ci)); p+=4
                p+=(4 if f&1 else 2)+(2 if f&8 else 4 if f&0x40 else 8 if f&0x80 else 0)
                if not f&0x20: break
            g=g[:p]
        out.append(bytes(g)+b'\0'*(len(g)%2))
    offs=[0]
    for g in out: offs.append(offs[-1]+len(g))
    groups=[]
    ren={g:i for i,g in enumerate(order)}
    for c in chars:
        g=ren[chars[c]]
        if groups and groups[-1][1]==c-1 and groups[-1][2]+(c-groups[-1][0])==g: groups[-1][1]=c
        else: groups.append([c,c,g])
    cm12=struct.pack('>HHIII',12,0,16+12*len(groups),0,len(groups))+b''.join(struct.pack('>III',*g) for g in groups)
    tabs={'cmap':struct.pack('>HHHHI',0,1,3,10,12)+cm12,'glyf':b''.join(out),'head':T['head'][:50]+struct.pack('>h',1)+T['head'][52:],'hhea':T['hhea'][:34]+struct.pack('>H',len(order)),
          'hmtx':b''.join(struct.pack('>HH',adv(g),0) for g in order),'loca':struct.pack('>%dI'%len(offs),*offs),'maxp':struct.pack('>IH',0x10000,len(order))+T['maxp'][6:]}
    head=struct.pack('>IHHHH',0x10000,len(tabs),0,0,0); o=12+16*len(tabs); dirs=b''; body=b''
    for t in sorted(tabs):
        b=tabs[t]; dirs+=struct.pack('>4sIII',t.encode(),0,o+len(body),len(b)); body+=b+b'\0'*(-len(b)%4)
    f=head+dirs+body; print(name,len(chars),len(order),len(f),len(zlib.compress(f,9))); return f
faces=[make(n) for n in ('LiberationSans-Regular.ttf','LiberationSans-Bold.ttf','Spectral-Regular.ttf','Spectral-SemiBold.ttf','IBMPlexMono-Regular.ttf')]
W=[]
for n in ('Helvetica','Helvetica-Bold','Times-Roman','Times-Bold','Times-Italic','Times-BoldItalic','Symbol'):
    w=cm.CORE_FONT_METRICS[n].character_widths
    W.append(sorted((ord(k),v) for k,v in w.items() if len(k)==1 and 32<=ord(k)<65536 and not (0x80<=ord(k)<0xA0)))
W.append(sorted({32:278,0x2713:755,0x2714:846,0x2715:762,0x2716:761,0x2717:571,0x2718:677,0x2605:816,0x25CF:791,0x25A0:761,0x25C6:788,0x2022:791}.items()))
out=struct.pack('>H',len(faces))
for f in faces: out+=struct.pack('>I',len(f))+f
for w in W: out+=struct.pack('>H',len(w))+b''.join(struct.pack('>H',c) for c,_ in w)+b''.join(struct.pack('>H',v) for _,v in w)
z=zlib.compress(out,9); open(os.path.join(ROOT,'src','Arkki.Pdf','Rendering','Fonts','standard-fonts.bin'),'wb').write(z); print(len(out),len(z),[len(w) for w in W])
