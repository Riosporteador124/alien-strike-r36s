def stage(src,work,patches=()):
    from pmunity import android_data
    import shutil, zipfile
    out=work/'stage'
    args=['--src',str(work/'converted'),'--pkg',str(work/'player'),'--out',str(out),'--name','alienstrike',
          '--mono-etc',str(src/'MonoBleedingEdge/etc'),'--package','com.portlandia.alienstrike',
          '--verify-bundles','1','--streaming-assets','loose','--graphics-apis','11','--mt-rendering','on','--blit','never','--swappy','off','--min-sdk','22','--min-gles','3.0','--pack','all']
    for p in list(patches)+sorted((work/'bcl').glob('*.dll')):args+=['--managed-file',str(p)]
    android_data.main(args)
    game=out/'zip'
    (game/'lib').mkdir(exist_ok=True)
    for p in (work/'player').rglob('*.so'):
        if p.parent.name=='armeabi-v7a':
            shutil.copyfile(p,game/'lib'/p.name)
    shutil.copyfile(game/'lib/libmonobdwgc-2.0.so',game/'lib/libmono.so')
    add_catalog(game)
    with zipfile.ZipFile(game/'alienstrike.apk') as z:
        assert not z.testzip()
    return game

def add_catalog(game):
    import zipfile
    with zipfile.ZipFile(game/'alienstrike.apk','a',compression=zipfile.ZIP_STORED) as z:
        for name in ['aa/settings.json','aa/catalog.json','aa/AddressablesLink/link.xml']+[f.relative_to(game/'Game_Data/StreamingAssets').as_posix() for f in sorted((game/'Game_Data/StreamingAssets/aa').rglob('*.bundle'))]:
            f=game/'Game_Data/StreamingAssets'/name
            if f.is_file() and 'assets/'+name not in z.namelist():
                z.writestr('assets/'+name,f.read_bytes())
