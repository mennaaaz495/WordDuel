import subprocess,struct,sys
from pathlib import Path
import numpy as np
from scipy.io import wavfile
from scipy.signal import resample_poly
p=subprocess.Popen([str(Path('win/Coach.exe').resolve())],cwd='win',stdin=-1,stdout=-1)
def extract(x):
    p.stdin.write(struct.pack('<i',-len(x))+x.astype('<f').tobytes())
    p.stdin.flush()
    line=p.stdout.readline().decode().strip()
    if not line: raise RuntimeError(p.poll())
    return np.fromstring(line,sep=' ') if line!='?' else None
def read(f):
    r,x=wavfile.read(f)
    return resample_poly(x.astype('f')/32768,16000,r)
for lang in (sys.argv[1:] or ['sounds','es','ar','zh','en']):
    data={}
    for f in sorted((Path('../Assets/Resources/CardSounds') if lang=='sounds' else Path('../Assets/Resources/PhonicsWords') if lang=='en' else Path('../Assets/Resources/CourseSpeech',lang)).glob('*.wav')):
        vec=extract(read(f))
        if vec is None or len(vec)!=1920:raise ValueError(f)
        data["con" if f.stem=="con_" else f.stem]=vec
    if lang=='sounds':
        import os
        for speaker in ('David','Zira'):
            for name in list(data):
                if not name.startswith('en') or '#' in name:continue
                x=read(Path(os.environ['DUEL_VOICES'])/speaker/(name+'.wav'))
                data[name+'#'+speaker]=extract(x)
    ref=np.vstack(list(data.values()))
    mean=ref.mean(0)
    scale=np.maximum(ref.std(0),.03)
    ref=(ref-mean)/scale
    ref/=np.linalg.norm(ref,axis=1,keepdims=True)
    with open('win/'+lang+'.bin','wb') as stream:
        stream.write(struct.pack('<i',len(data)))
        stream.write(mean.astype('<f').tobytes()+scale.astype('<f').tobytes())
        for key,v in zip(data,ref):
            blob=key.encode()
            stream.write(struct.pack('<i',len(blob))+blob+v.astype('<f').tobytes())
    if lang=='sounds':
        with open('../Assets/Resources/AlternateSounds.bytes','wb') as out:
            for name in sorted(k for k in data if k.startswith('en') and '#' not in k):
                assert len(name)==4
                b=(Path(os.environ['DUEL_VOICES'])/'David'/(name+'.wav')).read_bytes()
                out.write(name.encode()+struct.pack('<i',len(b))+b)
    print(lang,len(data),flush=True)
p.stdin.close()
p.wait()
