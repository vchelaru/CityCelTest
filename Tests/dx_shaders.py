"""python3 Tests/dx_shaders.py: for each technique of Content/Cel.fx, compiled alone for DirectX 11 as -p:DX=true does, whether its pixel shader takes every value from the
register that its vertex shader writes it to. DirectX goes by the order and not by the names, and a wrong one draws nonsense without any error (issue 105: the headlight beams).
Run it after a change to a shader's inputs or outputs. 20 s. Prints the techniques that don't fit and ends with 1 then."""
import sys, re, struct, subprocess, os, concurrent.futures as cf
import tempfile
root=os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
src=open(os.path.join(root,'Content','Cel.fx'),encoding='utf-8').read().replace('vs_3_0','vs_4_0').replace('ps_3_0','ps_4_0')
work=tempfile.mkdtemp()
tech=re.compile(r'^technique (\w+) \{.*\}\s*$',re.M)
names=[m.group(0) for m in tech.finditer(src)]
body=tech.sub('',src)
def sigs(blob):
    out={}
    n=struct.unpack_from('<I',blob,28)[0]
    for i in range(n):
        off=struct.unpack_from('<I',blob,32+4*i)[0]; tag=blob[off:off+4]; size=struct.unpack_from('<I',blob,off+4)[0]; d=blob[off+8:off+8+size]
        if tag in (b'ISGN',b'OSGN'):
            cnt=struct.unpack_from('<I',d,0)[0]; l=[]
            for k in range(cnt):
                nameoff,idx,sysv,comp,reg,mask,rw=struct.unpack_from('<IIIIIBB',d,8+24*k)
                nm=d[nameoff:d.index(b'\0',nameoff)].decode()
                l.append((nm.upper()+str(idx),reg,mask,rw))          # DirectX doesn't tell SV_Position from SV_POSITION
            out[tag.decode()]=l
        if tag in (b'SHDR',b'SHEX'): out['kind']='ps' if struct.unpack_from('<H',d,2)[0]==0 else 'vs'
    return out
def one(line):
    name=line.split()[1]; fx=os.path.join(work,name+'.fx'); mg=os.path.join(work,name+'.mgfx')
    open(fx,'w',encoding='utf-8').write(body+'\n'+line+'\n')
    r=subprocess.run(['dotnet','tool','run','ShadowDuskCLI',fx,mg,'/Profile:DirectX_11','/Defines:DX'],capture_output=True,text=True,cwd=root)
    if not os.path.exists(mg): return name,'COMPILE FAILED '+r.stdout[:200]
    b=open(mg,'rb').read(); blobs=[]; at=0
    while (at:=b.find(b'DXBC',at))>=0:
        size=struct.unpack_from('<I',b,at+24)[0]; blobs.append(sigs(b[at:at+size])); at+=size
    vs=[x for x in blobs if x.get('kind')=='vs'][0]; ps=[x for x in blobs if x.get('kind')=='ps'][0]
    o={(n,reg):(mask,rw) for n,reg,mask,rw in vs['OSGN']}; bad=[]
    for n,reg,mask,rw in ps['ISGN']:
        if rw==0: continue                       # declared but never read
        if (n,reg) not in o: bad.append(f'{n} read at register {reg}, handed over: {[(a,r) for a,r,_,_ in vs["OSGN"]]}')
        elif rw & ~o[(n,reg)][0]: bad.append(f'{n} reads mask {rw:x}, written {o[(n,reg)][0]:x}')
    return name,'; '.join(bad)
with cf.ThreadPoolExecutor(8) as ex:
    res=list(ex.map(one,names))
import shutil
shutil.rmtree(work,ignore_errors=True)
bad=[(n,b) for n,b in res if b]
for n,b in bad: print(n,':',b[:400])
print(len(res),'techniques,',len(bad),'do not fit')
sys.exit(1 if bad else 0)
