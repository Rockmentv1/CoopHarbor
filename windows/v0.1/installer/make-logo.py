"""Reproduce the chosen Fleet mark in SVG and multi-size Windows ICO.
The pale tile keeps the same original blue/cyan network mark visible on
both Windows light and dark surfaces. Standard library only.
"""
from pathlib import Path
import math
import struct
import zlib

here = Path(__file__).resolve().parent
assets = here.parent / "assets"
tile = (240, 243, 253, 255)
blue = (70, 101, 196, 255)
cyan = (32, 177, 198, 255)
white = (255, 255, 255, 255)
clear = (0, 0, 0, 0)
hub = (50.0, 48.0)
peers = ((23.0, 25.0), (77.0, 25.0), (50.0, 81.0))
svg = '''<svg xmlns="http://www.w3.org/2000/svg" width="100" height="100" viewBox="0 0 100 100" role="img" aria-labelledby="name">
<title id="name">CoopHarbor</title>
<rect x="1" y="1" width="98" height="98" rx="20" fill="#F0F3FD"/>
<g fill="none" stroke="#4665C4" stroke-width="8" stroke-linecap="round">
  <path d="M50 48L23 25M50 48L77 25M50 48V81"/>
</g>
<g fill="#20B1C6">
  <circle cx="23" cy="25" r="10"/><circle cx="77" cy="25" r="10"/><circle cx="50" cy="81" r="10"/>
</g>
<circle cx="50" cy="48" r="15" fill="#4665C4"/>
<circle cx="50" cy="48" r="5" fill="#FFFFFF"/>
</svg>
'''

def round_tile(x, y):
    # Rounded rectangle x/y=1, width/height=98, corner radius=20.
    a, b = abs(x - 50), abs(y - 50)
    return a <= 49 and b <= 49 and max(a - 29, 0)**2 + max(b - 29, 0)**2 <= 20**2

def disk(x, y, point, r):
    return (x - point[0])**2 + (y - point[1])**2 <= r*r

def segment(x, y, a, b, r):
    vx, vy = b[0]-a[0], b[1]-a[1]
    t = max(0, min(1, ((x-a[0])*vx + (y-a[1])*vy)/(vx*vx+vy*vy)))
    return (x-a[0]-t*vx)**2 + (y-a[1]-t*vy)**2 <= r*r

def at(x, y):
    if not round_tile(x,y): return clear
    if disk(x,y,hub,5): return white
    if disk(x,y,hub,15): return blue
    if any(disk(x,y,p,10) for p in peers): return cyan
    if any(segment(x,y,hub,p,4) for p in peers): return blue
    return tile

def render(n):
    rows = []
    for y in range(n):
        row = bytearray()
        for x in range(n):
            samples = [at((x+(i+.5)/3)*100/n,(y+(j+.5)/3)*100/n) for j in range(3) for i in range(3)]
            total = sum(p[3] for p in samples)
            if total:
                row += bytes([round(sum(p[k]*p[3] for p in samples)/total) for k in range(3)] + [round(total/9)])
            else: row += bytes(4)
        rows.append(row)
    return rows

def chunk(typ, data):
    msg = typ + data
    return struct.pack('!I',len(data)) + msg + struct.pack('!I', zlib.crc32(msg) & 0xffffffff)

def png(rows):
    n = len(rows)
    return b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR',struct.pack('!IIBBBBB',n,n,8,6,0,0,0)) + chunk(b'IDAT',zlib.compress(b''.join(b'\0'+r for r in rows),9)) + chunk(b'IEND',b'')

def dib(rows):
    n = len(rows)
    data = b''.join(bytes((r[i+2],r[i+1],r[i],r[i+3])) for r in rows[::-1] for i in range(0,len(r),4))
    m = bytearray()
    for r in rows[::-1]:
        for x in range(0,((n+31)//32)*32,8):
            m.append(sum(1<<(7-i) for i in range(8) if x+i<n and not r[(x+i)*4+3]))
    return struct.pack('<IiiHHIIiiII',40,n,n*2,1,32,0,len(data),0,0,0,0) + data + m

def main():
    dims = (16,24,32,48,64,256)
    entries, payload = [], []
    offset = 6 + 16 * len(dims)
    for n in dims:
        rows = render(n)
        data = png(rows) if n==256 else dib(rows)
        entries.append(struct.pack('<BBBBHHII',n%256,n%256,0,0,1,32,len(data),offset))
        payload.append(data)
        offset += len(data)
    assets.mkdir(parents=True,exist_ok=True)
    (assets/'rockmen.ico').write_bytes(struct.pack('<HHH',0,1,len(dims)) + b''.join(entries) + b''.join(payload))
    (assets/'rockmen.svg').write_text(svg,encoding='utf-8',newline='\n')
    print("Fleet logo generated:", ', '.join(map(str,dims)))

if __name__ == '__main__':
    main()
