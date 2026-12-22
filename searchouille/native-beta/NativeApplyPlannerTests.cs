using System;

static class NativeApplyPlannerTests {
 static int fails;
 static void Assert(bool yes,string message){
  if(yes)Console.WriteLine("PASS "+message);
  else{fails++;Console.WriteLine("FAIL "+message);}
 }
 static NativeApplyPlanner.Rect R(int l,int t,int r,int b){
  return new NativeApplyPlanner.Rect{Left=l,Top=t,Right=r,Bottom=b};
 }
 static NativeApplyPlanner.Hit H(string text,int l,int t,int r,int b,bool icon,bool trunc){
  return new NativeApplyPlanner.Hit{Text=text,Bounds=R(l,t,r,b),NativeIcon=icon,Truncated=trunc,IconHash=icon?"icon-1":null};
 }
 static NativeApplyPlanner.Proof Proof(){
  return new NativeApplyPlanner.Proof{
   ProjectGuid="11111111-1234-4321-1234-123456789abc",
   SequenceGuid="22222222-1234-4321-1234-123456789abc",
   SequenceName="Seq A",ClipName="Clip A",
   StartTicks="0",EndTicks="254016000000",StartSeconds="0",EndSeconds="1",Track=0,
   Timebase="4233600000",Fps=60,Zero="0",Format="fps60",Lab=true
  };
 }
 static NativeApplyPlanner.Hit[] SourceHits(string name){
  return new[]{
   H("Effets",20,16,80,36,false,false),
   H("Presets",20,50,90,70,false,false),
   H("Lab A",20,74,80,94,false,false),
   H(name,40,80,180,104,true,false)
  };
 }
 static NativeApplyPlanner.Observation Obs(long at,string name,NativeApplyPlanner.Hit[] hits){
  var obs=new NativeApplyPlanner.Observation{
   AtMs=at,Fresh=true,EffectsPanelVisible=true,EffectsPanelOccluded=false,SearchEditVerified=true,
   SearchEditText=name,PanelBounds=R(10,10,400,500),Hits=hits,IconHash="icon-1"
  };
  NativeApplyPlanner.MarkPanelEvidence(obs,"Lab A");
  return obs;
 }
 static NativeApplyPlanner.Hit[] TimelineHits(){
  return new[]{
   H("Clip A",500,600,700,640,false,false),
   H("V1",460,600,490,640,false,false),
   H("Clip A Debut : 00:00:00:00 Fin : 00:00:00:59 Duree : 00:00:01:00",510,560,860,584,false,false)
  };
 }
 static NativeApplyPlanner.Request Base(){
  var proof=Proof();
  var req=new NativeApplyPlanner.Request();
  req.CatalogId="native:13";req.CatalogName="Mask Pulse";req.CatalogPath="Lab A";
  req.CatalogStamp="1:2:3";req.LiveStamp="1:2:3";req.CatalogGeneration=4;req.LiveGeneration=4;
  req.CatalogRows=new[]{new[]{"native:13","Mask Pulse","PREMIERE","Lab A"}};
  req.Selection=proof;req.SelectionAgain=Proof();
  req.First=Obs(1000,"Mask Pulse",SourceHits("Mask Pulse"));
  req.Second=Obs(1200,"Mask Pulse",SourceHits("Mask Pulse"));
  req.Second.Hits[3].Bounds=R(41,81,181,105);
  req.Target=NativeApplyPlanner.CorroborateTimeline(proof,TimelineHits(),R(440,520,900,800),560,620,1000);
  req.TargetAgain=NativeApplyPlanner.CorroborateTimeline(proof,TimelineHits(),R(440,520,900,800),560,620,1200);
  req.PointerRecorded=true;req.PointerX=560;req.PointerY=620;
  req.BridgeAvailable=true;req.HostVerified=true;req.LabBound=true;
  return req;
 }
 static void Main(){
  var ok=NativeApplyPlanner.Build(Base());
  Assert(ok.Ok&&ok.Route=="timeline"&&ok.SourceX>0&&ok.Dest.Contains(560,620),"exact synthetic plan");

  var fuzzy=Base();
  fuzzy.First.Hits=SourceHits("Mask");
  fuzzy.Second.Hits=fuzzy.First.Hits;
  Assert(!NativeApplyPlanner.Build(fuzzy).Ok,"partial OCR rejected");

  var trunc=Base();
  trunc.First.Hits[3].Truncated=true;
  Assert(!NativeApplyPlanner.Build(trunc).Ok,"truncated OCR rejected");

  var dup=Base();
  dup.CatalogRows=new[]{new[]{"native:13","Mask Pulse","PREMIERE","Lab A"},new[]{"native:14","Mask Pulse","PREMIERE","Lab B"}};
  Assert(!NativeApplyPlanner.Build(dup).Ok,"duplicate catalog name rejected");

  var stale=Base();stale.LiveStamp="9:9:9";
  Assert(!NativeApplyPlanner.Build(stale).Ok,"stale snapshot rejected");

  var gen=Base();gen.LiveGeneration=5;
  Assert(!NativeApplyPlanner.Build(gen).Ok,"stale catalog generation rejected");

  var moved=Base();
  moved.Second.Hits[3].Bounds=R(80,200,220,224);
  Assert(!NativeApplyPlanner.Build(moved).Ok,"moved Effects row rejected");

  var noIcon=Base();
  noIcon.First.Hits[3].NativeIcon=false;noIcon.First.Hits[3].IconHash=null;noIcon.First.IconHash=null;
  Assert(!NativeApplyPlanner.Build(noIcon).Ok,"missing native icon rejected");

  var nameOnly=Base();
  nameOnly.Target=new NativeApplyPlanner.TargetView{
   Route="timeline",NameOnly=true,MatchCount=1,Unambiguous=false,ClipName="Clip A",
   Bounds=R(500,600,700,640),ProjectGuid=Proof().ProjectGuid,SequenceName="Seq A",
   StartTicks="0",EndTicks="254016000000",StartSeconds="0",EndSeconds="1",Track=0,AtMs=1000
  };
  nameOnly.TargetAgain=nameOnly.Target;
  Assert(!NativeApplyPlanner.Build(nameOnly).Ok,"name-only target rejected");

  var pointer=Base();pointer.PointerRecorded=false;
  Assert(!NativeApplyPlanner.Build(pointer).Ok,"missing Alt+Space pointer rejected");

  var bridge=Base();bridge.BridgeAvailable=false;
  Assert(!NativeApplyPlanner.Build(bridge).Ok,"missing bridge rejected");

  var lab=Base();lab.LabBound=false;
  Assert(!NativeApplyPlanner.Build(lab).Ok,"lab gate rejected");

  var misaligned=Base();
  var badTrack=TimelineHits();
  badTrack[1].Bounds=R(460,700,490,740);
  misaligned.Target=NativeApplyPlanner.CorroborateTimeline(Proof(),badTrack,R(440,520,900,800),560,620,1000);
  misaligned.TargetAgain=NativeApplyPlanner.CorroborateTimeline(Proof(),badTrack,R(440,520,900,800),560,620,1200);
  Assert(!misaligned.Target.Unambiguous&&!NativeApplyPlanner.Build(misaligned).Ok,"misaligned track rejected");

  var timing=Base();
  var badTime=TimelineHits();
  badTime[2].Text="Clip A Debut : 00:00:02:00 Fin : 00:00:02:59 Duree : 00:00:01:00";
  timing.Target=NativeApplyPlanner.CorroborateTimeline(Proof(),badTime,R(440,520,900,800),560,620,1000);
  timing.TargetAgain=NativeApplyPlanner.CorroborateTimeline(Proof(),badTime,R(440,520,900,800),560,620,1200);
  Assert(!timing.Target.StartEndVerified&&!NativeApplyPlanner.Build(timing).Ok,"wrong timing rejected");

  var homo=Base();
  var two=new NativeApplyPlanner.Hit[SourceHits("Mask Pulse").Length+1];
  Array.Copy(SourceHits("Mask Pulse"),two,4);
  two[4]=H("Mask Pulse",40,120,180,144,true,false);
  homo.First.Hits=two;homo.Second.Hits=two;
  Assert(!NativeApplyPlanner.Build(homo).Ok,"homonymous result rejected");

  var staleTarget=Base();
  staleTarget.TargetAgain=NativeApplyPlanner.CorroborateTimeline(Proof(),new[]{
   H("Clip A",520,600,720,640,false,false),H("V1",460,600,490,640,false,false),
   H("Clip A Debut : 00:00:00:00 Fin : 00:00:00:59 Duree : 00:00:01:00",510,560,860,584,false,false)
  },R(440,520,900,800),560,620,1200);
  Assert(!NativeApplyPlanner.Build(staleTarget).Ok,"stale target rejected");

  Assert(NativeApplyPlanner.TooltipMatch("Grille-60fps.mp4 Debut : 00:00:00:00 Fin : 00:00:19:59 Duree : 00:00:20:00",new NativeApplyPlanner.Proof{
   ClipName="Grille-60fps.mp4",StartTicks="0",EndTicks="5080320000000",Timebase="4233600000",Fps=60,Zero="0",Lab=true
  }),"inclusive tooltip end");

  if(fails>0){Console.WriteLine(fails+" failed");Environment.Exit(1);}
  Console.WriteLine("all planner tests passed");
 }
}
