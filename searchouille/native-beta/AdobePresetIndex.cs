using System;
using System.IO;
using System.Linq;
using System.Xml;
using System.Collections.Generic;
using System.Globalization;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;

internal static class AdobePresetIndex {
 const long MaxFile=32L*1024*1024;
 internal const string Kind="PREMIERE";
 internal static string Profile(string documents,string user) {
  string root=Path.Combine(documents,"Adobe","Premiere Pro","25.0");
  if(String.IsNullOrWhiteSpace(user)||user.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
   throw new InvalidDataException("Profile");
  var dirs=Directory.GetDirectories(root,"Profile-*",SearchOption.TopDirectoryOnly);
  if(dirs.Length!=1||!String.Equals(Path.GetFileName(dirs[0]),"Profile-"+user,StringComparison.OrdinalIgnoreCase))
   throw new InvalidDataException("Profile");
  string file=Path.Combine(dirs[0],"Effect Presets and Custom Items.prfpset");
  for(string p=file;p!=null;p=Path.GetDirectoryName(p))
   if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new IOException("Redirected preset path");
  return file;
 }
 internal static string Stamp(string path) {
  var f=new FileInfo(path);
  if(!f.Exists||f.Length<=0||f.Length>MaxFile)throw new IOException("Preset file unavailable");
  return f.CreationTimeUtc.Ticks+":"+f.LastWriteTimeUtc.Ticks+":"+f.Length;
 }
 internal static string[][] ReadFile(string path,string stamp) {
  string[][] rows;
  using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)) rows=Read(input);
  if(Stamp(path)!=stamp)throw new IOException("Preset file changed");
  return rows;
 }
 internal static string[][] Read(Stream stream) {
  var settings=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=MaxFile};
  var xml=new XmlDocument{XmlResolver=null};
  using(var input=XmlReader.Create(stream,settings))xml.Load(input);
  var root=xml.DocumentElement;
  if(root==null||root.Name!="PremiereData")throw new InvalidDataException("Format");
  var nodes=new Dictionary<string,XmlElement>(StringComparer.Ordinal);
  foreach(XmlElement el in root.SelectNodes("Tree[@ObjectID]|BinTreeItem|TreeItem|FilterPresetItem")) {
   string id=el.GetAttribute("ObjectID");int parsed;
   if(!Int32.TryParse(id,NumberStyles.None,CultureInfo.InvariantCulture,out parsed)||parsed<0||nodes.ContainsKey(id))throw new InvalidDataException("Identity");
   nodes.Add(id,el);
  }
  var tree=root.SelectNodes("Tree[@ObjectRef]");
  if(tree.Count!=1)throw new InvalidDataException("Root");
  string top=Ref(nodes[Ref(tree[0])].SelectSingleNode("RootBin"));
  var seen=new HashSet<string>(StringComparer.Ordinal);
  var rows=new List<string[]>();
  Visit(top,new List<string>(),true,nodes,seen,rows);
  if(rows.Count!=root.SelectNodes("TreeItem").Count)throw new InvalidDataException("Orphan preset");
  return rows.ToArray();
 }
 static string Ref(XmlNode el){
  var value=el==null?null:el.Attributes["ObjectRef"];
  if(value==null)throw new InvalidDataException("Missing reference");
  return value.Value;
 }
 static void Visit(string id,List<string> parents,bool top,Dictionary<string,XmlElement> nodes,HashSet<string> seen,List<string[]> rows) {
  if(parents.Count>64||seen.Count>12000||!seen.Add(id)||!nodes.ContainsKey(id))throw new InvalidDataException("Preset graph");
  var node=nodes[id];
  string name=top?null:node.SelectSingleNode("TreeItemBase/Name")==null?null:node.SelectSingleNode("TreeItemBase/Name").InnerText;
  if(!top&&(String.IsNullOrWhiteSpace(name)||name.Length>512||name.Any(Char.IsControl)))throw new InvalidDataException("Label");
  if(node.Name=="BinTreeItem"){
   if(!top)parents.Add(name);
   foreach(XmlNode child in node.SelectNodes("Items/Item"))Visit(Ref(child),parents,false,nodes,seen,rows);
   if(!top)parents.RemoveAt(parents.Count-1);
  } else if(!top&&node.Name=="TreeItem"){
   var target=nodes[Ref(node.SelectSingleNode("TreeItemBase/Data"))];
   if(target.Name!="FilterPresetItem"||target.SelectSingleNode("FilterPresets/FilterPreset[@ObjectRef]")==null)
    throw new InvalidDataException("Unsupported preset");
   rows.Add(new[]{"native:"+id,name,Kind,String.Join(" › ",parents)});
  }else throw new InvalidDataException("Unexpected node");
 }
 internal static string LiveStamp(){
  return Stamp(Profile(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),Environment.UserName));
 }
 internal static string[] BindExact(string[][] rows,string id,string name,string path) {
  if(rows==null||String.IsNullOrEmpty(id)||String.IsNullOrEmpty(name)||path==null)throw new InvalidDataException("Catalog bind");
  string[] found=null;int names=0;
  foreach(var row in rows){
   if(row==null||row.Length!=4||row[2]!=Kind)throw new InvalidDataException("Catalog row");
   if(String.Equals(row[1],name,StringComparison.Ordinal))names++;
   if(String.Equals(row[0],id,StringComparison.Ordinal)){
    if(found!=null)throw new InvalidDataException("Duplicate id");
    found=row;
   }
  }
  if(found==null)throw new InvalidDataException("Missing preset");
  if(!String.Equals(found[1],name,StringComparison.Ordinal)||!String.Equals(found[3],path,StringComparison.Ordinal))
   throw new InvalidDataException("Stale preset identity");
  if(names!=1)throw new InvalidDataException("Ambiguous preset name");
  return found;
 }
}

partial class Palette {
 string[][] adobeRows=new string[0][];
 string adobeStamp;
 int adobeGeneration;
 bool adobeReading;
 DateTime adobeNext;
 static bool QualifiedPremiere(IntPtr w) {
  int id;GetWindowThreadProcessId(w,out id);
  try{
   using(var host=Process.GetProcessById(id))
   using(var self=Process.GetCurrentProcess()){
    if(host.SessionId!=self.SessionId)return false;
    string expected=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Adobe","Adobe Premiere Pro 2025","Adobe Premiere Pro.exe");
    return String.Equals(Path.GetFullPath(host.MainModule.FileName),expected,StringComparison.OrdinalIgnoreCase)
       && FileVersionInfo.GetVersionInfo(expected).FileMajorPart==25;
   }
  }catch{return false;}
 }
 void ResetAdobe(){adobeGeneration++;adobeRows=new string[0][];adobeStamp=null;adobeNext=DateTime.MinValue;}
 async void SyncAdobe(){
  if(!Visible||adobeReading||DateTime.UtcNow<adobeNext)return;
  adobeReading=true;
  int generation=adobeGeneration;
  var before=adobeStamp;
  var window=owner;
  try {
   var next=await Task.Run(()=>{
    if(!QualifiedPremiere(window))throw new InvalidOperationException("Adobe window not verified");
    var f=AdobePresetIndex.Profile(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),Environment.UserName);
    var mark=AdobePresetIndex.Stamp(f);
    return mark==before?null:Tuple.Create(mark,AdobePresetIndex.ReadFile(f,mark));
   });
   if(generation!=adobeGeneration||!Visible||next==null)return;
   adobeStamp=next.Item1; adobeRows=next.Item2; Filter(true);
   status.Text=adobeRows.Length+" presets Adobe";
  }catch {
   if(generation==adobeGeneration&&Visible){
    adobeStamp=null;
    if(adobeRows.Length>0){adobeRows=new string[0][];Filter(true);}
    status.Text="Catalogue Adobe momentanément indisponible.";
   }
  }finally{adobeReading=false;if(generation==adobeGeneration)adobeNext=DateTime.UtcNow.AddSeconds(1);}
 }
}