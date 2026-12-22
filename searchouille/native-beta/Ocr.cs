using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

internal static class Ocr {
 static Type W(string n){return Type.GetType(n+", Windows, ContentType=WindowsRuntime",true);}
 static object Call(Type t,object o,string n,params object[] args){
  return t.GetMethods().Where(m=>m.Name==n&&m.GetParameters().Length==args.Length&&m.IsStatic==(o==null)).Single().Invoke(o,args);
 }
 static object Prop(Type t,object o,string n){var p=t.GetProperty(n);if(p!=null)return p.GetValue(o,null);var f=t.GetField(n);if(f!=null)return f.GetValue(o);throw new InvalidOperationException("OCR property unavailable: "+t.FullName+"."+n+" actual="+(o==null?"null":o.GetType().FullName));}
 static List<object> Items(object list,string vectorName){
  var items=new List<object>();
  var en=list as IEnumerable;
  if(en!=null&&!(list is string)){
   foreach(var x in en)items.Add(x);
   if(items.Count>0||list!=null)return items;
  }
  if(list!=null){
   foreach(var iface in list.GetType().GetInterfaces()){
    var size=iface.GetProperty("Size");var get=iface.GetMethod("GetAt");
    if(size==null||get==null)continue;
    int n=Convert.ToInt32(size.GetValue(list,null));
    for(uint i=0;i<(uint)n;i++)items.Add(get.Invoke(list,new object[]{i}));
    return items;
   }
  }
  throw new InvalidOperationException("OCR list");
 }
 internal static NativeApplyPlanner.Hit[] Recognize(Bitmap bmp,int originX,int originY,NativeApplyPlanner.Rect clip){
  int scale=Math.Max(bmp.Width,bmp.Height)<=1900?2:1;
  if(scale==1)return RecognizeRaw(bmp,originX,originY,clip,1);
  using(var enlarged=new Bitmap(bmp.Width*2,bmp.Height*2,PixelFormat.Format32bppArgb)){
   using(var g=Graphics.FromImage(enlarged)){
    g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
    g.DrawImage(bmp,0,0,enlarged.Width,enlarged.Height);
   }
   return RecognizeRaw(enlarged,originX,originY,clip,scale);
  }
 }
 static NativeApplyPlanner.Hit[] RecognizeRaw(Bitmap bmp,int originX,int originY,NativeApplyPlanner.Rect clip,int scale){
  if(bmp==null||bmp.Width<=0||bmp.Height<=0)throw new InvalidOperationException("OCR bitmap");
  var ocr=W("Windows.Media.Ocr.OcrEngine");
  var eng=Call(ocr,null,"TryCreateFromUserProfileLanguages");
  if(eng==null)throw new InvalidOperationException("No OCR engine");
  var l=bmp.LockBits(new Rectangle(0,0,bmp.Width,bmp.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
  byte[] raw;
  try{
   int tight=bmp.Width*4;raw=new byte[bmp.Height*tight];
   for(int y=0;y<bmp.Height;y++)Marshal.Copy(new IntPtr(l.Scan0.ToInt64()+y*l.Stride),raw,y*tight,tight);
  }finally{bmp.UnlockBits(l);}
  var wr=Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
  var ext=wr.GetType("System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions",true);
  var buf=Call(ext,null,"AsBuffer",raw);
  var bt=W("Windows.Graphics.Imaging.SoftwareBitmap");
  var sb=Call(bt,null,"CreateCopyFromBuffer",buf,Enum.Parse(W("Windows.Graphics.Imaging.BitmapPixelFormat"),"Bgra8"),bmp.Width,bmp.Height,Enum.Parse(W("Windows.Graphics.Imaging.BitmapAlphaMode"),"Ignore"));
  try{
   var op=Call(ocr,eng,"RecognizeAsync",sb);
   var resultType=W("Windows.Media.Ocr.OcrResult");
   var m=wr.GetType("System.WindowsRuntimeSystemExtensions",true).GetMethods().Single(x=>x.Name=="AsTask"&&x.IsGenericMethodDefinition&&x.GetParameters().Length==1&&x.GetGenericArguments().Length==1&&x.GetParameters()[0].ParameterType.Name.StartsWith("IAsyncOperation"));
   var task=(Task)m.MakeGenericMethod(resultType).Invoke(null,new[]{op});
   task.Wait();
   var res=task.GetType().GetProperty("Result").GetValue(task,null);
   return Hits(resultType,res,originX,originY,bmp.Width,bmp.Height,clip,scale);
  }finally{((IDisposable)sb).Dispose();}
 }
 static NativeApplyPlanner.Hit[] Hits(Type resultType,object res,int originX,int originY,int width,int height,NativeApplyPlanner.Rect clip,int scale){
  var hits=new List<NativeApplyPlanner.Hit>();
  var lines=Items(Prop(resultType,res,"Lines"),"Windows.Foundation.Collections.IVectorView`1");
  var lineType=W("Windows.Media.Ocr.OcrLine");
  var wordType=W("Windows.Media.Ocr.OcrWord");
  
  foreach(var line in lines){
   string text=(string)Prop(lineType,line,"Text");
   var words=Items(Prop(lineType,line,"Words"),"Windows.Foundation.Collections.IVectorView`1");
   if(words.Count<=0||String.IsNullOrEmpty(text))continue;
   var wordBoxes=new List<Tuple<string,double,double,double,double>>();
   foreach(var word in words){
    var box=Prop(wordType,word,"BoundingRect");var rectType=box.GetType();
    double x=Convert.ToDouble(Prop(rectType,box,"X")),y=Convert.ToDouble(Prop(rectType,box,"Y"));
    double bw=Convert.ToDouble(Prop(rectType,box,"Width")),bh=Convert.ToDouble(Prop(rectType,box,"Height"));
    wordBoxes.Add(Tuple.Create((string)Prop(wordType,word,"Text"),x,y,x+bw,y+bh));
   }
   var segment=new List<Tuple<string,double,double,double,double>>();
   foreach(var word in wordBoxes.OrderBy(w=>w.Item2)){
    if(segment.Count>0){var prev=segment[segment.Count-1];double gap=word.Item2-prev.Item4;
     if(gap>Math.Max(12*scale,1.25*Math.Max(prev.Item5-prev.Item3,word.Item5-word.Item3))){AddSegment(hits,segment,originX,originY,width,height,clip,scale);segment.Clear();}
    }
    segment.Add(word);
   }
   AddSegment(hits,segment,originX,originY,width,height,clip,scale);
  }
  return hits.ToArray();
 }
 static void AddSegment(List<NativeApplyPlanner.Hit> hits,List<Tuple<string,double,double,double,double>> words,int originX,int originY,int width,int height,NativeApplyPlanner.Rect clip,int scale){
  if(words.Count==0)return;
  double left=words.Min(w=>w.Item2),top=words.Min(w=>w.Item3),right=words.Max(w=>w.Item4),bottom=words.Max(w=>w.Item5);
  var hit=new NativeApplyPlanner.Hit();hit.Text=String.Join(" ",words.Select(w=>w.Item1));
  hit.Bounds=new NativeApplyPlanner.Rect{Left=originX+(int)Math.Floor(left/scale),Top=originY+(int)Math.Floor(top/scale),Right=originX+(int)Math.Ceiling(right/scale),Bottom=originY+(int)Math.Ceiling(bottom/scale)};
  hit.Truncated=left<=scale||top<=scale||right>=width-scale||bottom>=height-scale||(clip!=null&&(!hit.Bounds.Inside(clip)||hit.Bounds.Left<=clip.Left+1||hit.Bounds.Right>=clip.Right-1));
  if(hit.Bounds.Valid)hits.Add(hit);
 }
 internal static string IconEvidence(Bitmap bmp,int originX,int originY,NativeApplyPlanner.Hit hit,NativeApplyPlanner.Rect panel){
  if(bmp==null||hit==null||hit.Bounds==null||!hit.Bounds.Valid||panel==null)return null;
  int x1=Math.Max(panel.Left,hit.Bounds.Left-28),x2=Math.Max(x1+1,hit.Bounds.Left-2);
  int y1=Math.Max(panel.Top,hit.Bounds.Top),y2=Math.Min(panel.Bottom,hit.Bounds.Bottom);
  if(x2-x1<6||y2-y1<6)return null;
  int min=255,max=0,seen=0,hash=17;
  for(int y=y1;y<y2;y++)for(int x=x1;x<x2;x++){
   int bx=x-originX,by=y-originY;
   if(bx<0||by<0||bx>=bmp.Width||by>=bmp.Height)continue;
   var c=bmp.GetPixel(bx,by);int v=(c.R*3+c.G*5+c.B*7)&255;
   if(v<min)min=v;if(v>max)max=v;seen++;
   hash=unchecked(hash*31+c.R);hash=unchecked(hash*31+c.G);hash=unchecked(hash*31+c.B);
  }
  if(seen<24||max-min<24)return null;
  return seen.ToString()+"|"+hash.ToString();
 }
}

