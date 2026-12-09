"""Lê e regrava o GLB do lobo (um bufferView por acessor)."""
import json, struct, numpy as np
CT={5120:'b',5121:'B',5122:'h',5123:'H',5125:'I',5126:'f'}; NC={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16}
class Glb:
    def __init__(self, path):
        b=open(path,'rb').read(); jl=struct.unpack('<I',b[12:16])[0]
        self.g=json.loads(b[20:20+jl]); bin0=b[20+jl+8:]
        self.views=[bytes(bin0[v.get('byteOffset',0):v.get('byteOffset',0)+v['byteLength']]) for v in self.g['bufferViews']]
    def get(self, i):
        a=self.g['accessors'][i]; dt=np.dtype('<'+CT[a['componentType']])
        return np.frombuffer(self.views[a['bufferView']], dt, a['count']*NC[a['type']], a.get('byteOffset',0)).reshape(a['count'],NC[a['type']]).copy()
    def put(self, i, arr):
        a=self.g['accessors'][i]; dt=np.dtype('<'+CT[a['componentType']])
        arr=np.ascontiguousarray(arr.astype(dt)); self.views[a['bufferView']]=arr.tobytes(); a['count']=len(arr); a.pop('byteOffset',None)
        if 'min' in a: a['min']=arr.min(0).tolist(); a['max']=arr.max(0).tolist()
    def save(self, path):
        out=bytearray()
        for v,data in zip(self.g['bufferViews'], self.views):
            while len(out)%4: out.append(0)
            v['byteOffset']=len(out); v['byteLength']=len(data); out+=data
        while len(out)%4: out.append(0)
        self.g['buffers']=[{'byteLength':len(out)}]
        js=json.dumps(self.g,separators=(',',':')).encode()
        while len(js)%4: js+=b' '
        with open(path,'wb') as f:
            f.write(struct.pack('<4sII',b'glTF',2,12+8+len(js)+8+len(out))); f.write(struct.pack('<I4s',len(js),b'JSON')); f.write(js); f.write(struct.pack('<I4s',len(out),b'BIN\0')); f.write(out)
