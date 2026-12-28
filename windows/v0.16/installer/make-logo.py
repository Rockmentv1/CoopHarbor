from pathlib import Path
import math, struct, zlib
here=Path(__file__).resolve().parent
assets=here.parent/'assets'
bg=(29,36,35); border=(73,89,82); cream=(245,230,199); mint=(105,224,174)
mark=[(18,47),(18,17),(39,17),(47,25),(47,34),(40,40),(47,47),(36,47),(28,37),(34,31),(36,31),(38,29),(38,27),(35,24),(26,24),(26,47)]
svg='''<svg xmlns="http://www.w3.org/2000/svg" width="64" height="64" viewBox="0 0 64 64" role="img" aria-labelledby="name">
<title id="name">Rockmen</title>
<rect x="1" y="1" width="62" height="62" rx="14" fill="#1d2423" stroke="#495952" stroke-width="2"/>
<path fill="#f5e6c7" d="M18 47V17h21l8 8v9l-7 6 7 7H36l-8-10 6-6h2l2-2v-2l-3-3h-9v23z"/>
<circle cx="49" cy="48" r="4" fill="#1d2423"/>
<circle cx="49" cy="48" r="2.7" fill="#69e0ae"/>
</svg>'''
def poly(x,y,p):
    hit=False
    for i,(a,b) in enumerate(p):
        c,d=p[i-1]
        if (b>y)!=(d>y) and x<(c-a)*(y-b)/(d-b)+a: hit=not hit
    return hit
def rounded(x,y,n,r):
    a=abs(x-32);b=abs(y-32)
    return a<=n and b<=n and max(a-n+r,0)**2+max(b-n+r,0)**2<=r*r
def at(x,y):
    if not rounded(x,y,32,15): return (0,0,0,0)
    d=(x-49)**2+(y-48)**2
    if d<=7.29:return (*mint,255)
    if d<=16:return (*bg,255)
    if poly(x,y,mark):return (*cream,255)
    return (*(bg if rounded(x,y,30,13) else border),255)
def render(n):
    rows=[]
    for y in range(n):
        row=bytearray()
        for x in range(n):
            samples=[at((x+(i+.5)/3)*64/n,(y+(j+.5)/3)*64/n) for j in range(3) for i in range(3)]
            total=sum(a for _,_,_,a in samples)
            if total:
                row+=bytes([round(sum(p[k]*p[3] for p in samples)/total) for k in range(3)]+[round(total/9)])
            else: row+=bytes(4)
        rows.append(row)
    return rows
def chunk(typ,data):
    msg=typ+data
    return struct.pack('!I',len(data))+msg+struct.pack('!I',zlib.crc32(msg)&0xffffffff)
def png(rows):
    n=len(rows)
    return b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('!IIBBBBB',n,n,8,6,0,0,0))+chunk(b'IDAT',zlib.compress(b''.join(b'\0'+r for r in rows),9))+chunk(b'IEND',b'')
def dib(rows):
    n=len(rows)
    data=b''.join(bytes((r[i+2],r[i+1],r[i],r[i+3])) for r in rows[::-1] for i in range(0,len(r),4))
    m=bytearray()
    for r in rows[::-1]:
        for x in range(0,((n+31)//32)*32,8):
            m.append(sum(1<<(7-i) for i in range(8) if x+i<n and not r[(x+i)*4+3]))
    return struct.pack('<IiiHHIIiiII',40,n,n*2,1,32,0,len(data),0,0,0,0)+data+m
entries=[]; payload=[]; dims=(16,24,32,48,64,256); offset=6+16*len(dims)
for n in dims:
    rows=render(n)
    data=png(rows) if n==256 else dib(rows)
    entries.append(struct.pack('<BBBBHHII',n%256,n%256,0,0,1,32,len(data),offset))
    payload.append(data); offset+=len(data)
(assets/'rockmen.ico').write_bytes(struct.pack('<HHH',0,1,len(dims))+b''.join(entries)+b''.join(payload))
(assets/'rockmen.svg').write_text(svg,encoding='utf-8')
(here/'Rockmen-logo-preview.png').write_bytes(png(render(256)))
print('logo produced')
