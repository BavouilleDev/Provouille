using System;
using System.Globalization;

internal static class NativeApplyPlanner {
 internal const long TicksPerSecond=254016000000L;
 internal sealed class Rect {
  public int Left,Top,Right,Bottom;
  public int Width { get { return Right-Left; } }
  public int Height { get { return Bottom-Top; } }
  public bool Valid { get { return Right>Left&&Bottom>Top&&Width<=8000&&Height<=8000; } }
  public int MidX { get { return Left+Width/2; } }
  public int MidY { get { return Top+Height/2; } }
  public bool Contains(int x,int y){return x>=Left&&x<Right&&y>=Top&&y<Bottom;}
  public bool Near(Rect other,int slop){
   return other!=null&&Math.Abs(Left-other.Left)<=slop&&Math.Abs(Top-other.Top)<=slop&&Math.Abs(Right-other.Right)<=slop&&Math.Abs(Bottom-other.Bottom)<=slop;
  }
  public bool Inside(Rect outer){
   return outer!=null&&Left>=outer.Left&&Top>=outer.Top&&Right<=outer.Right&&Bottom<=outer.Bottom;
  }
  public bool SameRow(Rect other,int slop){
   return other!=null&&Math.Abs(MidY-other.MidY)<=slop&&Top<other.Bottom&&Bottom>other.Top;
  }
 }
 internal sealed class Hit {
  public string Text;
  public Rect Bounds;
  public bool Truncated;
  public bool NativeIcon;
  public string IconHash;
 }
 internal sealed class Observation {
  public long AtMs;
  public bool Fresh;
  public bool EffectsPanelVisible;
  public bool EffectsPanelOccluded;
  public bool SearchEditVerified;
  public string SearchEditText;
  public Rect PanelBounds;
  public Rect SearchBounds;
  public string[][] CatalogRows;
  public string CatalogPath;
  public Hit[] Hits;
  public bool ActiveTab;
  public bool PresetsRoot;
  public bool FolderPathVisible;
  public string IconHash;
 }
 internal sealed class TargetView {
  public string Route;
  public bool SequenceTabActive;
  public bool Unpinned;
  public bool Unambiguous;
  public bool NameOnly;
  public int MatchCount;
  public string SequenceName;
  public string ClipName;
  public string StartTicks;
  public string EndTicks;
  public string StartSeconds;
  public string EndSeconds;
  public int Track;
  public string ProjectGuid;
  public Rect Bounds;
  public bool TimelinePanelVisible;
  public bool TooltipVisible;
  public bool GeometryVerified;
  public bool TrackVerified;
  public bool StartEndVerified;
  public bool ClipNameVerified;
  public bool PointerOnClip;
  public long AtMs;
 }
 internal sealed class Proof {
  public string ProjectGuid;
  public string SequenceGuid;
  public string SequenceName;
  public string ClipName;
  public string StartTicks;
  public string EndTicks;
  public string StartSeconds;
  public string EndSeconds;
  public int Track;
  public string Timebase;
  public int Fps;
  public string Zero;
  public string Format;
  public bool Lab;
 }
 internal sealed class Request {
  public string CatalogId;
  public string CatalogName;
  public string CatalogPath;
  public string CatalogStamp;
  public string LiveStamp;
  public int CatalogGeneration;
  public int LiveGeneration;
  public string[][] CatalogRows;
  public Proof Selection;
  public Proof SelectionAgain;
  public Observation First;
  public Observation Second;
  public TargetView Target;
  public TargetView TargetAgain;
  public bool PointerRecorded;
  public int PointerX,PointerY;
  public bool BridgeAvailable;
  public bool HostVerified;
  public bool LabBound;
 }
 internal sealed class Plan {
  public bool Ok;
  public string Reason;
  public string Route;
  public Rect Source;
  public Rect Dest;
  public int SourceX,SourceY,DestX,DestY;
 }
 internal static Plan Fail(string reason){
  var p=new Plan();p.Ok=false;p.Reason=reason;return p;
 }
 internal static bool Exact(string a,string b){
  return a!=null&&b!=null&&String.Equals(a,b,StringComparison.Ordinal);
 }
 internal static bool BindCatalog(string[][] rows,string id,string name,string path){
  if(rows==null||String.IsNullOrEmpty(id)||String.IsNullOrEmpty(name)||path==null)return false;
  string[] found=null;int names=0;
  foreach(var row in rows){
   if(row==null||row.Length!=4||row[2]!="PREMIERE")return false;
   if(Exact(row[1],name))names++;
   if(Exact(row[0],id)){
    if(found!=null)return false;
    found=row;
   }
  }
  return found!=null&&Exact(found[1],name)&&Exact(found[3],path)&&names==1;
 }
 internal static string[] PathParts(string path){
  if(String.IsNullOrEmpty(path))return new string[0];
  return path.Split(new[]{" › "},StringSplitOptions.None);
 }
 static string OcrLabel(string text){
  if(String.IsNullOrEmpty(text))return "";var b=new System.Text.StringBuilder();
  foreach(char c in text.Normalize(System.Text.NormalizationForm.FormD).ToLowerInvariant())if(Char.IsLetterOrDigit(c))b.Append(c);
  return b.ToString();
 }
 static bool NearLabel(string a,string b){
  if(a==b)return true;int shortest=Math.Min(a.Length,b.Length);int max=shortest>=24?2:shortest>=12?1:0;
  if(max==0||Math.Abs(a.Length-b.Length)>max||a.Length>512||b.Length>512)return false;
  int[] prev=new int[b.Length+1],cur=new int[b.Length+1];for(int j=0;j<=b.Length;j++)prev[j]=j;
  for(int i=1;i<=a.Length;i++){cur[0]=i;for(int j=1;j<=b.Length;j++)cur[j]=Math.Min(Math.Min(prev[j]+1,cur[j-1]+1),prev[j-1]+(a[i-1]==b[j-1]?0:1));var temp=prev;prev=cur;cur=temp;}
  return prev[b.Length]<=max;
 }
 static bool UnderPath(Observation obs,Hit row){
  if(obs.PanelBounds==null||!row.Bounds.Inside(obs.PanelBounds)||obs.SearchBounds==null||row.Bounds.Top<=obs.SearchBounds.Bottom)return false;
  Hit prior=null;var parts=PathParts(obs.CatalogPath);if(parts.Length==0||parts[0]!="Presets")return false;
  foreach(string part in parts){Hit found=null;int n=0;foreach(var h in obs.Hits){if(h==null||h.Truncated||h.Bounds==null||!h.Bounds.Inside(obs.PanelBounds)||!Exact(h.Text,part)||h.Bounds.Top>=row.Bounds.Top)continue;if(prior!=null&&(h.Bounds.Top<=prior.Bounds.Bottom||h.Bounds.Left<=prior.Bounds.Left+3))continue;n++;found=h;}if(n!=1)return false;prior=found;}
  if(prior==null||row.Bounds.Left<=prior.Bounds.Left+3)return false;
  foreach(var h in obs.Hits){if(h==null||h.Truncated||h.Bounds==null||h.Bounds.Top<=prior.Bounds.Top||h.Bounds.Top>=row.Bounds.Top)continue;
   if(h.Bounds.Left<=prior.Bounds.Left+3)return false;}
  return true;
 }
 internal static bool UniqueExactHitLoose(Observation obs,string name,out Hit hit){
  hit=null;
  if(obs==null||obs.Hits==null||String.IsNullOrEmpty(name))return false;
  int n=0;
  foreach(var h in obs.Hits){
   if(h==null||h.Bounds==null||!h.Bounds.Valid)continue;
   if(obs.SearchBounds!=null&&h.Bounds.Inside(obs.SearchBounds))continue;
   if(h.Truncated){
    if(h.Text!=null&&(Exact(h.Text,name)||name.StartsWith(h.Text,StringComparison.Ordinal)||h.Text.StartsWith(name,StringComparison.Ordinal)))return false;
    continue;
   }
   if(!Exact(h.Text,name))continue;
   n++;hit=h;
  }
  if(n==1&&hit!=null&&!hit.Truncated)return true;
  if(n!=0||obs.CatalogRows==null||!obs.SearchEditVerified||!Exact(obs.SearchEditText,name)||!obs.ActiveTab||!obs.PresetsRoot||!obs.FolderPathVisible)return false;
  string want=OcrLabel(name);if(want.Length<12)return false;
  // Refuse the fallback unless a full filtered leaf and one unique catalogue label corroborate it.
  foreach(var h in obs.Hits){
   if(h==null||h.Truncated||h.Bounds==null||!h.Bounds.Valid||!UnderPath(obs,h))continue;
   string read=OcrLabel(h.Text);if(!NearLabel(want,read))continue;
   int matches=0;bool correct=false;
   foreach(var row in obs.CatalogRows){if(row==null||row.Length!=4||row[2]!="PREMIERE")return false;if(!NearLabel(OcrLabel(row[1]),read))continue;matches++;correct=Exact(row[1],name)&&Exact(row[3],obs.CatalogPath);}
   if(matches!=1||!correct)return false;
   n++;hit=h;
  }
  return n==1&&hit!=null;
 }
 internal static bool UniqueExactHit(Observation obs,string name,out Hit hit){
  return UniqueExactHitLoose(obs,name,out hit)&&hit.NativeIcon&&!String.IsNullOrEmpty(hit.IconHash);
 }
 internal static bool SameSelection(Proof a,Proof b){
  return a!=null&&b!=null
   &&Exact(a.ProjectGuid,b.ProjectGuid)&&Exact(a.SequenceGuid,b.SequenceGuid)
   &&Exact(a.SequenceName,b.SequenceName)&&Exact(a.ClipName,b.ClipName)
   &&Exact(a.StartTicks,b.StartTicks)&&Exact(a.EndTicks,b.EndTicks)
   &&Exact(a.StartSeconds,b.StartSeconds)&&Exact(a.EndSeconds,b.EndSeconds)
   &&Exact(a.Timebase,b.Timebase)&&Exact(a.Zero,b.Zero)&&Exact(a.Format,b.Format)
   &&a.Track==b.Track&&a.Fps==b.Fps&&a.Lab&&b.Lab;
 }
 internal static bool IdentityMatch(TargetView t,Proof p){
  return t!=null&&p!=null&&!t.NameOnly&&t.MatchCount==1&&t.Unambiguous
   &&Exact(t.ProjectGuid,p.ProjectGuid)&&Exact(t.SequenceName,p.SequenceName)
   &&Exact(t.ClipName,p.ClipName)&&Exact(t.StartTicks,p.StartTicks)&&Exact(t.EndTicks,p.EndTicks)
   &&Exact(t.StartSeconds,p.StartSeconds)&&Exact(t.EndSeconds,p.EndSeconds)
   &&t.Track==p.Track;
 }
 internal static bool FreshPair(Observation a,Observation b){
  return a!=null&&b!=null&&a.Fresh&&b.Fresh&&b.AtMs>=a.AtMs&&b.AtMs-a.AtMs<=4000&&a.AtMs>0;
 }
 internal static bool FreshTargets(TargetView a,TargetView b){
  return a!=null&&b!=null&&a.Bounds!=null&&b.Bounds!=null&&a.Bounds.Near(b.Bounds,3)&&b.AtMs>=a.AtMs&&b.AtMs-a.AtMs<=4000&&a.AtMs>0;
 }
 internal static Plan Build(Request req){
  if(req==null)return Fail("Planificateur : requête absente.");
  if(!req.LabBound||req.Selection==null||!req.Selection.Lab)return Fail("Diagnostic lecture seule : projet actif non lié à Provouille - Test jetable.prproj.");
  if(!req.BridgeAvailable)return Fail("Bridge indisponible. Lie Windows dans le panneau Searchouille.");
  if(!req.HostVerified)return Fail("Fenêtre Premiere non vérifiée.");
  if(req.CatalogGeneration!=req.LiveGeneration)return Fail("Catalogue Adobe obsolète. Rouvre Searchouille.");
  if(!Exact(req.CatalogStamp,req.LiveStamp)||String.IsNullOrEmpty(req.LiveStamp))return Fail("Instantané du catalogue Adobe périmé.");
  if(!BindCatalog(req.CatalogRows,req.CatalogId,req.CatalogName,req.CatalogPath))
   return Fail("Nom de preset Adobe ambigu, absent ou modifié.");
  if(!SameSelection(req.Selection,req.SelectionAgain))return Fail("La sélection Premiere a changé.");
  if(req.Selection.Fps<1||String.IsNullOrEmpty(req.Selection.Timebase))return Fail("Base temporelle non entière ou drop-frame non prise en charge.");
  if(!FreshPair(req.First,req.Second))return Fail("Deux observations OCR fraîches sont requises.");
  Hit a,b;
  if(!BindEffects(req.First,req.CatalogName,req.CatalogPath,out a)||!BindEffects(req.Second,req.CatalogName,req.CatalogPath,out b))
   return Fail("Résultat Effets non lié exactement. Onglet actif, racine Presets, chemin et icône requis.");
  if(!a.Bounds.Near(b.Bounds,4)||!a.Bounds.Inside(req.First.PanelBounds)||!b.Bounds.Inside(req.Second.PanelBounds))
   return Fail("Le résultat Effets a bougé ou est tronqué.");
  if(!Exact(req.First.IconHash,req.Second.IconHash)||!Exact(a.IconHash,b.IconHash))
   return Fail("Icône native non confirmée sur deux captures.");
  if(!req.PointerRecorded)return Fail("Place le pointeur sur le clip sélectionné, puis Alt+Espace.");
  if(!FreshTargets(req.Target,req.TargetAgain))return Fail("Cible périmée ou bornes timeline instables.");
  var target=BindTarget(req);
  if(target==null)return Fail("Cible non vérifiée. Géométrie de piste, intervalle et infobulle ou règle requis.");
  var plan=new Plan();
  plan.Ok=true;plan.Reason="OK";plan.Route=target.Route;
  plan.Source=a.Bounds;plan.Dest=target.Bounds;
  plan.SourceX=a.Bounds.MidX;plan.SourceY=a.Bounds.MidY;
  plan.DestX=target.Bounds.MidX;plan.DestY=target.Bounds.MidY;
  if(!plan.Source.Contains(plan.SourceX,plan.SourceY)||!plan.Dest.Contains(plan.DestX,plan.DestY))
   return Fail("Bornes source ou cible invalides.");
  return plan;
 }
 static bool BindEffects(Observation obs,string name,string path,out Hit hit){
  hit=null;
  if(obs==null||!obs.EffectsPanelVisible||obs.EffectsPanelOccluded||!obs.SearchEditVerified)return false;
  if(!obs.ActiveTab||!obs.PresetsRoot||!obs.FolderPathVisible)return false;
  if(obs.PanelBounds==null||!obs.PanelBounds.Valid)return false;
  if(!Exact(obs.SearchEditText,name))return false;
  if(!PathVisible(obs,path))return false;
  return UniqueExactHit(obs,name,out hit);
 }
 internal static bool PathVisible(Observation obs,string path){
  if(obs==null||obs.Hits==null)return false;
  if(!HasExact(obs.Hits,"Presets"))return false;
  foreach(var part in PathParts(path))if(!HasExact(obs.Hits,part))return false;
  return true;
 }
 static bool HasExact(Hit[] hits,string name){
  int n=0;
  foreach(var h in hits)if(h!=null&&!h.Truncated&&Exact(h.Text,name))n++;
  return n==1;
 }
 static TargetView BindTarget(Request req){
  var t=req.Target;var p=req.Selection;
  if(t==null||t.Bounds==null||!t.Bounds.Valid||t.NameOnly||t.MatchCount!=1||!t.Unambiguous)return null;
  if(!IdentityMatch(t,p))return null;
  if(!Exact(t.Route,"timeline"))return null;
  if(!t.TimelinePanelVisible||!t.GeometryVerified||!t.TrackVerified||!t.StartEndVerified||!t.ClipNameVerified)return null;
  if(!t.PointerOnClip||!t.Bounds.Contains(req.PointerX,req.PointerY))return null;
  if(req.TargetAgain==null||!req.TargetAgain.Unambiguous||!t.Bounds.Near(req.TargetAgain.Bounds,3))return null;
  return t;
 }
 internal static string Timecode(long ticks,long zero,long timebase,int fps){
  if(timebase<=0||fps<1)return null;
  long rel=ticks-zero;if(rel<0)return null;
  if(rel%timebase!=0)return null;
  long frames=rel/timebase;
  long ff=frames%fps,sec=frames/fps;
  long ss=sec%60,min=(sec/60)%60,hh=sec/3600;
  return hh.ToString("00",CultureInfo.InvariantCulture)+":"+min.ToString("00",CultureInfo.InvariantCulture)+":"+ss.ToString("00",CultureInfo.InvariantCulture)+":"+ff.ToString("00",CultureInfo.InvariantCulture);
 }
 internal static bool TooltipMatch(string text,Proof proof){
  if(String.IsNullOrEmpty(text)||proof==null||proof.Fps<1)return false;
  long start,end,zero,tb;
  if(!Int64.TryParse(proof.StartTicks,out start)||!Int64.TryParse(proof.EndTicks,out end)||!Int64.TryParse(proof.Zero,out zero)||!Int64.TryParse(proof.Timebase,out tb))return false;
  string debut=Timecode(start,zero,tb,proof.Fps);
  string fin=Timecode(end-tb,zero,tb,proof.Fps);
  string duree=Timecode(end-start,0,tb,proof.Fps);
  if(debut==null||fin==null||duree==null)return false;
  string p="^"+System.Text.RegularExpressions.Regex.Escape(proof.ClipName)+@"\s+(?:Début|Debut|Start)\s*:\s*"+debut+@"\s+(?:Fin|End)\s*:\s*"+fin+@"\s+(?:Durée|Duree|Duration)\s*:\s*"+duree+@"\s*$";
  return System.Text.RegularExpressions.Regex.IsMatch(text,p,System.Text.RegularExpressions.RegexOptions.CultureInvariant);
 }
 internal static TargetView CorroborateTooltip(Proof proof,Hit[] hits,Rect timeline,int pointerX,int pointerY,string tip,long atMs){
  var t=new TargetView{Route="timeline",AtMs=atMs,MatchCount=0,NameOnly=true};
  if(proof==null||!proof.Lab||hits==null||timeline==null||!timeline.Valid||!timeline.Contains(pointerX,pointerY)||!TooltipMatch(tip,proof))return t;
  int wanted=proof.Track+1,n=0;Hit track=null;int nearestOther=Int32.MaxValue;
  foreach(var h in hits){
   if(h==null||h.Truncated||h.Bounds==null||!h.Bounds.Inside(timeline)||h.Bounds.Right>pointerX-8||h.Text==null)continue;
   string v=h.Text.Trim();if(!System.Text.RegularExpressions.Regex.IsMatch(v,@"^[VA]\d{1,3}$"))continue;
   int d=Math.Abs(h.Bounds.MidY-pointerY);
   if(v=="V"+wanted.ToString(CultureInfo.InvariantCulture)){n++;track=h;}else nearestOther=Math.Min(nearestOther,d);
  }
  t.TooltipVisible=true;t.ClipNameVerified=true;t.StartEndVerified=true;t.TimelinePanelVisible=true;
  if(n!=1||track==null)return t;
  int distance=Math.Abs(track.Bounds.MidY-pointerY);if(distance>24||distance+5>=nearestOther)return t;
  t.TrackVerified=true;t.GeometryVerified=true;t.PointerOnClip=true;t.MatchCount=1;t.NameOnly=false;t.Unambiguous=true;
  t.ProjectGuid=proof.ProjectGuid;t.SequenceName=proof.SequenceName;t.ClipName=proof.ClipName;t.Track=proof.Track;
  t.StartTicks=proof.StartTicks;t.EndTicks=proof.EndTicks;t.StartSeconds=proof.StartSeconds;t.EndSeconds=proof.EndSeconds;
  t.Bounds=new Rect{Left=pointerX-2,Top=pointerY-2,Right=pointerX+3,Bottom=pointerY+3};
  if(!t.Bounds.Inside(timeline))t.Unambiguous=false;return t;
 }
 internal static TargetView CorroborateTimeline(Proof proof,Hit[] hits,Rect timeline,int pointerX,int pointerY,long atMs){
  var t=new TargetView();
  t.Route="timeline";t.MatchCount=0;t.Unambiguous=false;t.NameOnly=true;t.AtMs=atMs;
  if(proof==null||hits==null||timeline==null||!timeline.Valid||proof.Fps<1)return t;
  t.TimelinePanelVisible=true;t.ProjectGuid=proof.ProjectGuid;t.SequenceName=proof.SequenceName;
  int names=0;Hit clip=null,track=null,tooltip=null;
  string n=(proof.Track+1).ToString(CultureInfo.InvariantCulture);
  foreach(var h in hits){
   if(h==null||h.Truncated||h.Bounds==null||!h.Bounds.Valid||!h.Bounds.Inside(timeline)||String.IsNullOrEmpty(h.Text))continue;
   if(Exact(h.Text,proof.ClipName)){names++;clip=h;}
   if(Exact(h.Text,"V"+n)||Exact(h.Text,"Vidéo "+n)||Exact(h.Text,"Video "+n)){
    if(track!=null)return t;
    track=h;
   }
   if(TooltipMatch(h.Text,proof))tooltip=h;
  }
  t.ClipNameVerified=names==1;t.MatchCount=names;
  t.TrackVerified=track!=null&&clip!=null&&clip.Bounds.SameRow(track.Bounds,6);
  t.TooltipVisible=tooltip!=null;
  bool ruler=RulerInterval(proof,hits,timeline,clip);
  t.StartEndVerified=t.TooltipVisible||ruler;
  t.GeometryVerified=clip!=null&&clip.Bounds.Contains(pointerX,pointerY)&&t.TrackVerified;
  t.PointerOnClip=t.GeometryVerified&&timeline.Contains(pointerX,pointerY);
  t.NameOnly=!(names==1&&t.TrackVerified&&t.StartEndVerified&&t.GeometryVerified);
  t.Unambiguous=names==1&&t.TrackVerified&&t.StartEndVerified&&t.GeometryVerified;
  if(clip!=null){t.Bounds=clip.Bounds;t.ClipName=proof.ClipName;t.Track=proof.Track;t.StartTicks=proof.StartTicks;t.EndTicks=proof.EndTicks;t.StartSeconds=proof.StartSeconds;t.EndSeconds=proof.EndSeconds;}
  return t;
 }
 static bool RulerInterval(Proof proof,Hit[] hits,Rect timeline,Hit clip){
  if(clip==null||proof==null)return false;
  long start,end,zero,tb;
  if(!Int64.TryParse(proof.StartTicks,out start)||!Int64.TryParse(proof.EndTicks,out end)||!Int64.TryParse(proof.Zero,out zero)||!Int64.TryParse(proof.Timebase,out tb))return false;
  string a=Timecode(start,zero,tb,proof.Fps),b=Timecode(end,zero,tb,proof.Fps);
  if(a==null||b==null)return false;
  Hit left=null,right=null;
  foreach(var h in hits){
   if(h==null||h.Truncated||h.Bounds==null||!h.Bounds.Inside(timeline))continue;
   if(Exact(h.Text,a)&&h.Bounds.Bottom<=clip.Bounds.Top+4)left=h;
   if(Exact(h.Text,b)&&h.Bounds.Bottom<=clip.Bounds.Top+4)right=h;
  }
  if(left==null||right==null)return false;
  return Math.Abs(clip.Bounds.Left-left.Bounds.MidX)<=8&&Math.Abs(clip.Bounds.Right-right.Bounds.MidX)<=8;
 }
 internal static void MarkPanelEvidence(Observation obs,string path){
  if(obs==null)return;
  obs.ActiveTab=HasTab(obs.Hits)||HasEffectsContents(obs.Hits);
  obs.PresetsRoot=HasExact(obs.Hits,"Presets");
  obs.FolderPathVisible=PathVisible(obs,path);
 }
 static bool HasEffectsContents(Hit[] hits){
  if(hits==null||!HasExact(hits,"Presets"))return false;
  int count=0;
  foreach(string label in new[]{"Effets audio","Effets vidéo","Transitions audio","Transitions vidéo","Audio Effects","Video Effects","Audio Transitions","Video Transitions"})if(HasExact(hits,label))count++;
  return count>=2;
 }
 static bool HasTab(Hit[] hits){
  if(hits==null)return false;
  int n=0;
  foreach(var h in hits)if(h!=null&&!h.Truncated&&(Exact(h.Text,"Effets")||Exact(h.Text,"Effects")))n++;
  return n==1;
 }
}




