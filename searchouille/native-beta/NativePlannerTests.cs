using System;
using System.Linq;

static class NativePlannerTests {
 static int fails;
 static void Assert(bool yes,string message){
  if(yes)Console.WriteLine("PASS "+message);
  else{fails++;Console.WriteLine("FAIL "+message);}
 }
 static string Ack(){
  return "SEL2\t"+new string('1',32)+"\tA\t110\tOK\t11111111-1234-4321-1234-123456789abc\t22222222-1234-4321-1234-123456789abc\tSeq A\tClip A\t0\t254016000000\t0\t1\t0\t4233600000\t60\t0\tfps60\t1";
 }
 static NativeApplyPlanner.Hit H(string text,int l,int t,int r,int b){
  return new NativeApplyPlanner.Hit{Text=text,Bounds=new NativeApplyPlanner.Rect{Left=l,Top=t,Right=r,Bottom=b}};
 }
 static void Main(){
  var proof=NativePlanner.ParseProof(Ack());
  Assert(proof.ClipName=="Clip A"&&proof.SequenceName=="Seq A"&&proof.Track==0&&proof.Fps==60&&proof.Lab,"bounded proof fields");

  bool bad=false;
  try{NativePlanner.ParseProof(Ack().Replace("Clip A","C:\\proj"));}catch(Exception){bad=true;}
  Assert(bad,"path-like clip name rejected");

  bad=false;
  try{NativePlanner.ParseProof("SEL2\tshort");}catch(Exception){bad=true;}
  Assert(bad,"short ack rejected");

  Assert(NativePlanner.ProjectTitle("Adobe Premiere Pro 2025 - C:\\Users\\ExampleUser\\Provouille - Test jetable.prproj"),"lab title accepted");
  Assert(!NativePlanner.ProjectTitle("Adobe Premiere Pro - OtherProject.prproj"),"OtherProject title rejected");

  Assert(NativePlanner.TitleProjectKey(@"Adobe Premiere Pro 2025 - C:\Utilisateurs\Test\Un projet.prproj *")=="37e7c7fde99e0309534f5c0fd871adf8e14cc760690eec3274471a8dd8d68922","same normalized hash as UXP Node fixture");
  Assert(NativePlanner.TitleProjectKey(@"Adobe Premiere Pro 2025 - D:\Other\Un projet.prproj")!=NativePlanner.TitleProjectKey(@"Adobe Premiere Pro 2025 - C:\Users\Test\Un projet.prproj"),"different path rejects same project filename");
  Assert(NativePlanner.TitleProjectKey(@"Adobe Premiere Pro 2025 - C:\Users\Test\..\Un projet.prproj")==null,"reject path traversal");
  var timeline=new NativeApplyPlanner.Rect{Left=400,Top=500,Right=900,Bottom=800};
  var hits=new[]{
   H("Clip A",500,600,700,640),
   H("V1",450,600,490,640),
   H("Clip A Debut : 00:00:00:00 Fin : 00:00:00:59 Duree : 00:00:01:00",510,560,860,584)
  };
  var view=NativeApplyPlanner.CorroborateTimeline(proof,hits,timeline,560,620,100);
  Assert(view.Unambiguous&&view.PointerOnClip&&view.TrackVerified&&view.StartEndVerified,"timeline corroboration");

  var miss=NativeApplyPlanner.CorroborateTimeline(proof,hits,timeline,10,10,100);
  Assert(!miss.PointerOnClip&&!miss.Unambiguous,"pointer off clip rejected");

  var names=NativeApplyPlanner.CorroborateTimeline(proof,new[]{
   H("Clip A",500,600,700,640),H("Clip A",710,600,860,640)
  },timeline,560,620,100);
  Assert(names.MatchCount==2&&!names.Unambiguous,"duplicate visible clip names rejected");

  var misaligned=NativeApplyPlanner.CorroborateTimeline(proof,new[]{
   H("Clip A",500,600,700,640),H("V1",450,700,490,740),
   H("Clip A Debut : 00:00:00:00 Fin : 00:00:00:59 Duree : 00:00:01:00",510,560,860,584)
  },timeline,560,620,100);
  Assert(!misaligned.TrackVerified&&!misaligned.Unambiguous,"misaligned track rejected");

  var timing=NativeApplyPlanner.CorroborateTimeline(proof,new[]{
   H("Clip A",500,600,700,640),H("V1",450,600,490,640),
   H("Clip A Debut : 00:00:03:00 Fin : 00:00:03:59 Duree : 00:00:01:00",510,560,860,584)
  },timeline,560,620,100);
  Assert(!timing.StartEndVerified&&!timing.Unambiguous,"wrong timing rejected");

  var tip="Clip A Début : 00:00:00:00 Fin : 00:00:00:59 Durée : 00:00:01:00";
  var trackHits=new[]{H("V1",430,610,450,624),H("V2",430,570,450,584),H("A1",430,650,450,664)};
  Assert(NativeApplyPlanner.CorroborateTooltip(proof,trackHits,timeline,560,606,tip,100).Unambiguous,"tooltip and nearest track target");
  Assert(!NativeApplyPlanner.CorroborateTooltip(proof,trackHits,timeline,560,606,tip.Replace("Clip A","Clip B"),100).Unambiguous,"wrong tooltip clip rejected");
  Assert(!NativeApplyPlanner.CorroborateTooltip(proof,trackHits,timeline,560,606,tip.Replace("00:00:00:59","00:00:01:00"),100).Unambiguous,"wrong tooltip interval rejected");
  Assert(!NativeApplyPlanner.CorroborateTooltip(proof,trackHits,timeline,560,579,tip,100).Unambiguous,"wrong track rejected despite matching tooltip");
  Assert(!NativeApplyPlanner.CorroborateTooltip(proof,trackHits,timeline,560,597,tip,100).Unambiguous,"ambiguous track boundary rejected");
  Assert(!NativeApplyPlanner.CorroborateTooltip(proof,trackHits,timeline,445,606,tip,100).Unambiguous,"track header rejected");
  var longName="Flou gaussien transition & low expo";var path="Presets";var catalog=new[]{new[]{"native:1",longName,"PREMIERE",path},new[]{"native:2","Flou gaussien transition","PREMIERE",path}};
  var readRow=H("Flou gaussien transition low expo",150,100,360,114);var obs=new NativeApplyPlanner.Observation{SearchEditVerified=true,SearchEditText=longName,ActiveTab=true,PresetsRoot=true,FolderPathVisible=true,CatalogRows=catalog,CatalogPath=path,PanelBounds=new NativeApplyPlanner.Rect{Left=100,Top=0,Right=600,Bottom=420},SearchBounds=new NativeApplyPlanner.Rect{Left=110,Top=20,Right=320,Bottom=40},Hits=new[]{H("Presets",130,75,170,87),readRow,H("Effets vidéo",130,125,190,139)}};
  NativeApplyPlanner.Hit located;
  Assert(NativeApplyPlanner.UniqueExactHitLoose(obs,longName,out located)&&located==readRow,"unique visible filtered OCR punctuation omission");
    readRow.Text="Aou gaussien transition low expo";
  Assert(NativeApplyPlanner.UniqueExactHitLoose(obs,longName,out located)&&located==readRow,"long label OCR ligature loss accepted with unique catalogue and folder");
  obs.CatalogRows=new[]{catalog[0],new[]{"native:4","Aou gaussien transition low expo","PREMIERE",path}};
  Assert(!NativeApplyPlanner.UniqueExactHitLoose(obs,longName,out located),"two close long catalogue labels refused");
  readRow.Text="Flou gaussien transition low expo";
  obs.CatalogRows=new[]{catalog[0],new[]{"native:3","Flou gaussien transition low expo","PREMIERE",path}};
  Assert(!NativeApplyPlanner.UniqueExactHitLoose(obs,longName,out located),"normalized homonyms rejected");
  obs.CatalogRows=catalog;obs.Hits=new[]{H("Presets",130,75,170,87),H("Effets vidéo",130,90,190,95),readRow};
  Assert(!NativeApplyPlanner.UniqueExactHitLoose(obs,longName,out located),"result outside preset folder rejected");
  obs.Hits=new[]{H("Presets",130,75,170,87),readRow};obs.SearchEditText="other";
  Assert(!NativeApplyPlanner.UniqueExactHitLoose(obs,longName,out located),"unverified filter rejects approximate OCR");
  string[] folder=new[]{"Premiere|DroverLord - Frame Window","OS_ViewContainer|OS_ViewContainer"};
  string[] again=new[]{"Premiere|DroverLord - Frame Window","OS_ViewContainer|OS_ViewContainer"};
  Assert(again.SequenceEqual(folder),"stable frame folder path");

  int rev=NativePlanner.focusRevision;
  NativePlanner.NoteFocus();
  Assert(rev!=NativePlanner.focusRevision,"focus revision changes");
  int now=NativePlanner.focusRevision;
  Assert(now==NativePlanner.focusRevision,"rev==focusRevision holds until focus change");

  if(fails>0){Console.WriteLine(fails+" failed");Environment.Exit(1);}
  Console.WriteLine("all native planner tests passed");
 }
}




