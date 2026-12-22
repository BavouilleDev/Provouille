using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;

internal static class NativePlanner {
 internal static int focusRevision;
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w,out RECT r);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr w);
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr w);
 [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr w);
 [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
 [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr w,uint flags);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w,out int id);
 [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr w,StringBuilder s,int n);
 internal struct RECT { public int Left,Top,Right,Bottom; }
 internal struct POINT { public int X,Y; }
 internal sealed class Frame {
  public NativeApplyPlanner.Rect Bounds;
  public NativeApplyPlanner.Rect Search;
  public string SearchText;
  public bool UniqueEdit;
 }
 internal sealed class Surface {
  public bool Ok;
  public string Reason;
  public NativeApplyPlanner.Rect Host;
  public NativeApplyPlanner.Rect Effects;
  public NativeApplyPlanner.Rect Search;
  public NativeApplyPlanner.Rect Timeline;
  public string SearchText;
  public Frame[] Frames;
  public int Rev;
 }
 internal static void NoteFocus(){focusRevision++;}
 internal static string WindowTitle(IntPtr host){
  var sb=new StringBuilder(512);
  if(host==IntPtr.Zero||GetWindowText(host,sb,sb.Capacity)<=0)return "";
  return sb.ToString();
 }
 internal static string ExpectedProjectKey;
 internal static string ProjectPathKey(string raw){
  if(String.IsNullOrEmpty(raw)||raw.Length>512)return null;
  try{
   string n=raw;
   if(System.Text.RegularExpressions.Regex.IsMatch(n,@"^file:///[A-Za-z]:/",System.Text.RegularExpressions.RegexOptions.IgnoreCase))n=Uri.UnescapeDataString(n.Substring(8));
   n=n.Replace('/','\\');if(n.StartsWith(@"\\?\",StringComparison.Ordinal))n=n.Substring(4);
   if(System.Text.RegularExpressions.Regex.IsMatch(n,@"^\\[A-Za-z]:\\"))n=n.Substring(1);
   n=System.Text.RegularExpressions.Regex.Replace(n,@"^([A-Za-z]:)\\Utilisateurs\\","$1\\Users\\",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
   if(!System.Text.RegularExpressions.Regex.IsMatch(n,"^[A-Za-z]:\\\\[^<>:\"|?*\\x00-\\x1f]+\\.prproj$",System.Text.RegularExpressions.RegexOptions.IgnoreCase))return null;
   foreach(string part in n.Substring(3).Split('\\'))if(part.Length==0||part=="."||part==".."||part.EndsWith(".")||part.EndsWith(" "))return null;
   n=n.Normalize(NormalizationForm.FormC).ToLowerInvariant();
   using(var hash=System.Security.Cryptography.SHA256.Create())return BitConverter.ToString(hash.ComputeHash(Encoding.Unicode.GetBytes(n))).Replace("-","").ToLowerInvariant();
  }catch{return null;}
 }
 internal static string TitleProjectKey(string title){
  if(String.IsNullOrEmpty(title))return null;
  var m=System.Text.RegularExpressions.Regex.Match(title,@"^Adobe Premiere Pro(?: \d{4})? - (.+?\.prproj)(?:\s*\*)?$",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
  return m.Success?ProjectPathKey(m.Groups[1].Value):null;
 }
 internal static bool ProjectTitle(string title){return TitleProjectKey(title)!=null;}
 internal static NativeApplyPlanner.Proof ParseProof(string ack){
  if(String.IsNullOrEmpty(ack)||ack.Length>1600)throw new InvalidOperationException("Preuve absente.");
  var f=ack.Split('\t');
  if(f.Length!=19||f[0]!="SEL2"||f[4]!="OK")throw new InvalidOperationException("Preuve incomplète.");
  var p=new NativeApplyPlanner.Proof();
  p.ProjectGuid=BoundGuid(f[5]);p.SequenceGuid=BoundGuid(f[6]);
  p.SequenceName=BoundName(f[7]);p.ClipName=BoundName(f[8]);
  p.StartTicks=BoundTicks(f[9]);p.EndTicks=BoundTicks(f[10]);
  p.StartSeconds=BoundSeconds(f[11]);p.EndSeconds=BoundSeconds(f[12]);
  int track;if(!Int32.TryParse(f[13],out track)||track<0||track>256)throw new InvalidOperationException("Piste");
  p.Timebase=BoundTicks(f[14]);
  int fps;if(!Int32.TryParse(f[15],out fps)||fps<1||fps>120)throw new InvalidOperationException("FPS");
  p.Zero=BoundTicks(f[16]);p.Format=BoundName(f[17]);
  if(f[18]!="1")throw new InvalidOperationException("LAB");
  if(p.StartTicks==p.EndTicks)throw new InvalidOperationException("Durée");
  if(p.Format.IndexOf("drop",StringComparison.OrdinalIgnoreCase)>=0)throw new InvalidOperationException("Drop-frame");
  p.Track=track;p.Fps=fps;p.Lab=true;return p;
 }
 static string BoundGuid(string v){
  if(String.IsNullOrEmpty(v)||v.Length>38)throw new InvalidOperationException("GUID");
  Guid g;if(!Guid.TryParse(v,out g)||g==Guid.Empty)throw new InvalidOperationException("GUID");
  return v;
 }
 static string BoundName(string v){
  if(String.IsNullOrEmpty(v)||v.Length>256||v!=v.Trim()||v.IndexOfAny(new[]{'\t','\n','\r','\\','/'})>=0)throw new InvalidOperationException("Nom");
  foreach(char c in v)if(Char.IsControl(c))throw new InvalidOperationException("Nom");
  return v;
 }
 static string BoundTicks(string v){
  if(String.IsNullOrEmpty(v)||v.Length>20)throw new InvalidOperationException("Ticks");
  foreach(char c in v)if(c<'0'||c>'9')throw new InvalidOperationException("Ticks");
  return v;
 }
 static string BoundSeconds(string v){
  double n;if(String.IsNullOrEmpty(v)||v.Length>32||!Double.TryParse(v,System.Globalization.NumberStyles.AllowDecimalPoint,System.Globalization.CultureInfo.InvariantCulture,out n)||n<0||n>=1e9)
   throw new InvalidOperationException("Secondes");
  return v;
 }
 internal static bool HostReady(IntPtr host){
  if(host==IntPtr.Zero||!IsWindowVisible(host)||IsIconic(host)||!IsWindowEnabled(host))return false;
  RECT r;if(!GetWindowRect(host,out r)||r.Right-r.Left<200||r.Bottom-r.Top<200)return false;
  return ExpectedProjectKey!=null&&String.Equals(TitleProjectKey(WindowTitle(host)),ExpectedProjectKey,StringComparison.Ordinal);
 }
 internal static bool RegionVisible(IntPtr host,NativeApplyPlanner.Rect region){
  if(!HostReady(host)||region==null||!region.Valid)return false;
  int[] xs=new[]{region.Left+2,region.MidX,region.Right-3};
  int[] ys=new[]{region.Top+2,region.MidY,region.Bottom-3};
  int pid;GetWindowThreadProcessId(host,out pid);
  foreach(int x in xs)foreach(int y in ys){
   var p=new POINT{X=x,Y=y};var hit=WindowFromPoint(p);if(hit==IntPtr.Zero)return false;
   var root=GetAncestor(hit,2);int other;GetWindowThreadProcessId(root==IntPtr.Zero?hit:root,out other);
   if(other!=pid)return false;
  }
  return true;
 }
 internal static bool ModalPresent(IntPtr host){return host==IntPtr.Zero||!IsWindowEnabled(host);}
 internal static Bitmap Capture(IntPtr host,NativeApplyPlanner.Rect region){
  if(!RegionVisible(host,region))throw new InvalidOperationException("Région masquée ou fenêtre non visible.");
  var bmp=new Bitmap(region.Width,region.Height,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
  using(var g=Graphics.FromImage(bmp))g.CopyFromScreen(region.Left,region.Top,0,0,new Size(region.Width,region.Height));
  return bmp;
 }
 internal static Surface Read(IntPtr host,int rev){
  var s=new Surface();s.Rev=rev;s.Ok=false;
  if(rev==focusRevision){
   try{
    if(!HostReady(host)){s.Reason="Diagnostic lecture seule : fenêtre ou projet labo non vérifié.";return s;}
    if(ModalPresent(host)){s.Reason="Une boîte de dialogue Premiere est ouverte.";return s;}
    var root=AutomationElement.FromHandle(host);
    if(root==null){s.Reason="UI Automation indisponible.";return s;}
    RECT hr;GetWindowRect(host,out hr);
    s.Host=FromWin(hr);
    var frames=new List<AutomationElement>();
    Walk(root,frames,0,new int[]{0});
    var list=new List<Frame>();
    foreach(var el in frames){
     var bounds=FromAuto(el);if(bounds==null||!bounds.Valid||!RegionVisible(host,bounds))continue;
     var frame=new Frame();frame.Bounds=bounds;
     AutomationElement search=null;int edits=0;FindEdits(el,ref search,ref edits,0);
     frame.UniqueEdit=edits==1;
     if(frame.UniqueEdit){frame.Search=FromAuto(search);frame.SearchText=ReadValue(search);}
     list.Add(frame);
    }
    s.Frames=list.ToArray();
    if(s.Frames.Length==0){s.Reason="Aucun cadre DroverLord visible.";return s;}
    string[] folder=Folder(root);
    string[] again=Folder(root);
    if(!again.SequenceEqual(folder)){s.Reason="Arborescence UI instable.";return s;}
    s.Ok=true;s.Reason="OK";return s;
   }catch(Exception){s.Reason="Lecture UI Automation impossible.";return s;}
  }
  s.Reason="Le focus a changé.";return s;
 }
 internal static bool BindEffectsFrame(Surface surface,NativeApplyPlanner.Hit[] hits,string path,string exact,out Frame frame,bool requirePath=true){
  frame=null;
  if(surface==null||surface.Frames==null||hits==null)return false;
  int n=0;
  foreach(var f in surface.Frames){
   if(f==null||!f.UniqueEdit||f.Search==null||!f.Search.Inside(f.Bounds))continue;
   var local=Inside(hits,f.Bounds);
   var obs=new NativeApplyPlanner.Observation();obs.Hits=local;
   NativeApplyPlanner.MarkPanelEvidence(obs,path);
   if(!obs.ActiveTab||!obs.PresetsRoot||(requirePath&&!obs.FolderPathVisible))continue;
   if(!String.Equals(f.SearchText,exact,StringComparison.Ordinal)&&!String.IsNullOrEmpty(exact)){
    // search text is verified separately after SetSearch
   }
   n++;frame=f;
  }
  return n==1&&frame!=null;
 }
 internal static string EffectsDiagnostic(Surface surface,NativeApplyPlanner.Hit[] hits,string path){
  var parts=new List<string>();foreach(var f in surface.Frames){var obs=new NativeApplyPlanner.Observation(){Hits=Inside(hits,f.Bounds)};NativeApplyPlanner.MarkPanelEvidence(obs,path);
   parts.Add((f.UniqueEdit&&f.Search!=null?"E":"-")+(obs.ActiveTab?"T":"-")+(obs.PresetsRoot?"R":"-")+(obs.FolderPathVisible?"P":"-"));}
  return String.Join(" ",parts);
 }
 internal static bool BindTimelineFrame(Surface surface,NativeApplyPlanner.Hit[] hits,NativeApplyPlanner.Proof proof,out Frame frame){
  frame=null;
  if(surface==null||surface.Frames==null||hits==null||proof==null)return false;
  int n=0;
  foreach(var f in surface.Frames){
   if(f==null||f.Bounds==null)continue;
   var local=Inside(hits,f.Bounds);
   bool seq=false,clip=false;
   foreach(var h in local){
    if(h==null||h.Truncated)continue;
    if(String.Equals(h.Text,proof.SequenceName,StringComparison.Ordinal))seq=true;
    if(String.Equals(h.Text,proof.ClipName,StringComparison.Ordinal))clip=true;
   }
   if(!seq||!clip)continue;
   n++;frame=f;
  }
  return n==1&&frame!=null;
 }
 internal static NativeApplyPlanner.Hit[] Inside(NativeApplyPlanner.Hit[] hits,NativeApplyPlanner.Rect bounds){
  var list=new List<NativeApplyPlanner.Hit>();
  if(hits==null||bounds==null)return list.ToArray();
  foreach(var h in hits)if(h!=null&&h.Bounds!=null&&h.Bounds.Inside(bounds))list.Add(h);
  return list.ToArray();
 }
 internal static string MatchingTooltip(IntPtr host,NativeApplyPlanner.Proof proof,int px,int py){
  if(!HostReady(host))return null;
  try{
   var root=AutomationElement.FromHandle(host);
   var tips=root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ToolTip));
   string found=null;int n=0;
   foreach(AutomationElement el in tips){
    var b=FromAuto(el);if(b==null||!b.Valid||b.Top<py-35||b.Top>py+90||b.Left>px+35||b.Right<px-35)continue;
    string name=SafeName(el);if(!NativeApplyPlanner.TooltipMatch(name,proof))continue;
    found=name;n++;
   }
   return n==1?found:null;
  }catch(Exception){return null;}
 }
 internal static bool SetSearch(IntPtr host,int rev,NativeApplyPlanner.Rect frameBounds,string exact){
  if(rev!=focusRevision||String.IsNullOrEmpty(exact)||exact.Length>256||frameBounds==null)return false;
  if(!HostReady(host))return false;
  var surface=Read(host,rev);if(!surface.Ok)return false;
  try{
   var root=AutomationElement.FromHandle(host);
   var frames=new List<AutomationElement>();Walk(root,frames,0,new int[]{0});
   AutomationElement target=null;int n=0;
   foreach(var el in frames){
    var b=FromAuto(el);if(b==null||!b.Near(frameBounds,3))continue;
    AutomationElement search=null;int edits=0;FindEdits(el,ref search,ref edits,0);
    if(edits!=1)continue;
    n++;target=search;
   }
   if(n!=1||target==null)return false;
   if(String.Equals(ReadValue(target),exact,StringComparison.Ordinal))return true;
   object pattern;
   if(!target.TryGetCurrentPattern(ValuePattern.Pattern,out pattern))return false;
   ((ValuePattern)pattern).SetValue(exact);
   return String.Equals(ReadValue(target),exact,StringComparison.Ordinal);
  }catch(Exception){return false;}
 }
 static void Walk(AutomationElement el,List<AutomationElement> frames,int depth,int[] seen){
  if(el==null||depth>14||seen[0]>4000)return;
  seen[0]++;
  string name=SafeName(el),cls=SafeClass(el);
  bool frame=cls.IndexOf("DroverLord",StringComparison.OrdinalIgnoreCase)>=0&&(name.IndexOf("Frame",StringComparison.OrdinalIgnoreCase)>=0||cls.IndexOf("Frame",StringComparison.OrdinalIgnoreCase)>=0);
  if(frame)frames.Add(el);
  AutomationElement child=null;
  try{child=TreeWalker.ControlViewWalker.GetFirstChild(el);}catch(Exception){return;}
  while(child!=null){
   Walk(child,frames,depth+1,seen);
   try{child=TreeWalker.ControlViewWalker.GetNextSibling(child);}catch(Exception){break;}
  }
 }
 static void FindEdits(AutomationElement el,ref AutomationElement found,ref int n,int depth){
  if(el==null||depth>10||n>1)return;
  try{
   if(el.Current.ControlType==ControlType.Edit){n++;found=el;}
  }catch(Exception){return;}
  AutomationElement child=null;
  try{child=TreeWalker.ControlViewWalker.GetFirstChild(el);}catch(Exception){return;}
  while(child!=null){
   FindEdits(child,ref found,ref n,depth+1);
   try{child=TreeWalker.ControlViewWalker.GetNextSibling(child);}catch(Exception){break;}
  }
 }
 static string[] Folder(AutomationElement el){
  var names=new List<string>();
  var cur=el;
  for(int i=0;i<12&&cur!=null;i++){
   names.Add(SafeName(cur)+"|"+SafeClass(cur));
   try{cur=TreeWalker.ControlViewWalker.GetParent(cur);}catch(Exception){break;}
  }
  names.Reverse();
  return names.ToArray();
 }
 static string ReadValue(AutomationElement el){
  try{
   object pattern;
   if(el.TryGetCurrentPattern(ValuePattern.Pattern,out pattern))return ((ValuePattern)pattern).Current.Value??"";
  }catch(Exception){}
  return SafeName(el);
 }
 static NativeApplyPlanner.Rect FromAuto(AutomationElement el){
  try{
   var r=el.Current.BoundingRectangle;
   if(r.IsEmpty||r.Width<8||r.Height<8)return null;
   return new NativeApplyPlanner.Rect{Left=(int)Math.Floor(r.Left),Top=(int)Math.Floor(r.Top),Right=(int)Math.Ceiling(r.Right),Bottom=(int)Math.Ceiling(r.Bottom)};
  }catch(Exception){return null;}
 }
 static NativeApplyPlanner.Rect FromWin(RECT r){
  return new NativeApplyPlanner.Rect{Left=r.Left,Top=r.Top,Right=r.Right,Bottom=r.Bottom};
 }
 static string SafeName(AutomationElement el){try{return el.Current.Name??"";}catch(Exception){return "";}}
 static string SafeClass(AutomationElement el){try{return el.Current.ClassName??"";}catch(Exception){return "";}}
 internal static bool Cursor(out int x,out int y){
  POINT p;if(!GetCursorPos(out p)){x=0;y=0;return false;}x=p.X;y=p.Y;return true;
 }
}



