def _build_title_anims(out, threads):
    import os, re
    from pmunity.unity_io import Loaded, collect
    from pmunity import textures as TX
    sa1 = out / 'sharedassets1.assets'
    rs1 = out / 'sharedassets1.assets.resS'
    if not (sa1.is_file() and rs1.is_file()):
        return
    pat = re.compile(r'^(Composição 1_|Animation (Japan|korean) Logo|BrushTransitionAnimation|HorizontalCurtainTransitionAnimation)')
    lf = Loaded(str(sa1))
    astc = TX.Astc('fast', threads or os.cpu_count() or 2, mode='search')
    old_res = open(rs1, 'rb')
    new_res = bytearray()
    sizes = {}
    for pid, o in lf.objects('Texture2D'):
        tt = o.read_typetree()
        sd = tt.get('m_StreamData') or {}
        path, sz, off = sd.get('path', ''), sd.get('size', 0), sd.get('offset', 0)
        nm, w, h = tt.get('m_Name', ''), tt['m_Width'], tt['m_Height']
        if path.endswith('sharedassets1.assets.resS') and sz > 0:
            if pat.search(nm) and max(w, h) >= 512:
                img = o.read().image.convert('RGBA')
                nw, nh = max(16, (w // 2) & ~1), max(16, (h // 2) & ~1)
                raw = astc.encode(TX.downscale(img, nw, nh), (6, 6))
                new_off = len(new_res)
                new_res.extend(raw)
                tt['m_Width'], tt['m_Height'] = nw, nh
                tt['m_CompleteImageSize'] = len(raw)
                tt['m_TextureFormat'] = 50
                tt['m_MipCount'] = 1
                tt['m_StreamData']['offset'] = new_off
                tt['m_StreamData']['size'] = len(raw)
                o.save_typetree(tt)
                sizes[pid] = (w, h, nw, nh)
            else:
                old_res.seek(off)
                raw = old_res.read(sz)
                new_off = len(new_res)
                new_res.extend(raw)
                if new_off != off:
                    tt['m_StreamData']['offset'] = new_off
                    o.save_typetree(tt)
    old_res.close()
    if sizes:
        stats = {'atlas_entries': 0, 'sprites': 0}
        for obj, tree in TX.fix_references(lf, sizes, stats):
            obj.save_typetree(tree)
        tmp_a = sa1.with_name(sa1.name + '.mu-tmp')
        tmp_r = rs1.with_name(rs1.name + '.mu-tmp')
        tmp_a.write_bytes(lf.save())
        tmp_r.write_bytes(new_res)
    lf.close()
    collect()
    return bool(sizes)


def _shrink_title_anims(out, threads):
    # UnityPy readers can hold a mapped .resS until all local references
    # to the loaded objects have gone out of scope. Release them first.
    import gc, os, time
    targets = [out/'sharedassets1.assets', out/'sharedassets1.assets.resS']
    marker = out.parent/'title-pair.pending'
    done = out.parent/'title-pair.ok'
    if done.exists():
        return
    if not marker.exists():
        if not _build_title_anims(out, threads):
            done.write_text('ok')
            return
        marker.write_text('ready')
    gc.collect()
    for dest in targets:
        src = dest.with_name(dest.name+'.mu-tmp')
        if not src.exists():
            if not dest.is_file():
                raise FileNotFoundError(dest)
            continue
        for attempt in range(5):
            try:
                os.replace(src, dest)
                break
            except PermissionError:
                if attempt == 4:
                    raise
                gc.collect()
                time.sleep(0.15 * (attempt + 1))
    os.replace(marker, done)


def _stream_long_music(out):
    from pmunity.unity_io import Loaded, collect
    sa0 = out / 'sharedassets0.assets'
    if not sa0.is_file():
        return
    lf = Loaded(str(sa0))
    changed = False
    for pid, o in lf.objects('AudioClip'):
        t = o.read_typetree()
        if t.get('m_CompressionFormat') == 1 and t.get('m_LoadType') in (0, 1) and t.get('m_Length', 0.0) >= 15.0:
            t['m_LoadType'] = 2
            t['m_PreloadAudioData'] = False
            o.save_typetree(t)
            changed = True
    if changed:
        tmp = sa0.with_name(sa0.name + '.mu-tmp')
        tmp.write_bytes(lf.save())
    lf.close()
    collect()
    if changed:
        tmp.replace(sa0)


def _tune_urp2d(out, managed_dir):
    from pmunity.unity_io import Loaded, collect
    from pmunity import monotree as MT
    ggm = out / 'globalgamemanagers.assets'
    if not ggm.is_file() or not managed_dir.is_dir():
        return
    lf = Loaded(str(ggm))
    gen = MT.Generator(str(managed_dir))
    changed = False
    for pid, o in lf.objects('MonoBehaviour'):
        try:
            tt, node = MT.read(o, gen)
        except Exception:
            continue
        if not tt:
            continue
        if 'm_LightRenderTextureScale' in tt:
            tt['m_LightRenderTextureScale'] = 0.25
            o.save_typetree(tt, node)
            changed = True
        elif 'm_RendererDataList' in tt and 'm_SupportsHDR' in tt:
            tt['m_SupportsHDR'] = False
            tt['m_ColorGradingMode'] = 0
            tt['m_VolumeFrameworkUpdateMode'] = 1
            tt['m_UseFastSRGBLinearConversion'] = True
            tt['m_SupportDataDrivenLensFlare'] = False
            tt['m_MainLightShadowsSupported'] = False
            tt['m_AdditionalLightsRenderingMode'] = 0
            tt['m_StoreActionsOptimization'] = 1
            o.save_typetree(tt, node)
            changed = True
    if changed:
        tmp = ggm.with_name(ggm.name + '.mu-tmp')
        tmp.write_bytes(lf.save())
    lf.close()
    collect()
    if changed:
        tmp.replace(ggm)


def convert(data, work, hlslcc, threads, status=print):
    from pmunity import textures, settings, quality, audio, unity_version
    from pmunity.job import Job
    from pmunity.shaders import step
    import shutil
    if str(unity_version.of_data(str(data)))!='2022.3.62f2':
        raise ValueError("Se requiere Unity 2022.3.62f2")
    out=work/'converted'
    job=Job(str(data),str(out),{
      'version':1,
      'textures':{'quality':'fast','mode':'search','block':[6,6],'sharp_names':'(?i)font|glyph|pixel|button|textmesh|arial|ui[_ /]|icon|menu|hud','sharp_block':[4,4],'scale':1.0,
        'keep_max':32,'min_convert':8,'mips':'drop','threads':threads,'spill_mb':96},
      'audio':{'pcm_budget_mb':16,'compressed_min_s':2.0,'resident_scenes':2},
      'settings':{'graphics_apis':[11],'mouse_events':False},
      'quality':{'profile':'handheld','pixel_lights':0,'msaa':0,'shadow_resolution':0,'anisotropic':0,'soft_particles':False}})
    steps = [
        ('shaders', lambda: step.run(job, sources=('d3d11',), hlslcc=str(hlslcc), precision='mediump-frag')),
        ('textures', lambda: (textures.run(job), _shrink_title_anims(out, threads))),
        ('audio', lambda: (audio.run(job), _stream_long_music(out))),
        ('settings', lambda: settings.run(job)),
        ('quality', lambda: (quality.run(job), _tune_urp2d(out, data/'Managed'))),
    ]
    for name, fun in steps:
        status(name)
        flag=work/(name+'.ok')
        if not flag.exists():
            fun()
            flag.write_text('ok')
    for f in data.rglob('*'):
        if not f.is_file(): continue
        rel=f.relative_to(data)
        if rel.parts[0]=='Plugins' or f.suffix.lower() in ('.sav','.bak'):continue
        dst=out/rel
        if not dst.exists():
            dst.parent.mkdir(exist_ok=True,parents=True)
            tmp=dst.with_name(dst.name+'.mu-tmp')
            shutil.copyfile(f,tmp)
            tmp.replace(dst)
    return out
