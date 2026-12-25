"""Read geometry from the existing MiniFPS binary FBX 7400 for the Linux preview."""
import zlib,struct,sys
import numpy as np
from pathlib import Path

def read(path):
    data=memoryview(Path(path).read_bytes())
    assert data[:18]==b'Kaydara FBX Binary' and struct.unpack_from('<I',data,23)[0]==7400
    def nodes(i,end):
        result=[]
        while i+13<=end:
            stop,num,_,n=struct.unpack_from('<IIIB',data,i)
            if not stop: break
            i+=13
            key=bytes(data[i:i+n]).decode()
            i+=n
            vals=[]
            for _ in range(num):
                k=chr(data[i]); i+=1
                if k in 'SR':
                    size=struct.unpack_from('<I',data,i)[0];i+=4
                    vals.append(bytes(data[i:i+size]).split(b'\0')[0].decode(errors='replace') if k=='S' else None);i+=size
                elif k in 'fdlibc':
                    count,flag,size=struct.unpack_from('<III',data,i);i+=12
                    buf=data[i:i+size];i+=size
                    vals.append(np.frombuffer(zlib.decompress(buf) if flag else buf,dict(f='<f4',d='<f8',l='<i8',i='<i4',b='u1',c='u1')[k],count))
                else:
                    fmt='<'+dict(Y='h',C='?',I='i',F='f',D='d',L='q')[k]
                    vals.append(struct.unpack_from(fmt,data,i)[0]);i+=struct.calcsize(fmt)
            result.append((key,vals,nodes(i,stop)));i=stop
        return result
    return nodes(27,len(data))
def children(ns,k):return next(c for key,v,c in ns if key==k)
def val(ns,k):return next(v[0] for key,v,c in ns if key==k)

def compile_soldier(out):
    from PIL import Image
    source=Path('Assets/Characters/HumanSoldier')
    mats={'base':'Skin','base.001':'Skin','low-poly':'Eyes','eyebrow001':'Brows','male_worksuit01':'Worksuit_Olive','shoes03':'Boots',
          'Mesh.006':[59,54,44],'Mesh.005':[57,62,49],'Mesh.008':[84,76,57]}
    chunks=[]
    for k,v,c in children(read(source/'Human_Soldier.fbx'),'Objects'):
        if k!='Geometry' or v[1] not in mats:continue
        name=v[1]
        a=val(c,'Vertices').reshape(-1,3)[:,[0,2,1]]*[1,1,-1]
        poly=val(c,'PolygonVertexIndex')
        idx=np.where(poly<0,~poly,poly)
        uv=children(c,'LayerElementUV')
        uv=val(uv,'UV').reshape(-1,2)[val(uv,'UVIndex')]
        mat=mats[name]
        colors=np.zeros_like(a)
        if isinstance(mat,str):
            im=np.asarray(Image.open(source/f'Human_{mat}_diffuse.png').convert('RGB'))
            h,w,_=im.shape
            colors[idx]=im[((1-uv[:,1])*h).astype(int)%h,(uv[:,0]*w).astype(int)%w]
            if mat=='Skin':colors=colors[:,[1,0,1]]*[.72,.67,.58]
        else:colors[:]=mat
        tris=[];i=0
        for j in np.flatnonzero(poly<0):
            for t in range(i+1,j):tris.append([idx[i],idx[t],idx[t+1]])
            i=j+1
        chunks.append((name,a,colors,np.array(tris)))
    with open(out,'wb') as f:
        for grid in [.017,.048]:
            vs=[];cs=[];fs=[];arms=[];offset=0
            for name,a,color,tri in chunks:
                _,inv=np.unique(np.round(a/grid).astype(int),axis=0,return_inverse=True)
                inv=inv.ravel()
                def mean(x):return np.stack([np.bincount(inv,weights=y) for y in x.T],1)/np.bincount(inv)[:,None]
                p=mean(a);co=mean(color)
                face=inv[tri]
                face=face[(face[:,0]!=face[:,1])&(face[:,1]!=face[:,2])&(face[:,0]!=face[:,2])]
                fs.append(face+offset);offset+=len(p)
                vs.append(p);cs.append(co);arms.extend([name=='base']*len(p))
            xyz=np.vstack(vs);faces=np.vstack(fs)
            colors=np.clip(np.vstack(cs)/8,0,31).astype(int)
            code=colors@[1024,32,1]
            f.write(struct.pack('<ii',len(xyz),faces.size))
            f.write(code.astype('<u2').tobytes());f.write(faces.astype('<u2').tobytes())
            x,y,z=xyz.T;sign=np.sign(x)
            w=np.clip((np.abs(x)-.233)/.13,0,1)*np.array(arms)
            for frame in range(12):
                phase=frame*np.pi/6
                stride=np.sin(phase)*sign
                leg=np.clip((.9-y)/.8,0,1)
                zz=z+leg*.32*stride + .19*np.clip(y-1,0,1)
                yy=y+.032+leg*np.maximum(0,np.cos(phase)*sign)*.12+.025*(1-np.cos(2*phase))
                reach=np.maximum(0,np.abs(x)-.24)
                xx=x-sign*w*reach*(.93-.06*np.cos(phase))
                zz+=w*reach*(.91-.08*stride)
                yy-=w*reach*(.21+.25*stride)
                f.write(np.stack([xx,yy,zz],1).astype('<f4').tobytes())
            print('MiniFPS soldier',len(xyz),'vertices',len(faces),'triangles')
    import wave
    with wave.open('Assets/Audio/SFX/Recorded/rifle_fire.wav','rb') as a:
        assert a.getnchannels()==1 and a.getsampwidth()==2 and a.getframerate()==44100
        Path(str(out)+'.pcm').write_bytes(a.readframes(a.getnframes()))
if __name__=='__main__':compile_soldier(sys.argv[1])
