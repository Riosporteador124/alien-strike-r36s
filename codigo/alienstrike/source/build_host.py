import subprocess
from pathlib import Path
here=Path(__file__).resolve().parent
root=here.parents[3]
im=root/'IronMeat_Opt'
src=im/'src/IronMeat_ArkOS/pc-work/host-build/runtime'
b=im/'host-r36-build'
old=root/'NeonAbyss_ArkOS/work'
out=here.parents[2]/'work/fit'
out.mkdir(parents=True,exist_ok=True)
zig=root/'PorteadorUniversal/datos/toolchains/zig-0.13.0/zig-windows-x86_64-0.13.0/zig.exe'
target=[zig,'cc','-target','arm-linux-gnueabihf.2.30','-mcpu=cortex_a7','-mfpu=neon-vfpv4']
obj={i.name:i for i in (b/'objects').glob('*.o')}
for unit in ['host_ironmeat_fps','host_frames','host_glhooks','host_plugins','host_neon_audio','loader_hybris_compat','loader_so_loader']:
 o=old/(unit+'.o')
 assert o.is_file()
 obj[o.name]=o
for unit in ('fbdev','display'):
 loader=False
 flags=[]
 path=here/(unit+'.c')
 o=out/(('loader_' if loader else 'host_')+unit+'.o')
 subprocess.run([*target,'-O2','-g0','-fPIC','-D_FILE_OFFSET_BITS=64',*['-I'+str(i) for i in [src/'host',src/'loader',src/'jni/include',src/'jni',b/'include',b/'include/SDL2']],'-include',b/'glibc-compat.h',*flags,'-c',path,'-o',o],check=True)
 obj[o.name]=o
subprocess.run([*target,'-rdynamic','-o',out/'host4',*obj.values(),'-Wl,-u,__gnu_Unwind_Find_exidx','-L'+str(b),'-l:libSDL2-2.0.so.0','-l:libz.so.1','-l:libgcc_s.so.1','-ldl','-lpthread','-lm','-lrt'],check=True)
print('host OK',(out/'host4').stat().st_size)
