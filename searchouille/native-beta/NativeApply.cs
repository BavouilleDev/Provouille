using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

internal static class NativeApply {
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int v);
 [DllImport("user32.dll")] static extern void mouse_event(uint flags,uint x,uint y,uint data,UIntPtr extra);
 const uint LeftDown=0x0002,LeftUp=0x0004,Move=0x0001;
 internal sealed class Outcome {
  public bool GestureSent;
  public string Message;
 }
 internal static Outcome Run(
  IntPtr host,string bridgeDir,string epoch,string[] row,string[][] catalog,string stamp,int generation,Func<int> liveGeneration,
  bool pointerRecorded,int pointerX,int pointerY,string projectKey){
  var outcome=new Outcome();outcome.GestureSent=false;
  try{
   if(row==null||row.Length!=4||row[2]!=AdobePresetIndex.Kind){outcome.Message="Ligne Adobe invalide.";return outcome;}
   NativePlanner.ExpectedProjectKey=NativePlanner.TitleProjectKey(NativePlanner.WindowTitle(host));if(NativePlanner.ExpectedProjectKey==null||NativePlanner.ExpectedProjectKey!=projectKey){
    outcome.Message="Projet actif non vérifiable.";return outcome;
   }
   if(String.IsNullOrEmpty(bridgeDir)||!Directory.Exists(bridgeDir)||!File.Exists(Path.Combine(bridgeDir,"provouille-bridge.marker"))||!File.Exists(Path.Combine(bridgeDir,"catalog.tsv"))){
    outcome.Message="Bridge indisponible. Lie Windows dans le panneau Searchouille.";return outcome;
   }
   if(String.IsNullOrEmpty(epoch)){outcome.Message="Bridge indisponible. Lie Windows dans le panneau Searchouille.";return outcome;}
   AdobePresetIndex.BindExact(catalog,row[0],row[1],row[3]);
   string live=AdobePresetIndex.LiveStamp();
   if(live!=stamp){outcome.Message="Instantané du catalogue Adobe périmé.";return outcome;}
   var first=Challenge(bridgeDir,epoch,"A",null);
   var second=Challenge(bridgeDir,epoch,"B",first.Item1);
   var proof=NativePlanner.ParseProof(first.Item2);
   var proofAgain=NativePlanner.ParseProof(second.Item2);
   if(!proof.Lab||!NativeApplyPlanner.SameSelection(proof,proofAgain)){outcome.Message="La sélection Premiere a changé ou le projet labo n'est pas lié.";return outcome;}
   if(!NativePlanner.HostReady(host)||GetForegroundWindow()!=host){outcome.Message="Fenêtre Premiere non vérifiée.";return outcome;}
   if(NativePlanner.ModalPresent(host)){outcome.Message="Une boîte de dialogue Premiere est ouverte.";return outcome;}
   int rev=NativePlanner.focusRevision;
   var surface=NativePlanner.Read(host,rev);
   if(!surface.Ok){outcome.Message=surface.Reason;return outcome;}
   NativePlanner.Frame effects;
   var probeHits=CaptureFrames(host,surface);
   if(!NativePlanner.BindEffectsFrame(surface,probeHits,row[3],row[1],out effects,false)){
    outcome.Message="Diagnostic lecture seule : panneau Effets non lié. Onglet actif, recherche unique, racine Presets et chemin requis. "+NativePlanner.EffectsDiagnostic(surface,probeHits,row[3]);return outcome;
   }
   if(!NativePlanner.SetSearch(host,rev,effects.Bounds,row[1])){outcome.Message="Recherche Effets non liée au nom exact.";return outcome;}
   Thread.Sleep(120);
   var obs1=ObserveEffects(host,rev,row[1],row[3],catalog);
   Thread.Sleep(90);
   var obs2=ObserveEffects(host,rev,row[1],row[3],catalog);
   var t1=ObserveTimeline(host,rev,proof,pointerX,pointerY);
   Thread.Sleep(90);
   var t2=ObserveTimeline(host,rev,proof,pointerX,pointerY);
   var req=new NativeApplyPlanner.Request();
   req.CatalogId=row[0];req.CatalogName=row[1];req.CatalogPath=row[3];
   req.CatalogStamp=stamp;req.LiveStamp=AdobePresetIndex.LiveStamp();req.CatalogGeneration=generation;req.LiveGeneration=liveGeneration();
   req.CatalogRows=catalog;req.Selection=proof;req.SelectionAgain=proofAgain;
   req.First=obs1;req.Second=obs2;req.Target=t1;req.TargetAgain=t2;
   req.PointerRecorded=pointerRecorded;req.PointerX=pointerX;req.PointerY=pointerY;
   req.BridgeAvailable=true;req.HostVerified=GetForegroundWindow()==host&&NativePlanner.HostReady(host);
   req.LabBound=proof.Lab&&NativePlanner.HostReady(host);
   var plan=NativeApplyPlanner.Build(req);
   if(!plan.Ok){outcome.Message=plan.Reason+" T="+t1.MatchCount+":"+t1.TrackVerified+":"+t1.StartEndVerified+":"+t1.PointerOnClip+" S="+obs1.SearchEditVerified+":"+obs1.ActiveTab+":"+obs1.PresetsRoot+":"+(obs1.IconHash!=null)+SourceDiag(obs1,row[1]);return outcome;}
   var again=Challenge(bridgeDir,epoch,"A",null);
   var againB=Challenge(bridgeDir,epoch,"B",again.Item1);
   if(!NativeApplyPlanner.SameSelection(proof,NativePlanner.ParseProof(againB.Item2))){outcome.Message="La sélection Premiere a changé.";return outcome;}
   if(liveGeneration()!=generation||AdobePresetIndex.LiveStamp()!=stamp){outcome.Message="Catalogue Adobe obsolète. Rouvre Searchouille.";return outcome;}
   string preflight=Preflight(host,rev,plan,proof,pointerX,pointerY,row[1],row[3],catalog);if(preflight!=null){outcome.Message="Contrôle avant glisser refusé : "+preflight;return outcome;}
   if(!DragOnce(host,rev,plan)){outcome.Message="Glisser annulé. Aucune nouvelle tentative.";return outcome;}
   outcome.GestureSent=true;
   outcome.Message="Glisser natif envoyé · résultat non vérifié dans Premiere.";
   return outcome;
  }catch(Exception ex){
   outcome.Message=String.IsNullOrEmpty(ex.Message)?"Application native interrompue.":ex.Message;
   return outcome;
  }finally{NativePlanner.ExpectedProjectKey=null;}
 }
 static Tuple<string,string> Challenge(string dir,string epoch,string phase,string nonce){
  if(nonce==null)nonce=Guid.NewGuid().ToString("N");
  string req=Path.Combine(dir,"native-selection.req"),ack=Path.Combine(dir,"native-selection.ack");
  try{if(File.Exists(ack))File.Delete(ack);}catch(IOException){}
  string body="SEL2\t"+nonce+"\t"+phase+"\t"+DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()+"\t"+epoch+"\t"+NativePlanner.ExpectedProjectKey;
  string tmp=req+".tmp";
  File.WriteAllText(tmp,body,new UTF8Encoding(false));
  if(File.Exists(req))File.Delete(req);
  File.Move(tmp,req);
  for(int i=0;i<20;i++){
   Thread.Sleep(80);
   if(!File.Exists(ack))continue;
   string text=File.ReadAllText(ack);
   if(text.Length>1600)throw new InvalidOperationException("Preuve trop longue.");
   var f=text.Split('\t');
   if(f.Length>=5&&f[0]=="SEL2"&&f[1]==nonce&&f[2]==phase&&f[4]=="OK")return Tuple.Create(nonce,text);
  }
  throw new InvalidOperationException("Bridge indisponible ou sélection non vérifiée.");
 }
 static NativeApplyPlanner.Hit[] CaptureFrames(IntPtr host,NativePlanner.Surface surface){
  var all=new System.Collections.Generic.List<NativeApplyPlanner.Hit>();
  foreach(var frame in surface.Frames){
   if(!frame.UniqueEdit||frame.Search==null)continue;
   using(var bmp=NativePlanner.Capture(host,frame.Bounds)){
    all.AddRange(Ocr.Recognize(bmp,frame.Bounds.Left,frame.Bounds.Top,frame.Bounds));
   }
  }
  return all.ToArray();
 }
 static string SourceDiag(NativeApplyPlanner.Observation ob,string name){
  NativeApplyPlanner.Hit hh;bool exact=NativeApplyPlanner.UniqueExactHitLoose(ob,name,out hh);var list=new System.Collections.Generic.List<string>();
  if(ob!=null&&ob.Hits!=null){int root=Int32.MaxValue,end=Int32.MaxValue;foreach(var h in ob.Hits)if(h!=null&&h.Bounds!=null&&h.Text=="Presets")root=Math.Min(root,h.Bounds.Top);
   foreach(var h in ob.Hits)if(h!=null&&h.Bounds!=null&&h.Bounds.Top>root&&(h.Text.StartsWith("Préconfigurations")||h.Text.StartsWith("Effets audio")||h.Text.StartsWith("Audio Effects")))end=Math.Min(end,h.Bounds.Top);
   foreach(var h in ob.Hits)if(h!=null&&h.Bounds!=null&&h.Bounds.Top>root&&h.Bounds.Top<end&&list.Count<5)list.Add(h.Text+"/"+h.Truncated);}
  return " L="+exact+" ["+String.Join("|",list)+"]";
 }
 static NativeApplyPlanner.Observation ObserveEffects(IntPtr host,int rev,string exact,string path,string[][] catalog){
  if(rev!=NativePlanner.focusRevision)throw new InvalidOperationException("Le focus a changé.");
  var surface=NativePlanner.Read(host,rev);
  if(!surface.Ok)throw new InvalidOperationException(surface.Reason);
  NativePlanner.Frame frame;
  NativeApplyPlanner.Hit[] hits=null;Bitmap bmp=null;
  try{
   var collected=new System.Collections.Generic.List<NativeApplyPlanner.Hit>();
   foreach(var f in surface.Frames){
    if(!f.UniqueEdit||f.Search==null)continue;
    using(var cap=NativePlanner.Capture(host,f.Bounds)){
     collected.AddRange(Ocr.Recognize(cap,f.Bounds.Left,f.Bounds.Top,f.Bounds));
    }
   }
   hits=collected.ToArray();
   if(!NativePlanner.BindEffectsFrame(surface,hits,path,exact,out frame))throw new InvalidOperationException("Panneau Effets non lié.");
   bmp=NativePlanner.Capture(host,frame.Bounds);
   hits=Ocr.Recognize(bmp,frame.Bounds.Left,frame.Bounds.Top,frame.Bounds);
   var obs=new NativeApplyPlanner.Observation();
   obs.AtMs=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();obs.Fresh=true;
   obs.EffectsPanelVisible=NativePlanner.RegionVisible(host,frame.Bounds);
   obs.EffectsPanelOccluded=!obs.EffectsPanelVisible;
   obs.SearchEditVerified=frame.UniqueEdit&&frame.Search!=null;
   obs.SearchEditText=frame.SearchText;
   obs.PanelBounds=frame.Bounds;
   obs.SearchBounds=frame.Search;obs.CatalogRows=catalog;obs.CatalogPath=path;
   obs.Hits=hits;
   NativeApplyPlanner.MarkPanelEvidence(obs,path);
   NativeApplyPlanner.Hit hit;
   if(NativeApplyPlanner.UniqueExactHitLoose(obs,exact,out hit)){
    hit.IconHash=Ocr.IconEvidence(bmp,frame.Bounds.Left,frame.Bounds.Top,hit,frame.Bounds);
    hit.NativeIcon=!String.IsNullOrEmpty(hit.IconHash);
    obs.IconHash=hit.IconHash;
   }
   if(!String.Equals(obs.SearchEditText,exact,StringComparison.Ordinal))obs.SearchEditVerified=false;
   return obs;
  }finally{if(bmp!=null)bmp.Dispose();}
 }
 static NativeApplyPlanner.TargetView ObserveTimeline(IntPtr host,int rev,NativeApplyPlanner.Proof proof,int pointerX,int pointerY){
  if(rev!=NativePlanner.focusRevision)throw new InvalidOperationException("Le focus a changé.");
  var surface=NativePlanner.Read(host,rev);
  if(!surface.Ok)throw new InvalidOperationException(surface.Reason);
  int cx,cy;
  if(!NativePlanner.Cursor(out cx,out cy)||Math.Abs(cx-pointerX)>3||Math.Abs(cy-pointerY)>3)return NativeApplyPlanner.CorroborateTimeline(proof,new NativeApplyPlanner.Hit[0],surface.Host,pointerX,pointerY,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
  var tip=NativePlanner.MatchingTooltip(host,proof,pointerX,pointerY);
    if(tip==null){
   if(GetForegroundWindow()==host&&!UserBusy()&&NativePlanner.HostReady(host)&&NativePlanner.Cursor(out cx,out cy)&&cx==pointerX&&cy==pointerY){
    SetCursorPos(pointerX+1,pointerY);Thread.Sleep(30);SetCursorPos(pointerX,pointerY);
   }
   for(int i=0;i<5&&tip==null;i++){Thread.Sleep(180);tip=NativePlanner.MatchingTooltip(host,proof,pointerX,pointerY);}
  }
  NativeApplyPlanner.TargetView result=null;int count=0;
  foreach(var frame in surface.Frames){
   if(frame.Bounds==null||!frame.Bounds.Contains(pointerX,pointerY))continue;
   using(var cap=NativePlanner.Capture(host,frame.Bounds)){
    var hits=Ocr.Recognize(cap,frame.Bounds.Left,frame.Bounds.Top,frame.Bounds);
    var trial=NativeApplyPlanner.CorroborateTooltip(proof,hits,frame.Bounds,pointerX,pointerY,tip,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
    if(trial.Unambiguous){count++;result=trial;}
    else if(result==null)result=trial;
   }
  }
  if(count==1&&result!=null)return result;
  if(result==null)return NativeApplyPlanner.CorroborateTimeline(proof,new NativeApplyPlanner.Hit[0],surface.Host,pointerX,pointerY,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
  result.Unambiguous=false;return result;
 }
 static string Preflight(IntPtr host,int rev,NativeApplyPlanner.Plan plan,NativeApplyPlanner.Proof proof,int pointerX,int pointerY,string exact,string path,string[][] catalog){
  if(rev!=NativePlanner.focusRevision||GetForegroundWindow()!=host||!NativePlanner.HostReady(host)||NativePlanner.ModalPresent(host))return "fenêtre";
  if(!NativePlanner.HostReady(host))return "projet";
  if(UserBusy())return "entrée utilisateur";
  var obs=ObserveEffects(host,rev,exact,path,catalog);
  NativeApplyPlanner.Hit hit;
  if(!NativeApplyPlanner.UniqueExactHit(obs,exact,out hit)||!hit.Bounds.Near(plan.Source,4))return "source";
  var target=ObserveTimeline(host,rev,proof,pointerX,pointerY);
  if(!target.Unambiguous||target.Bounds==null||!target.Bounds.Near(plan.Dest,3)||!target.Bounds.Contains(pointerX,pointerY))return "cible "+target.MatchCount+":"+target.TooltipVisible+":"+target.TrackVerified;
  return proof!=null&&proof.Lab?null:"preuve";
 }
 static bool DragOnce(IntPtr host,int rev,NativeApplyPlanner.Plan plan){
  bool down=false;
  try{
   if(UserBusy()||GetForegroundWindow()!=host||rev!=NativePlanner.focusRevision)return false;
   if(!NativePlanner.HostReady(host))return false;
   if(!SetCursorPos(plan.SourceX,plan.SourceY))return false;
   Thread.Sleep(30);
   int x,y;if(!NativePlanner.Cursor(out x,out y)||Math.Abs(x-plan.SourceX)>2||Math.Abs(y-plan.SourceY)>2)return false;
   if(UserBusy()||GetForegroundWindow()!=host)return false;
   if(!plan.Source.Contains(x,y))return false;
   mouse_event(LeftDown,0,0,0,UIntPtr.Zero);down=true;
   for(int i=1;i<=8;i++){
    if(UserKeys()||GetForegroundWindow()!=host||rev!=NativePlanner.focusRevision||!NativePlanner.HostReady(host)){
     CancelToSource(host,plan,ref down);return false;
    }
    int nx=plan.SourceX+(plan.DestX-plan.SourceX)*i/8;
    int ny=plan.SourceY+(plan.DestY-plan.SourceY)*i/8;
    SetCursorPos(nx,ny);mouse_event(Move,0,0,0,UIntPtr.Zero);Thread.Sleep(16);
    if(!NativePlanner.Cursor(out x,out y)||Math.Abs(x-nx)>3||Math.Abs(y-ny)>3){CancelToSource(host,plan,ref down);return false;}
   }
   if(!NativePlanner.Cursor(out x,out y)||!plan.Dest.Contains(x,y)||GetForegroundWindow()!=host){CancelToSource(host,plan,ref down);return false;}
   Release(ref down);
   return true;
  }catch(Exception){
   CancelToSource(host,plan,ref down);
   return false;
  }finally{Release(ref down);}
 }
 static void CancelToSource(IntPtr host,NativeApplyPlanner.Plan plan,ref bool down){
  if(!down)return;
  if(GetForegroundWindow()!=host||!NativePlanner.HostReady(host)||!NativePlanner.RegionVisible(host,plan.Source)){Release(ref down);return;}
  for(int i=0;i<3;i++){
   SetCursorPos(plan.SourceX,plan.SourceY);
   Thread.Sleep(20);
   int x,y;
   if(NativePlanner.Cursor(out x,out y)&&plan.Source.Contains(x,y)&&GetForegroundWindow()!=IntPtr.Zero){
    Release(ref down);return;
   }
  }
 }
 static void Release(ref bool down){
  if(!down)return;
  mouse_event(LeftUp,0,0,0,UIntPtr.Zero);down=false;
 }
 static bool UserBusy(){
  return (GetAsyncKeyState(0x01)&0x8000)!=0||(GetAsyncKeyState(0x02)&0x8000)!=0||UserKeys();
 }
 static bool UserKeys(){
  return (GetAsyncKeyState(0x10)&0x8000)!=0||(GetAsyncKeyState(0x11)&0x8000)!=0||(GetAsyncKeyState(0x12)&0x8000)!=0||(GetAsyncKeyState(0x1B)&0x8000)!=0;
 }
}








