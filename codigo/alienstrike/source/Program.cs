using Mono.Cecil;
using Mono.Cecil.Cil;
var dir=args[0];
var output=args[1];
var res=new DefaultAssemblyResolver();res.AddSearchDirectory(dir);res.AddSearchDirectory(output);
var rp=new ReaderParameters{AssemblyResolver=res};
var game=ModuleDefinition.ReadModule(Path.Combine(dir,"Assembly-CSharp.dll"),rp);
var all=game.GetTypes().ToArray();
var meth=all.SelectMany(t=>t.Methods).Where(m=>m.HasBody).ToArray();
var calls=meth.SelectMany(m=>m.Body.Instructions.Where(i=>i.Operand is MethodReference).Select(i=>(m,i,f:(MethodReference)i.Operand)));
if(args.Length>2){
 File.WriteAllLines(Path.Combine(output,"types.txt"),all.Select(t=>t.FullName+" "+string.Join(" ",t.Methods.Select(m=>m.Name))));
 File.WriteAllLines(Path.Combine(output,"calls.txt"),calls.Where(x=>x.f.DeclaringType.Namespace.StartsWith("UnityEngine.InputSystem")||x.f.DeclaringType.Namespace.StartsWith("Steamworks")||x.f.DeclaringType.Namespace.StartsWith("UnityEngine") && new[]{"Input","Screen","Application","Gamepad","QualitySettings","PlayerPrefs"}.Contains(x.f.DeclaringType.Name)).Select(x=>x.m.DeclaringType+"::"+x.m.Name+" "+x.f+" ["+x.i.Previous?.Operand+"]"));
 File.WriteAllLines(Path.Combine(output,"il.txt"),meth.SelectMany(m=>new[]{"### "+m.FullName}.Concat(m.Body.Instructions.Select(i=>i.ToString()))));
 return;
}
using var pad=ModuleDefinition.ReadModule(Path.Combine(output,"AlienPad.dll"),rp);
MethodReference Ref(string n)=>game.ImportReference(pad.GetType("AlienPad").Methods.Single(m=>m.Name==n));

foreach (var m in meth.Where(m=>m.Name=="Awake" && m.DeclaringType.Name is "PlayerConfigurationManager" or "GameManager" or "ManualPlayerJoin" or "StartUI")){
 m.Body.Instructions.Insert(0,Instruction.Create(OpCodes.Call,Ref("Boot")));
}

foreach(var (m,i,f) in calls.ToArray()){
 if(m.DeclaringType.Name=="FixFullScreenResolution"){
  string? target=f.FullName switch {
   "System.Void UnityEngine.QualitySettings::set_vSyncCount(System.Int32)"=>"VSync",
   "System.Void UnityEngine.Screen::SetResolution(System.Int32,System.Int32,UnityEngine.FullScreenMode)"=>"KeepMode",
   "System.Void UnityEngine.Screen::set_fullScreenMode(UnityEngine.FullScreenMode)"=>"Full",
   _=>null};
  if(target!=null){i.OpCode=OpCodes.Call;i.Operand=Ref(target);}
 }
 // Replace per-frame Camera.main tag search in Tracker/IAVisionCircle with cached main camera
 if((m.DeclaringType.Name=="Tracker" || m.DeclaringType.Name=="IAVisionCircle") &&
    f.FullName=="UnityEngine.Camera UnityEngine.Camera::get_main()"){
  i.OpCode=OpCodes.Call;i.Operand=Ref("CachedMainCam");
 }
}

// Replace PushStartFade::SetTextAlpha(float) with CanvasRenderer.SetAlpha (eliminates per-frame TMP mesh/Canvas rebuild)
var psfType=all.FirstOrDefault(t=>t.Name=="PushStartFade");
if(psfType!=null){
 var fld=psfType.Fields.FirstOrDefault(f=>f.Name=="textMeshProUGUI");
 var setA=psfType.Methods.FirstOrDefault(m=>m.Name=="SetTextAlpha" && m.Parameters.Count==1 && m.HasBody);
 if(fld!=null && setA!=null){
  var il=setA.Body.GetILProcessor();
  setA.Body.Variables.Clear();
  setA.Body.ExceptionHandlers.Clear();
  setA.Body.Instructions.Clear();
  il.Append(Instruction.Create(OpCodes.Ldarg_0));
  il.Append(Instruction.Create(OpCodes.Ldfld,fld));
  il.Append(Instruction.Create(OpCodes.Ldarg_1));
  il.Append(Instruction.Create(OpCodes.Call,Ref("SetGraphicAlpha")));
  il.Append(Instruction.Create(OpCodes.Ret));
 }
}
Console.WriteLine($"Patch OK: PushStartFade={(psfType!=null)} (enemy culling moved to zero-cost 16-frame Behaviour.enabled in AlienPad)");
game.Write(Path.Combine(output,"Assembly-CSharp.dll"));
