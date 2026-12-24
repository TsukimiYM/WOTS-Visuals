"""Compare the Unity assets actually addressed by the plugin, not just the UnityFS envelope.
Requires UnityPy 1.25.4 (developer test only). Does not load the game or trust object order.
"""
from pathlib import Path
from hashlib import sha256
import argparse
import UnityPy

def inspect(path,allow_editor_program_ids=False):
    env=UnityPy.load(str(path)); seen={}
    for key,obj in env.container.items():
        reader=obj.deref()
        kind=reader.type.name
        if kind=='Shader':
            # Full serialized Shader object: passes, properties, keywords, platforms, GPU program bytes.
            if allow_editor_program_ids:
                # Unity 5.6 may renumber this per-pass build marker in a new project.
                # Compare every other serialized field, including the complete GPU program
                # blob and the mapping for each pass/keyword/platform. Do not ignore indices
                # into the bytecode blob, executable instructions, keywords or render state.
                data=reader.read_typetree()
                data['compressedBlob']=sha256(bytes(data['compressedBlob'])).hexdigest()
                for sub in data['m_ParsedForm']['m_SubShaders']:
                    for entry in sub['m_Passes']:
                        state=entry['m_State']
                        if 'gpuProgramID' in state: state['gpuProgramID']='<editor-generated ID>'
                identity=data
            else:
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
    parser.add_argument('--allow-editor-program-ids', action='store_true',help='Allow ONLY Unity’s generated per-pass gpuProgramID to differ. Compare every other shader field.')
    a=parser.parse_args();old,new=inspect(a.pinned,a.allow_editor_program_ids),inspect(a.rebuilt,a.allow_editor_program_ids)
    if set(old)!=set(new):raise ValueError('Asset addresses differ')
    different=[k for k in sorted(old) if old[k]!=new[k]]
    if different:raise ValueError('Shader/texture payload mismatch: '+', '.join(different))
    for k,(kind,_) in sorted(old.items()):print('MATCH',kind,k)
