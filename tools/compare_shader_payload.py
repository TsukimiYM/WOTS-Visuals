"""Compare the Unity assets actually addressed by the plugin, not just the UnityFS envelope.
Requires UnityPy 1.25.4 (developer test only). Does not load the game or trust object order.
"""
from pathlib import Path
from hashlib import sha256
import argparse
import UnityPy

def inspect(path):
    env=UnityPy.load(str(path)); seen={}
    for key,obj in env.container.items():
        reader=obj.deref()
        kind=reader.type.name
        if kind=='Shader':
            # Full serialized Shader object: passes, properties, keywords, platforms, GPU program bytes.
            identity=sha256(reader.get_raw_data()).hexdigest()
        elif kind=='Texture2D':
            tex=reader.read()
            props=reader.read_typetree()
            for ignored in ['image data','m_StreamData']:props.pop(ignored,None)
            identity=(props,sha256(tex.get_image_data()).hexdigest())
        else:raise ValueError('Unexpected bundled asset: '+kind)
        if key in seen:raise ValueError('Duplicate container key: '+key)
        seen[key]=(kind,identity)
    if not seen:raise ValueError('No addressable assets')
    return seen
if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('pinned',type=Path);parser.add_argument('rebuilt',type=Path)
    a=parser.parse_args();old,new=inspect(a.pinned),inspect(a.rebuilt)
    if set(old)!=set(new):raise ValueError('Asset addresses differ')
    different=[k for k in sorted(old) if old[k]!=new[k]]
    if different:raise ValueError('Shader/texture payload mismatch: '+', '.join(different))
    for k,(kind,_) in sorted(old.items()):print('MATCH',kind,k)
