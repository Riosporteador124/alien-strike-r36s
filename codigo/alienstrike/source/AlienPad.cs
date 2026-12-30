using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public sealed class AlienPad : MonoBehaviour {
 [DllImport("ironmeat_input",CallingConvention=CallingConvention.Cdecl)]
 static extern void ironmeat_input_snapshot(IntPtr buf);
 static readonly IntPtr buf=Marshal.AllocHGlobal(512);
 static readonly float[] axis=new float[8];
 static int last=-1;
 static bool ready,trace=Environment.GetEnvironmentVariable("ALIENSTRIKE_TRACE")=="1";
 static Gamepad pad;
 static GamepadState old;

 // Cached scene state for zero-per-frame-icall distance culling and Camera.main cache
 static Camera mainCam;
 static Transform mainCamTr;
 static float camX,camY;
 static bool hasCam;
 static bool needRescan;
 static float rescanAt;
 static string lastScene="";

 struct TrackedLight { public Light2D light; public Transform tr; public bool isCamChild; public bool origEnabled; }
 struct TrackedBody  { public Rigidbody2D rb; public Transform tr; }
 struct TrackedAnim  { public Animator anim; public Transform tr; }
 struct TrackedBehav { public MonoBehaviour mb; public Transform tr; }

 static readonly List<TrackedLight> cullLights=new List<TrackedLight>(128);
 static readonly List<TrackedBody>  cullBodies=new List<TrackedBody>(256);
 static readonly List<TrackedAnim>  cullAnims=new List<TrackedAnim>(512);
 static readonly List<TrackedBehav> cullBehavs=new List<TrackedBehav>(512);

 static Light2D globalLight;
 static bool globalMuted;
 static bool hasShadowCasters;

 static readonly HashSet<string> cullEnemyScripts=new HashSet<string>{
  "RayCastObstacleJump","RayCastObstacle","AlienSlimeRaycast","AlienWalkController",
  "AlienSlimeController","AlienAcidController","AlienBee5sController","AlienLacaioStage1Jump",
  "SpawnCheckEnemyWall","HitInfoController","IALastPlayerPosition",
  "EyeOne","EyeOneAway","EyeTwo","EyeTree","miniEye","AlienBikeMoviment",
  "AlienLacaioLastStageController","EnemyRunAndGun","AlienEyeController",
  "AlienBeeInfiniteUntilDeadController","AliemBombController","WeaponDrone",
  "AlienEyeFlyController","AlienPurpleController","EnemyParasiteController",
  "IAVisionCircle"
 };

 public static void Boot(){
  if(ready)return;
  ready=true;
  var go=new GameObject("Alien Strike ARM");
  DontDestroyOnLoad(go);go.AddComponent<AlienPad>();
  Cursor.visible=false;Application.targetFrameRate=60;QualitySettings.vSyncCount=0;
  Physics2D.velocityIterations=6;
  Physics2D.positionIterations=2;
  var urp=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
  if(urp!=null){
   urp.supportsHDR=false;
   urp.msaaSampleCount=1;
  }
  SceneManager.sceneLoaded+=Scene;
  InputSystem.onBeforeUpdate+=Poll;
  Debug.Log("[AS] ARM "+Screen.width+"x"+Screen.height+" audio "+AudioSettings.outputSampleRate+" opt=w3-text");
 }

 // The UI uses the full logical framebuffer. Only lower the world resolution
 // after moving the HUD onto Unity's final ScreenSpaceOverlay canvas.
 static bool overlayReady;
 static void UpdateReadability(){
  var urp=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
  if(urp!=null && Screen.width==640 && Screen.height==360){
   float scale=overlayReady ? 0.75f : 1f;
   if(!Mathf.Approximately(urp.renderScale,scale)) urp.renderScale=scale;
   if(overlayReady) urp.upscalingFilter=UpscalingFilterSelection.Point;
  }

  // Tune shared SDF atlases once on scene load and on the delayed scene scan.
  // Do not clone a material for each label or touch the original UI layout.
  int sharp=Shader.PropertyToID("_Sharpness");
  int gradient=Shader.PropertyToID("_GradientScale");
  int dilate=Shader.PropertyToID("_FaceDilate");
  var materials=Resources.FindObjectsOfTypeAll<Material>();
  int count=0;
  for(int i=0;i<materials.Length;i++){
   Material mat=materials[i];
   if(mat==null || !mat.HasProperty(gradient) || !mat.HasProperty(sharp))continue;
   string name=mat.name;
   bool pixel=name.StartsWith("Pixel Square",StringComparison.Ordinal) ||
              name.StartsWith("UpheavalPro",StringComparison.Ordinal);
   bool arcade=name.StartsWith("ARCADECLASSIC",StringComparison.Ordinal);
   bool fallback=name.StartsWith("NotoSans",StringComparison.Ordinal) ||
                 name.StartsWith("LiberationSans",StringComparison.Ordinal);
   if(!pixel && !arcade && !fallback)continue;
   float target=pixel ? 0.55f : (arcade ? 0.4f : 0.25f);
   if(mat.GetFloat(sharp)<target) mat.SetFloat(sharp,target);
   if(pixel && mat.HasProperty(dilate) && mat.GetFloat(dilate)==0f)
    mat.SetFloat(dilate,0.025f);
   count++;
  }
  Debug.Log("[AS] UI "+Screen.width+"x"+Screen.height+" SDF="+count+
            " worldScale="+(urp!=null ? urp.renderScale : 1f));
 }

 static void Scene(Scene scene, LoadSceneMode mode){
  if(mode==LoadSceneMode.Single) overlayReady=false;
  string sname=scene.name;
  Debug.Log("[AS] Scene "+sname+" t="+Time.realtimeSinceStartup);
  if(mode==LoadSceneMode.Single && !string.IsNullOrEmpty(lastScene) && lastScene!=sname && sname!="StartGame"){
   Resources.UnloadUnusedAssets();
  }
  lastScene=sname;
  OptimizeScene();
  needRescan=true;
  rescanAt=Time.realtimeSinceStartup+0.6f;
 }

 static bool IsProtectedHierarchy(Transform t){
  while(t!=null){
   string n=t.name;
   if(n.IndexOf("Player",StringComparison.OrdinalIgnoreCase)>=0 ||
      n.IndexOf("Boss",StringComparison.OrdinalIgnoreCase)>=0 ||
      n.IndexOf("Transition",StringComparison.OrdinalIgnoreCase)>=0 ||
      n.IndexOf("Bullet",StringComparison.OrdinalIgnoreCase)>=0 ||
      n.IndexOf("Camera",StringComparison.OrdinalIgnoreCase)>=0 ||
      n.IndexOf("HUD",StringComparison.OrdinalIgnoreCase)>=0 ||
      n.IndexOf("Canvas",StringComparison.OrdinalIgnoreCase)>=0) return true;
   if(t.GetComponent<Canvas>()!=null) return true;
   t=t.parent;
  }
  return false;
 }

 static bool IsUnderStage(Transform t){
  while(t!=null){
   if(t.name=="Stage") return true;
   t=t.parent;
  }
  return false;
 }

 static bool IsUnderCamera(Transform t){
  while(t!=null){
   if(t.name=="Main Camera" || t.name=="Cameras") return true;
   t=t.parent;
  }
  return false;
 }

 static bool IsDynamicPropProtected(Transform t){
  while(t!=null){
   string n=t.name;
   if(n.IndexOf("Truck",StringComparison.OrdinalIgnoreCase)>=0 ||
      n.IndexOf("Car",StringComparison.OrdinalIgnoreCase)>=0 ||
      n.IndexOf("Train",StringComparison.OrdinalIgnoreCase)>=0 ||
      n.IndexOf("Elevat",StringComparison.OrdinalIgnoreCase)>=0 ||
      n.IndexOf("Plat",StringComparison.OrdinalIgnoreCase)>=0 ||
      n.IndexOf("Door",StringComparison.OrdinalIgnoreCase)>=0 ||
      n.IndexOf("Bridge",StringComparison.OrdinalIgnoreCase)>=0 ||
      n.IndexOf("Intro",StringComparison.OrdinalIgnoreCase)>=0) return true;
   t=t.parent;
  }
  return false;
 }

 static void OptimizeScene(){
  mainCam=null; mainCamTr=null;
  Camera overlayCam=null;
  var cams=Camera.allCameras;
  for(int i=0;i<cams.Length;i++){
   var cam=cams[i];
   if(cam==null || cam.targetTexture!=null)continue;
   var more=cam.GetComponent<UniversalAdditionalCameraData>();
   if(more!=null){
    more.renderPostProcessing=false;
    more.renderShadows=false;
    more.antialiasing=AntialiasingMode.None;
    more.requiresColorOption=CameraOverrideOption.Off;
    more.requiresDepthOption=CameraOverrideOption.Off;
    if(more.renderType==CameraRenderType.Overlay && cam.name=="NoPostProcessing" && (cam.cullingMask==0x20 || cam.cullingMask==32)){
     overlayCam=cam;
    }
   }
   cam.allowMSAA=false;cam.allowHDR=false;
   if(cam.CompareTag("MainCamera") || cam.name=="Main Camera") mainCam=cam;
  }
  if(mainCam==null){
   for(int i=0;i<cams.Length;i++){
    var c=cams[i];
    if(c!=null && c.targetTexture==null && c!=overlayCam){ mainCam=c; break; }
   }
  }
  if(mainCam!=null) mainCamTr=mainCam.transform;

  // Eliminate redundant URP Camera Stack (NoPostProcessing overlay -> ScreenSpaceOverlay Canvas)
  if(mainCam!=null && overlayCam!=null){
   var canvases=UnityEngine.Object.FindObjectsOfType<Canvas>(true);
   for(int i=0;i<canvases.Length;i++){
    var cv=canvases[i];
    if(cv!=null && cv.renderMode==RenderMode.ScreenSpaceCamera && cv.worldCamera==overlayCam){
     int order=cv.sortingOrder;
     cv.renderMode=RenderMode.ScreenSpaceOverlay;
     cv.worldCamera=null;
     cv.sortingOrder=order;
     overlayReady=true;
    }
   }
   var mdata=mainCam.GetComponent<UniversalAdditionalCameraData>();
   if(mdata!=null && mdata.cameraStack!=null){
    mdata.cameraStack.Remove(overlayCam);
   }
   overlayCam.enabled=false;
  }

  UpdateReadability();

  // Cull off-screen Animators + track Stage Animators for wide-margin distance disable (>16u)
  cullAnims.Clear();
  var anims=UnityEngine.Object.FindObjectsOfType<Animator>(true);
  int culledAnims=0;
  for(int i=0;i<anims.Length;i++){
   var a=anims[i];
   if(a==null || (a.transform is RectTransform))continue;
   if(IsProtectedHierarchy(a.transform))continue;
   if(a.cullingMode!=AnimatorCullingMode.CullCompletely){
    a.cullingMode=AnimatorCullingMode.CullCompletely;
    culledAnims++;
   }
   if(IsUnderStage(a.transform) && !IsDynamicPropProtected(a.transform)){
    cullAnims.Add(new TrackedAnim{ anim=a, tr=a.transform });
   }
  }

  // Ensure ParticleSystems auto-cull when off-screen
  var pss=UnityEngine.Object.FindObjectsOfType<ParticleSystem>(true);
  for(int i=0;i<pss.Length;i++){
   var ps=pss[i];
   if(ps==null)continue;
   var main=ps.main;
   if(main.cullingMode!=ParticleSystemCullingMode.Automatic)
    main.cullingMode=ParticleSystemCullingMode.Automatic;
  }

  // Check if any ShadowCaster2D exists in this scene; if none, disable Light2D shadow passes
  // (eliminates wasted 4x4 shadow RT + ShadowRendering.PrerenderShadows every frame)
  hasShadowCasters=UnityEngine.Object.FindObjectsOfType<ShadowCaster2D>(true).Length>0;

  // Track GlobalLight + non-global Light2Ds (including Main Camera child lights)
  cullLights.Clear();
  globalLight=null;
  globalMuted=false;
  var lights=UnityEngine.Object.FindObjectsOfType<Light2D>(true);
  for(int i=0;i<lights.Length;i++){
   var l=lights[i];
   if(l==null)continue;
   if(!hasShadowCasters && l.shadowsEnabled) l.shadowsEnabled=false;
   if(l.lightType==Light2D.LightType.Global){
    if(globalLight==null || l.gameObject.activeInHierarchy) globalLight=l;
    continue;
   }
   cullLights.Add(new TrackedLight{ light=l, tr=l.transform, isCamChild=IsUnderCamera(l.transform), origEnabled=l.enabled });
  }

  // Track common-enemy & NPC Rigidbody2Ds
  cullBodies.Clear();
  var rbs=UnityEngine.Object.FindObjectsOfType<Rigidbody2D>(true);
  for(int i=0;i<rbs.Length;i++){
   var rb=rbs[i];
   if(rb==null || rb.bodyType==RigidbodyType2D.Static)continue;
   if(IsProtectedHierarchy(rb.transform) || IsDynamicPropProtected(rb.transform))continue;
   bool isEnemy = rb.GetComponent("BaseEnemyDamageController")!=null ||
                  rb.GetComponent("FlyingEnemyDamageController")!=null ||
                  rb.name.IndexOf("NPCRun",StringComparison.OrdinalIgnoreCase)>=0 ||
                  rb.name.IndexOf("Alien",StringComparison.OrdinalIgnoreCase)>=0;
   if(isEnemy){
    cullBodies.Add(new TrackedBody{ rb=rb, tr=rb.transform });
   }
  }

  // Track common enemy MonoBehaviour scripts for zero-per-frame-overhead enabled toggling
  // (replaces per-frame IL NearCam(this) calls that cost ~2.5 ms/frame in get_transform/IsNativeObjectAlive)
  cullBehavs.Clear();
  var mbs=UnityEngine.Object.FindObjectsOfType<MonoBehaviour>(true);
  for(int i=0;i<mbs.Length;i++){
   var mb=mbs[i];
   if(mb==null)continue;
   string tn=mb.GetType().Name;
   if(!cullEnemyScripts.Contains(tn))continue;
   if(IsProtectedHierarchy(mb.transform))continue;
   cullBehavs.Add(new TrackedBehav{ mb=mb, tr=mb.transform });
  }

  UpdateCamPos();
  ApplyDistanceCulling(true);
  Debug.Log("[AS] Opt animCull="+culledAnims+" trackAnim="+cullAnims.Count+" behav="+cullBehavs.Count+" ps="+pss.Length+" lights="+cullLights.Count+" gLight="+(globalLight!=null)+" shad="+hasShadowCasters+" enemyRB="+cullBodies.Count+" mergedOverlay="+(overlayCam!=null));
 }

 static void UpdateCamPos(){
  if(mainCam==null || !mainCam.isActiveAndEnabled){
   mainCam=Camera.main;
   mainCamTr=mainCam!=null?mainCam.transform:null;
  }
  if(mainCamTr!=null){
   var p=mainCamTr.position;
   camX=p.x; camY=p.y; hasCam=true;
  } else {
   hasCam=false;
  }
 }

 static void UpdateLightingOpt(){
  // In LDR RGBA8 (supportsHDR=false), a Multiply (blendStyleIndex=0) GlobalLight with color~(1,1,1)
  // and intensity>=0.98 fills the lightmap to (1,1,1), clamping any additional blendStyleIndex=0 lights
  // to (1,1,1) as well — mathematically identical to unlit full-bright (as level9 already renders!).
  // If GlobalLight dims/tints (e.g. subway/sewer/boss) or any non-Multiply local light is near camera,
  // re-enable GlobalLight & nearby lights immediately so atmospheric lighting stays 100% authentic.
  bool whiteGlobal=false;
  if(globalLight!=null && globalLight.gameObject.activeInHierarchy && globalLight.blendStyleIndex==0){
   Color c=globalLight.color;
   float inten=globalLight.intensity;
   if(inten>=0.98f && c.r>=0.98f && c.g>=0.98f && c.b>=0.98f){
    whiteGlobal=true;
   }
  }
  bool anyNonMultiplyNear=false;
  for(int i=cullLights.Count-1;i>=0;i--){
   var tl=cullLights[i];
   if(tl.light==null){ cullLights.RemoveAt(i); continue; }
   if(!tl.light.gameObject.activeInHierarchy)continue;
   if(tl.light.blendStyleIndex!=0){
    if(tl.isCamChild){ anyNonMultiplyNear=true; }
    else if(hasCam){
     var p=tl.tr.position; float dx=p.x-camX, dy=p.y-camY;
     if(dx*dx+dy*dy<=196f) anyNonMultiplyNear=true;
    }
   }
  }
  bool muteIdentity = whiteGlobal && !anyNonMultiplyNear;
  if(muteIdentity){
   if(globalLight!=null && globalLight.enabled){ globalLight.enabled=false; globalMuted=true; }
   for(int i=cullLights.Count-1;i>=0;i--){
    var tl=cullLights[i];
    if(tl.light==null){ cullLights.RemoveAt(i); continue; }
    if(tl.light.blendStyleIndex==0 && tl.light.enabled) tl.light.enabled=false;
   }
  } else {
   if(globalMuted && globalLight!=null){ globalLight.enabled=true; globalMuted=false; }
   for(int i=cullLights.Count-1;i>=0;i--){
    var tl=cullLights[i];
    if(tl.light==null){ cullLights.RemoveAt(i); continue; }
    if(!tl.light.gameObject.activeInHierarchy)continue;
    if(tl.isCamChild){
     if(tl.origEnabled && !tl.light.enabled) tl.light.enabled=true;
     continue;
    }
    if(!hasCam)continue;
    var p=tl.tr.position;
    float dx=p.x-camX, dy=p.y-camY;
    float d2=dx*dx+dy*dy;
    if(tl.light.enabled){
     if(d2>196f) tl.light.enabled=false;
    } else if(tl.origEnabled){
     if(d2<=144f) tl.light.enabled=true;
    }
   }
  }
 }

 static void ApplyDistanceCulling(bool force){
  UpdateLightingOpt();
  if(!hasCam)return;
  for(int i=cullBodies.Count-1;i>=0;i--){
   var tb=cullBodies[i];
   if(tb.rb==null){ cullBodies.RemoveAt(i); continue; }
   if(!tb.rb.gameObject.activeInHierarchy)continue;
   var p=tb.tr.position;
   float dx=p.x-camX, dy=p.y-camY;
   float d2=dx*dx+dy*dy;
   if(tb.rb.simulated){
    if(d2>225f) tb.rb.simulated=false; // >15u
   } else {
    if(d2<=169f) tb.rb.simulated=true; // <=13u (>2 full screens before entering view)
   }
  }
  for(int i=cullAnims.Count-1;i>=0;i--){
   var ta=cullAnims[i];
   if(ta.anim==null){ cullAnims.RemoveAt(i); continue; }
   if(!ta.anim.gameObject.activeInHierarchy)continue;
   var p=ta.tr.position;
   float dx=p.x-camX, dy=p.y-camY;
   float d2=dx*dx+dy*dy;
   if(ta.anim.enabled){
    if(d2>256f) ta.anim.enabled=false; // >16u
   } else {
    if(d2<=196f) ta.anim.enabled=true; // <=14u
   }
  }
  for(int i=cullBehavs.Count-1;i>=0;i--){
   var tv=cullBehavs[i];
   if(tv.mb==null){ cullBehavs.RemoveAt(i); continue; }
   if(!tv.mb.gameObject.activeInHierarchy)continue;
   var p=tv.tr.position;
   float dx=p.x-camX, dy=p.y-camY;
   float d2=dx*dx+dy*dy;
   if(tv.mb.enabled){
    if(d2>196f) tv.mb.enabled=false; // >14u (>2.3 full screens)
   } else {
    if(d2<=144f) tv.mb.enabled=true; // <=12u (~2 full screens)
   }
  }
 }

 public static Camera CachedMainCam(){
  if(mainCam!=null && mainCam.isActiveAndEnabled) return mainCam;
  mainCam=Camera.main;
  mainCamTr=mainCam!=null?mainCam.transform:null;
  return mainCam;
 }

 public static void SetGraphicAlpha(Graphic g, float a){
  if(g==null)return;
  var cr=g.canvasRenderer;
  if(cr!=null) cr.SetAlpha(a);
 }

 public static void KeepMode(int x,int y,FullScreenMode mode){}
 public static void Full(FullScreenMode mode){}
 public static void VSync(int n){QualitySettings.vSyncCount=0;}

 void Start(){
  if(pad==null)pad=InputSystem.AddDevice<Gamepad>();
  Debug.Log("[AS] gamepads="+Gamepad.all.Count);
 }

 void Update(){
  if(needRescan && Time.realtimeSinceStartup>=rescanAt){
   needRescan=false;
   OptimizeScene();
  }
  UpdateCamPos();
  if((Time.frameCount & 15)==0){
   ApplyDistanceCulling(false);
  }
 }

 static float Dead(float a){return Mathf.Abs(a)>.16f?a:0f;}
 static void Poll(){
  if(pad==null || !pad.added)return;
  if(InputState.currentUpdateType!=InputUpdateType.Dynamic)return;
  ironmeat_input_snapshot(buf);
  Marshal.Copy(IntPtr.Add(buf,8),axis,0,8);
  int k=Marshal.ReadInt32(buf);
  float x=(k&16384)!=0?-1f:(k&32768)!=0?1f:axis[4];
  float y=(k&4096)!=0?1f:(k&8192)!=0?-1f:-axis[5];
  GamepadState s=new GamepadState();
  s.leftStick=new Vector2(x!=0?x:Dead(axis[0]),y!=0?y:Dead(-axis[1]));
  s.rightStick=new Vector2(Dead(axis[2]),Dead(-axis[3]));
  s.leftTrigger=(k&64)!=0?1f:axis[6];
  s.rightTrigger=(k&128)!=0?1f:axis[7];
  s=s.WithButton(GamepadButton.South,(k&1)!=0).WithButton(GamepadButton.East,(k&2)!=0)
   .WithButton(GamepadButton.West,(k&4)!=0).WithButton(GamepadButton.North,(k&8)!=0)
   .WithButton(GamepadButton.LeftShoulder,(k&16)!=0).WithButton(GamepadButton.RightShoulder,(k&32)!=0)
   .WithButton(GamepadButton.Start,(k&256)!=0).WithButton(GamepadButton.Select,(k&512)!=0)
   .WithButton(GamepadButton.LeftStick,(k&1024)!=0)
   .WithButton(GamepadButton.DpadUp,y>0.5f).WithButton(GamepadButton.DpadDown,y<-.5f)
   .WithButton(GamepadButton.DpadLeft,x<-.5f).WithButton(GamepadButton.DpadRight,x>.5f);
  if(last==k && s.buttons==old.buttons && s.leftStick==old.leftStick && s.rightStick==old.rightStick && s.leftTrigger==old.leftTrigger && s.rightTrigger==old.rightTrigger)return;
  InputSystem.QueueStateEvent(pad,s);
  if(trace && k!=last)Debug.Log("[AS] buttons="+k+" t="+Time.realtimeSinceStartup);
  old=s;last=k;
 }
}
