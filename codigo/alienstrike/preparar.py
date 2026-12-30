#!/usr/bin/env python3
from pathlib import Path
import argparse, hashlib, sys, os, json, tarfile, shutil, subprocess, zipfile, tempfile
here=Path(__file__).resolve().parent
t=here/'tools'
sys.path.insert(0,str(t))
meta=json.loads((t/'inputs.json').read_text(encoding='utf8'))
ver=meta['unity_version']
def report(n,title,detail='SELECT + START PARA CANCELAR',rc=0):
    print(n,title,detail,flush=True)
    if os.getenv('DANI_PREP_STATUS'):
        p=Path(os.environ['DANI_PREP_STATUS'])
        tmp=p.with_suffix('.tmp')
        tmp.write_text(f"{n}\n{title}\n{detail}\n{rc}\n",encoding='utf8')
        os.replace(tmp,p)
def digest(p):
    h=hashlib.sha256()
    with p.open('rb') as f:
        for block in iter(lambda:f.read(1048576),b''):h.update(block)
    return h.hexdigest()
def valid(root,files):
    return all((root/n).is_file() and digest(root/n)==h for n,h in files.items())
def run_patch(work,source,output,*options):
    if os.name=='nt':dn=t/'windows/dotnet/dotnet.exe'
    else:
        dn=work/'dotnet/dotnet'
        if digest(t/'dotnet-runtime.tar.gz')!=meta['dotnet']:raise ValueError('Runtime .NET incorrecto')
        with tarfile.open(t/'dotnet-runtime.tar.gz') as tar:tar.extractall(dn.parent,filter='data')
    env=dict(os.environ,DOTNET_SYSTEM_GLOBALIZATION_INVARIANT='1',DOTNET_NOLOGO='1',DOTNET_CLI_HOME=str(work),DOTNET_CLI_TELEMETRY_OPTOUT='1')
    subprocess.run([str(dn),str(t/'managed/Patch.dll'),str(source),str(output),*options],env=env,check=True)
MARK='.alienstrike-ready'
APK='alienstrike.apk'
def ready(root):
    try:
        folder=root/'game'
        info=json.loads((folder/MARK).read_bytes())
        if info['id']!=meta['id'] or info['pad']!=digest(t/'managed/AlienPad.dll'):return False
        if not {'lib/libunity.so','lib/libmono.so',APK,'android_package.json','plugins.map'}<=info['files'].keys():return False
        for key,size in info['files'].items():
            if Path(key).anchor or '..' in Path(key).parts or not (folder/key).is_file() or (folder/key).stat().st_size!=size:return False
        with zipfile.ZipFile(folder/APK) as z:
            for name,sha in [('AlienPad.dll',info['pad']),('Assembly-CSharp.dll',info['assembly'])]:
                if hashlib.sha256(z.read('assets/bin/Data/Managed/'+name)).hexdigest()!=sha:return False
        return True
    except (OSError,TypeError,KeyError,ValueError,zipfile.BadZipFile):return False
def seal(out,managed):
    files={f.relative_to(out).as_posix():f.stat().st_size for f in out.rglob('*') if f.is_file() and f.name!=MARK}
    if not all(files.get('lib/'+name) for name in ('libmonobdwgc-2.0.so','libMonoPosixHelper.so','libmono-native.so','libmain.so','libunity.so','libmono.so')):raise ValueError('Faltan bibliotecas ARM')
    (out/MARK).write_text(json.dumps(dict(id=meta['id'],files=files,pad=digest(managed/'AlienPad.dll'),assembly=digest(managed/'Assembly-CSharp.dll'))),encoding='utf8')

# R2 stores its managed game code inside a ZIP32/STORE container. Migrate only
# the adapter's own library. Never remove or unpack game assets or save files.
def update_text(root):
    from copy import copy
    folder=root/'game'
    manifest=folder/MARK
    archive=folder/APK
    old='9f0b488593122091802268bcec752720cfd8f1f27a0855cdf778ea355eee167c'
    if not manifest.is_file() or not archive.is_file():return False
    info=json.loads(manifest.read_bytes())
    if info.get('id')!=meta['id'] or info.get('pad')!=old:return False
    if folder.is_symlink() or archive.is_symlink() or manifest.is_symlink():return False
    base='assets/bin/Data/Managed/'
    entry=base+'AlienPad.dll'
    dll=(t/'managed/AlienPad.dll').read_bytes()
    new=hashlib.sha256(dll).hexdigest()
    if len(dll)%4 or new==old:return False
    def pad_hash(z):
        if hashlib.sha256(z.read(base+'Assembly-CSharp.dll')).hexdigest()!=info['assembly']:
            raise ValueError('Assembly-CSharp no coincide con la instalación de Alien Strike')
        return hashlib.sha256(z.read(entry)).hexdigest()
    with zipfile.ZipFile(archive) as z:
        installed=pad_hash(z)
        index=z.infolist()
        if len(index)!=len({i.filename for i in index}):return False
        if any(i.compress_type!=zipfile.ZIP_STORED for i in index):return False
        if installed not in (old,new):return False
        if installed==old and (archive.stat().st_size!=info['files'][APK] or z.getinfo(entry).file_size%4):return False
    if installed==old:
        size=archive.stat().st_size
        if shutil.disk_usage(folder).free < size+16*1024*1024:
            raise OSError('Deja 700 MB libres para actualizar los textos')
        report(5,'ACTUALIZANDO TEXTOS')
        # Keep the installed file usable until the replacement is fully verified.
        temp=folder/'.alienstrike-textos-r3.tmp'
        if temp.is_symlink() or (temp.exists() and not temp.is_file()):return False
        try:
            written=0
            last=5
            with zipfile.ZipFile(archive) as src,temp.open('wb') as fp:
                with zipfile.ZipFile(fp,'w',allowZip64=False) as dst:
                    for i in index:
                        dest=copy(i)
                        if i.filename==entry:
                            dst.writestr(dest,dll)
                            continue
                        with src.open(i) as fi,dst.open(dest,'w') as fo:
                            while True:
                                chunk=fi.read(1024*1024)
                                if not chunk:break
                                fo.write(chunk)
                                written+=len(chunk)
                                percent=5+int(70*written/size)
                                if percent>=last+3:
                                    report(percent,'ACTUALIZANDO TEXTOS')
                                    last=percent
                fp.flush()
                os.fsync(fp.fileno())
            report(80,'VERIFICANDO TEXTOS')
            with zipfile.ZipFile(temp) as check:
                if pad_hash(check)!=new or check.testzip() is not None:raise ValueError('Error al actualizar textos')
                if [(i.filename,i.CRC,i.file_size) for i in index if i.filename!=entry]!=[(i.filename,i.CRC,i.file_size) for i in check.infolist() if i.filename!=entry]:
                    raise ValueError('No coincide el contenido del juego')
            os.replace(temp,archive)
        finally:
            if temp.is_file():temp.unlink()
    # If interrupted between the two replacements, only the marker needs repair.
    info['pad']=new
    info['files'][APK]=archive.stat().st_size
    marker=folder/'.alienstrike-textos-r3.json.tmp'
    if marker.is_symlink():raise ValueError('Ruta de instalación incorrecta')
    marker.write_text(json.dumps(info),encoding='utf8')
    os.replace(marker,manifest)
    if not ready(root):raise ValueError('Revisa los archivos de la carpeta game')
    return True

def install(root):
    if ready(root):return
    if update_text(root):return
    if (root/'game').exists():raise ValueError('Hay una instalación distinta o incompleta en game. Se conserva sin cambios.')
    from convert import convert
    from stage import stage
    from pmunity import player
    original=root/'gamedata'
    src=next((f.parent.parent for f in original.rglob('globalgamemanagers') if f.parent.name=='Alien Strike - Blasting the Intruders_Data'),None)
    if src is None:raise ValueError('Faltan Alien Strike - Blasting the Intruders_Data y MonoBleedingEdge/etc en gamedata')
    work=root/'.alienstrike-work'
    if work.is_symlink() or work.resolve().parent!=root.resolve():raise ValueError('Temporal no valido')
    work.mkdir(exist_ok=True)
    if shutil.disk_usage(root).free+sum(p.stat().st_size for p in work.rglob('*') if p.is_file()) < 4*(1<<30):raise OSError('Se necesitan 4 GiB libres además del original')
    report(1,'COMPROBANDO ALIEN STRIKE PC')
    for i,(name,h) in enumerate(meta['files'].items()):
        f=src/name
        if not f.is_file() or digest(f)!=h:raise ValueError('Falta o no coincide '+name)
        if i%48==0:report(2+int(i*11/len(meta['files'])),'VERIFICANDO ALIEN STRIKE')
    official=work/'player'
    if not valid(official,meta['player']):
        report(14,'PREPARANDO UNITY MONO ARMV7','MODULO OFICIAL DE UNITY')
        local=original/Path(meta['url']).name
        if local.is_file() and local.stat().st_size<10000000:raise ValueError('Modulo de Unity incompleto')
        player.fetch(ver,str(official),installer=str(local) if local.is_file() else meta['url'])
        if not valid(official,meta['player']):raise ValueError('Modulo de Unity no verificado')
    from pmunity import winbcl
    bcl=work/'bcl'
    if not valid(bcl,meta['bcl']):
        report(17,'PREPARANDO LAS BIBLIOTECAS DE MONO')
        editor=original/Path(meta['editor']).name
        winbcl.supply(str(src/'Alien Strike - Blasting the Intruders_Data'),str(bcl),version=ver,installer=str(editor) if editor.is_file() else meta['editor'],player=str(official))
        if not valid(bcl,meta['bcl']):raise ValueError('Bibliotecas de Mono incorrectas')
    data=src/'Alien Strike - Blasting the Intruders_Data'
    windows=os.name=='nt'
    steps={'shaders':(20,'CONVIRTIENDO SHADERS A GLES3'),'textures':(43,'OPTIMIZANDO TEXTURAS ASTC'),'audio':(62,'OPTIMIZANDO AUDIO EN MEMORIA'),'settings':(64,'AJUSTANDO GRAFICOS'),'quality':(66,'CONFIGURANDO CALIDAD')}
    convert(data,work,t/('windows/pmhlslcc.exe' if windows else 'pmhlslcc'),4 if windows else 2,lambda n:report(*steps[n]))
    report(70,'ADAPTANDO EL MANDO Y MONO')
    managed=work/'managed'
    managed.mkdir(exist_ok=True)
    shutil.copyfile(t/'managed/AlienPad.dll',managed/'AlienPad.dll')
    run_patch(work,data/'Managed',managed)
    report(78,'CREANDO ARCHIVOS DEL JUEGO')
    out=stage(src,work,sorted(managed.glob('*.dll')))
    report(96,'VERIFICANDO DATOS')
    seal(out,managed)
    os.replace(out,root/'game')
    if not ready(root):raise ValueError('Instalación incompleta')
    if work.resolve().parent==root.resolve() and work.name=='.alienstrike-work' and not work.is_symlink():
        shutil.rmtree(work,ignore_errors=True)
if __name__=='__main__':
    ap=argparse.ArgumentParser()
    ap.add_argument('--root',type=Path,default=here)
    ap.add_argument('--check',action='store_true')
    arg=ap.parse_args()
    if arg.check:sys.exit(0 if ready(arg.root) else 1)
    try:
        install(arg.root.resolve())
        report(100,'ALIEN STRIKE LISTO','',1)
    except (Exception,SystemExit) as exc:
        report(0,'NO SE PUDO PREPARAR',str(exc)[0:85],-1)
        raise
