using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Globalization;
using System.Collections.Generic;
using System.Threading.Tasks;
partial class Palette:Form {
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr w);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w,out int id);
 [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterHotKey(IntPtr w,int id,uint mods,uint vk);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr w,int id);
 [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT openPt);
 delegate void EventProc(IntPtr hook,uint ev,IntPtr win,int obj,int child,uint thread,uint time);
 [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint a,uint b,IntPtr mod,EventProc callback,uint pid,uint thread,uint flags);
 [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
 struct POINT { public int X,Y; }
 readonly string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Provouille","Bridge");
 readonly TextBox query=new TextBox();readonly ListBox list=new ListBox();
 readonly Label status=new Label();readonly Timer timer=new Timer();
 IntPtr owner,hook; EventProc callback; bool active; string epoch;
 string[][] rows=new string[0][];int last=-1;
 bool pointerRecorded,nativeBusy;int pointerX,pointerY;string pointerProjectKey;
 static bool Premiere(IntPtr w){
  int id;GetWindowThreadProcessId(w,out id);
  try{using(var p=Process.GetProcessById(id))return p.ProcessName.Equals("Adobe Premiere Pro",StringComparison.OrdinalIgnoreCase);}catch{return false;}
 }
 void Sync(){
  bool eligible=Premiere(GetForegroundWindow());
  if(eligible==active)return;
  NativePlanner.NoteFocus();
  if(eligible){
   active=RegisterHotKey(Handle,1,0x4001,32);
   int code=active?0:Marshal.GetLastWin32Error();
   if(last!=code){last=code;try{File.WriteAllText(Path.Combine(dir,"shortcut-status.txt"),"RegisterHotKey Alt+Space: "+(active?"OK":"Win32 "+code));}catch(IOException){}catch(UnauthorizedAccessException){}}
  }else if(UnregisterHotKey(Handle,1))active=false;
 }
 static string Fold(string s){return new string(s.ToLowerInvariant().Normalize(NormalizationForm.FormD).Where(c=>CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark).ToArray());}

 class Flag{public long N;public bool On;}
 Dictionary<string,Flag> own=new Dictionary<string,Flag>(), merged=new Dictionary<string,Flag>();
 string previousPanel=null;
 string OwnPath{get{return Path.Combine(dir,"stars-native.tsv");}}
 static Dictionary<string,Flag> Parse(string text){
  var d=new Dictionary<string,Flag>();
  foreach(var line in text.Split('\n')){
   var f=line.TrimEnd('\r').Split('\t');long n;
   if(f.Length==3&&long.TryParse(f[0],out n)&&n>=0&&n<1000000000000000L&&(f[1]=="0"||f[1]=="1"))
    d[Uri.UnescapeDataString(f[2])]=new Flag{N=n,On=f[1]=="1"};
  }
  return d;
 }
 static string FavoriteKey(string[] row){return row[2]==AdobePresetIndex.Kind?"native-preset:"+Uri.EscapeDataString(row[3])+"/"+Uri.EscapeDataString(row[1]):row[0];}
 bool Starred(string id){return merged.ContainsKey(id)&&merged[id].On;}
 void Reload(bool force){
  try{
   var path=Path.Combine(dir,"stars-panel.tsv");
   var text=File.Exists(path)?File.ReadAllText(path):"";
   if(!force&&text==previousPanel)return;
   if(text.Length>0&&!text.EndsWith("\n"))return;
   if(force&&File.Exists(OwnPath))own=Parse(File.ReadAllText(OwnPath));
   merged=Parse(text);previousPanel=text;
   foreach(var kv in own)if(!merged.ContainsKey(kv.Key)||kv.Value.N>=merged[kv.Key].N)merged[kv.Key]=kv.Value;
   Filter(true);
  }catch(Exception){status.Text="Favoris indisponibles";}
 }
 void Toggle(string id){
  Reload(false);
  var next=new Dictionary<string,Flag>(own);
  next[id]=new Flag{N=Math.Max(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),merged.ContainsKey(id)?merged[id].N+1:0),On=!Starred(id)};
  var temp=OwnPath+".tmp";
  try{
   File.WriteAllLines(temp,next.Select(k=>k.Value.N+"\t"+(k.Value.On?"1":"0")+"\t"+Uri.EscapeDataString(k.Key)),new UTF8Encoding(false));
   if(File.Exists(OwnPath))File.Replace(temp,OwnPath,null);else File.Move(temp,OwnPath);
   own=next;Reload(true);
  }catch(Exception){status.Text="Favori non enregistré";}
 }
 static bool Near(string a,string b){
  if(a.Length<5||Math.Abs(a.Length-b.Length)>1)return false;
  int i=0,j=0,errors=0;
  while(i<a.Length&&j<b.Length){
   if(a[i]==b[j]){i++;j++;continue;}
   if(++errors>1)return false;
   if(a.Length>=b.Length)i++;
   if(b.Length>=a.Length)j++;
  }
  return errors+a.Length-i+b.Length-j<=1;
 }
 static int Score(string[] r,string term){
  string name=Fold(r[1]),aliases=Fold(r[3]);int score=r[2]==AdobePresetIndex.Kind?5:r[2]=="preset"?3:0;
  foreach(var t in term.Split((char[])null,StringSplitOptions.RemoveEmptyEntries)){
   if(name==t)score+=100;else if(name.StartsWith(t))score+=65;else if(name.Contains(t))score+=40;
   else if(aliases.Contains(t))score+=22;
   else if((name+" "+aliases).Split(' ').Any(w=>Near(t,w)))score+=8;else return -1;
  }return score;
 }
 void Filter(bool keep=false){
  var before=keep?list.SelectedItem as Entry:null;

  string term=Fold(query.Text.Trim());
  list.BeginUpdate();list.Items.Clear();
  foreach(var row in rows.Where(r=>r[2]!="preset"||!adobeRows.Any(a=>Fold(a[1])==Fold(r[1]))).Concat(adobeRows).Select(r=>new{R=r,S=Score(r,term)}).Where(x=>x.S>=0).OrderByDescending(x=>Starred(FavoriteKey(x.R))).ThenByDescending(x=>x.S).ThenBy(x=>x.R[1]).Take(50).Select(x=>x.R))
    list.Items.Add(new Entry{Row=row});
  if(list.Items.Count>0)list.SelectedIndex=0;
  if(before!=null&&before.Row[2]==AdobePresetIndex.Kind)list.SelectedIndex=-1;
  if(before!=null)foreach(Entry e in list.Items)if(e.Row.SequenceEqual(before.Row)){list.SelectedItem=e;break;}
  list.EndUpdate();
 }
 class Entry{public string[] Row;public override string ToString(){if(Row[2]==AdobePresetIndex.Kind)return Row[1]+"   ·   Adobe   ·   "+Row[3];return Row[1]+"   ·   "+Row[2];}}
 void Open(IntPtr front){
  NativePlanner.NoteFocus();
  pointerRecorded=NativePlanner.Cursor(out pointerX,out pointerY);pointerProjectKey=NativePlanner.TitleProjectKey(NativePlanner.WindowTitle(front));
  ResetAdobe();owner=front;rows=new string[0][];query.Clear();
  try{
   var f=new FileInfo(Path.Combine(dir,"catalog.tsv"));if(!f.Exists||f.Length>4000000)throw new InvalidDataException();
   string[] lines=File.ReadAllLines(f.FullName);var header=lines[0].Split('\t');
   if(header.Length!=3||header[0]!="PV1")throw new InvalidDataException();
   epoch=header[1];rows=lines.Skip(1).Select(l=>l.Split('\t')).Where(r=>r.Length==4).Select(r=>r.Select(Uri.UnescapeDataString).ToArray()).ToArray();
   status.Text="↑ ↓   Choisir      Entrée   Appliquer      Échap   Fermer";
  }catch(Exception){status.Text="Lier Windows dans le panneau Searchouille.";}
  Reload(true);Filter();var a=Screen.FromHandle(front).WorkingArea;Location=new Point(a.Left+(a.Width-Width)/2,a.Top+a.Height/3);
  Show();Activate();query.Focus();Sync();SyncAdobe();
 }
 void Dismiss(){ResetAdobe();Hide();if(Premiere(owner))SetForegroundWindow(owner);Sync();}
 void HideForNative(){Hide();if(Premiere(owner))SetForegroundWindow(owner);Sync();}
 void Apply(){
  var item=list.SelectedItem as Entry;if(item==null||!Premiere(owner)){Dismiss();return;}
  if(item.Row[2]==AdobePresetIndex.Kind){VerifyNative();return;}
  string tmp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".tmp");
  try{
   File.WriteAllText(tmp,"PV1\t"+epoch+"\t"+DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()+"\t"+Uri.EscapeDataString(item.Row[0]),new UTF8Encoding(false));
   File.Move(tmp,Path.Combine(dir,"apply.req"));Dismiss();
  }catch(Exception){status.Text="Bridge indisponible ou requête en cours.";try{File.Delete(tmp);}catch(IOException){}}
 }
 void VerifyNative(){
  var item=list.SelectedItem as Entry;if(item==null||!Premiere(owner)){Dismiss();return;}
  if(item.Row[2]!=AdobePresetIndex.Kind){Apply();return;}
  if(nativeBusy)return;
  nativeBusy=true;
  var row=item.Row;var catalog=adobeRows;var stamp=adobeStamp;var generation=adobeGeneration;var host=owner;
  var recorded=pointerRecorded;var px=pointerX;var py=pointerY;var gen=epoch;
  try{
   if(pointerProjectKey==null||pointerProjectKey!=NativePlanner.TitleProjectKey(NativePlanner.WindowTitle(host))){status.Text="Projet actif non vérifiable.";return;}
   if(catalog==null||catalog.Length==0||String.IsNullOrEmpty(stamp)){status.Text="Catalogue Adobe momentanément indisponible.";return;}
   if(String.IsNullOrEmpty(gen)||!File.Exists(Path.Combine(dir,"catalog.tsv"))){status.Text="Bridge indisponible. Lie Windows dans le panneau Searchouille.";return;}
   AdobePresetIndex.BindExact(catalog,row[0],row[1],row[3]);
   status.Text="Vérification native…";
   HideForNative();
   var outcome=NativeApply.Run(host,dir,gen,row,catalog,stamp,generation,()=>adobeGeneration,recorded,px,py,pointerProjectKey);
   if(outcome.GestureSent){Dismiss();return;}
   Show();Activate();
   status.Text=outcome.Message;
  }catch(Exception){
   if(!Visible){Show();Activate();}
   status.Text="Application native interrompue. Aucun résultat n'est confirmé.";
  }finally{nativeBusy=false;}
 }
 protected override bool ProcessCmdKey(ref Message msg, Keys key){
  if(key==Keys.Escape){Dismiss();return true;}
  if(key==Keys.Enter){VerifyNative();return true;}
  if(key==Keys.Down||key==Keys.Up){if(list.Items.Count>0)list.SelectedIndex=Math.Max(0,Math.Min(list.Items.Count-1,list.SelectedIndex+(key==Keys.Down?1:-1)));return true;}
  return base.ProcessCmdKey(ref msg,key);
 }
 protected override void WndProc(ref Message m){
  if(m.Msg==0x312){var w=GetForegroundWindow();if(Premiere(w))Open(w);return;}base.WndProc(ref m);
 }
 Palette(){
  Directory.CreateDirectory(dir);File.WriteAllText(Path.Combine(dir,"provouille-bridge.marker"),"Provouille Searchouille Bridge v1");
  Text="Searchouille";FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;MinimizeBox=false;StartPosition=FormStartPosition.Manual;
  Font=new Font("Segoe UI",11);BackColor=Color.FromArgb(25,26,31);ForeColor=Color.White;ClientSize=new Size(500,336);Padding=new Padding(12);
  query.Dock=DockStyle.Top;query.AccessibleName="Rechercher un effet ou un preset";list.Dock=DockStyle.Fill;list.IntegralHeight=false;status.Dock=DockStyle.Bottom;status.Height=36;status.Font=new Font("Segoe UI",9);
  foreach(Control c in new Control[]{list,query,status}){c.BackColor=Color.FromArgb(35,36,43);c.ForeColor=Color.White;Controls.Add(c);}
  query.TextChanged+=(s,e)=>Filter();
  list.DrawMode=DrawMode.OwnerDrawFixed;list.ItemHeight=29;
  list.DrawItem+=(s,e)=>{
   if(e.Index<0)return;
   e.DrawBackground();var item=(Entry)list.Items[e.Index];bool on=Starred(FavoriteKey(item.Row));
   TextRenderer.DrawText(e.Graphics,on?"★":"☆",Font,new Rectangle(0,e.Bounds.Y,32,e.Bounds.Height),on?Color.Gold:e.ForeColor,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
   TextRenderer.DrawText(e.Graphics,item.ToString(),Font,new Rectangle(32,e.Bounds.Y,e.Bounds.Width-32,e.Bounds.Height),e.ForeColor,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
  };
  list.MouseClick+=(s,e)=>{
   int i=list.IndexFromPoint(e.Location);
   if(e.Button==MouseButtons.Left&&i>=0&&e.X<32&&e.Clicks==1)Toggle(FavoriteKey(((Entry)list.Items[i]).Row));
  };
  list.MouseDoubleClick+=(s,e)=>{if(e.Button==MouseButtons.Left&&e.X>=32&&list.IndexFromPoint(e.Location)>=0)VerifyNative();};
  FormClosing+=(s,e)=>{if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Dismiss();}};
  var handle=Handle;callback=(a,b,c,d,e,f,g)=>Sync();hook=SetWinEventHook(3,3,IntPtr.Zero,callback,0,0,0);
  timer.Interval=125;timer.Tick+=(s,e)=>{Sync();if(Visible){Reload(false);SyncAdobe();}};timer.Start();Sync();
  Application.ApplicationExit+=(s,e)=>{timer.Stop();if(active)UnregisterHotKey(handle,1);if(hook!=IntPtr.Zero)UnhookWinEvent(hook);};
 }
 [STAThread]static void Main(){bool first;using(var mutex=new System.Threading.Mutex(true,"Local\\Searchouille014",out first)){if(!first)return;Application.EnableVisualStyles();var p=new Palette();Application.Run();GC.KeepAlive(p);}}
}



