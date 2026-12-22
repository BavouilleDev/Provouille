const test=require("node:test"),assert=require("node:assert/strict"),fs=require("fs"),vm=require("vm");
const sel=require("./uxp/selection");
const id="1".repeat(32),g=n=>String(n).repeat(8)+"-1234-4321-1234-123456789abc";
const ACK={v:0,id:1,phase:2,time:3,ok:4,projectGuid:5,sequenceGuid:6,sequenceName:7,clipName:8,start:9,end:10,startSeconds:11,endSeconds:12,track:13,timebase:14,fps:15,zero:16,format:17,lab:18};
const LAB="C:\\Users\\ExampleUser\\AppData\\Local\\Temp\\Provouille-Example\\Provouille - Test jetable.prproj";
const labKey=sel.pathKey(LAB);const TB="4233600000",END="254016000000";
function mock(){
 const m={asset:"sample",index:0,sourceIn:"25401600000",media:g(3),selected:true,disabled:false,type:1,clipName:"Clip A",sequenceName:"Seq A",path:LAB,projectName:"Provouille - Test jetable",timebase:TB,zero:"0",format:"fps60"};
 const c={getTrackIndex:()=>m.index,getType:()=>m.type,getMediaType:()=>m.media,getIsSelected:()=>m.selected,isDisabled:()=>m.disabled,
 getStartTime:()=>({ticks:"0",seconds:0}),getEndTime:()=>({ticks:END,seconds:1}),getInPoint:()=>({ticks:m.sourceIn,seconds:0.1}),getOutPoint:()=>({ticks:"279417600000",seconds:1.1}),getProjectItem:()=>({getId:()=>m.asset}),getName:()=>m.clipName};
 m.items=[c];m.onTrack=[c];
 m.seq={guid:g(2),name:m.sequenceName,getName:()=>m.sequenceName,getTimebase:()=>({ticks:m.timebase}),getZeroPoint:()=>({ticks:m.zero}),getSequenceVideoTimeDisplayFormat:()=>m.format,getSelection:()=>({getTrackItems:()=>m.items}),getVideoTrack:()=>({getIndex:()=>m.index,getMediaType:()=>g(3),getTrackItems:()=>m.onTrack})};
 m.project={guid:g(1),name:m.projectName,path:m.path,getName:()=>m.projectName,getPath:()=>m.path,getActiveSequence:()=>m.seq};
 m.pp={Project:{getActiveProject:()=>m.project},Constants:{TrackItemType:{CLIP:1}}};
 return m;
}
const req=(phase,time=100,nonce=id)=>["SEL2",nonce,phase,time,"epoch",labKey].join("\t");
function ack(phase,time=110){
 return ["SEL2",id,phase,time,"OK",g(1),g(2),"Seq A","Clip A","0",END,"0","1","0",TB,"60","0","fps60","1"].join("\t");
}
test("two phases, bounded proof, no personal data, no replay",async()=>{
 const v=sel.verifier(mock().pp,()=>110);
 for(const phase of ["A","B"])assert.equal(await v(req(phase),"epoch"),ack(phase));
 await assert.rejects(v(req("B"),"epoch"));
 const sample=await sel.sample(mock().pp,labKey);
 assert.deepEqual(sample.proof,{projectGuid:g(1),sequenceGuid:g(2),sequenceName:"Seq A",clipName:"Clip A",start:"0",end:END,startSeconds:"0",endSeconds:"1",track:0,timebase:TB,fps:60,zero:"0",format:"fps60",lab:1});
 assert.equal(sel.encodeProof(sample.proof).includes("sample"),false);
 assert.equal(ack("A").includes("sample"),false);
 assert.equal(sel.encodeProof(sample.proof).split("\t").length,14);
});
for(const [key,value] of Object.entries({items:[],selected:false,disabled:true,type:9,index:2,sourceIn:"50803200000",asset:"other",media:g(4),onTrack:[],clipName:"Clip B",sequenceName:"Seq B"})){
 test("reject "+key,async()=>{const m=mock(),v=sel.verifier(m.pp,()=>110);await v(req("A"),"epoch");m[key]=value;if(key==="sequenceName")m.seq.getName=()=>m.sequenceName;await assert.rejects(v(req("B"),"epoch"))});
}
for(const [key,alter] of Object.entries({project:m=>m.project.guid=g(6),sequence:m=>m.seq.guid=g(5),multiple:m=>m.items.push(m.items[0]),wrongTrack:m=>m.onTrack=[{...m.items[0],getProjectItem:()=>({getId:()=>"bad"})}]})){
 test("reject "+key,async()=>{const m=mock(),v=sel.verifier(m.pp,()=>110);await v(req("A"),"epoch");alter(m);await assert.rejects(v(req("B"),"epoch"))});
}
test("reject late, future, malformed, wrong epoch and mismatched nonce",async()=>{
 const v=sel.verifier(mock().pp,()=>1100);
 for(const s of [req("A"),req("A",1200),"bad",req("A",1000).replace("epoch","other")])await assert.rejects(v(s,"epoch"));
 await v(req("A",1000),"epoch");await assert.rejects(v(req("B",1000,"2".repeat(32)),"epoch"));
});
test("reject unbounded or path-like names",async()=>{
 for(const name of [""," Clip","Clip ","C:\\proj","a/b","x".repeat(257),"Clip\tA","Clip\nA"]){
  const m=mock();m.clipName=name;await assert.rejects(sel.sample(m.pp,labKey));
 }
 assert.throws(()=>sel.boundName("ok\\path"));
 assert.throws(()=>sel.encodeProof({projectGuid:g(1),sequenceGuid:g(2),sequenceName:"Seq A",clipName:"Clip A",start:"0",end:"0",track:0}));
});
test("lab gate rejects other projects and OtherProject",async()=>{
 const other=mock();other.path="C:\\Users\\ExampleUser\\Documents\\OtherProject.prproj";other.project.path=other.path;other.project.getPath=()=>other.path;await assert.rejects(sel.sample(other.pp,labKey));
 const french=mock();french.path="C:\\Utilisateurs\\ExampleUser\\AppData\\Local\\Temp\\Provouille-Example\\Provouille - Test jetable.prproj";french.project.path=french.path;french.project.getPath=()=>french.path;
 assert.equal((await sel.sample(french.pp,labKey)).proof.lab,1);
 assert.equal(sel.pathKey(LAB),labKey);assert.equal((await sel.sample(other.pp,sel.pathKey(other.path))).proof.lab,1);
});
test("panel poll from entry point: private challenge, no apply",async()=>{
 const files=new Map([["provouille-bridge.marker","Provouille Searchouille Bridge v1"]]);
 const folder={getEntry:async k=>{if(!files.has(k))throw Error();return {read:async()=>files.get(k),delete:async()=>files.delete(k),getMetadata:async()=>({size:files.get(k).length})}},createFile:async k=>({write:async v=>files.set(k,v)})};
 let actions=0;const m=mock(),el={};
 const ctx=vm.createContext({window:{},document:{getElementById:k=>el[k]||(el[k]={style:{},value:"",addEventListener(){}})},localStorage:{getItem:k=>k==="pvBridge"?"demo":null},setInterval(){},clearInterval(){},
 require:k=>k==="premierepro"?m.pp:k==="uxp"?{storage:{formats:{},localFileSystem:{getDataFolder:async()=>folder,getEntryForPersistentToken:async()=>folder}}}:k==="./engine.js"?{rank:()=>[],catalog:async()=>[],apply:()=>actions++}:require("./uxp/"+k)});
 await vm.runInContext(fs.readFileSync("uxp/main.js","utf8"),ctx);
 const generation=files.get("catalog.tsv").split("\t")[1];
 for(const phase of ["A","B"]){
  files.set("native-selection.req",req(phase,Date.now()).replace("epoch",generation));await ctx.poll();
  const ackLine=files.get("native-selection.ack").split("\t");
  assert.equal(ackLine[ACK.phase],phase);
  assert.equal(ackLine[ACK.ok],"OK");
  assert.equal(ackLine[ACK.projectGuid],g(1));
  assert.equal(ackLine[ACK.sequenceGuid],g(2));
  assert.equal(ackLine[ACK.sequenceName],"Seq A");
  assert.equal(ackLine[ACK.clipName],"Clip A");
  assert.equal(ackLine[ACK.start],"0");
  assert.equal(ackLine[ACK.end],END);
  assert.equal(ackLine[ACK.startSeconds],"0");
  assert.equal(ackLine[ACK.endSeconds],"1");
  assert.equal(ackLine[ACK.track],"0");
  assert.equal(ackLine[ACK.timebase],TB);
  assert.equal(ackLine[ACK.fps],"60");
  assert.equal(ackLine[ACK.lab],"1");
  assert.equal(ackLine.length,19);
  assert.equal(ackLine.join("\t").includes("sample"),false);
  assert.equal(files.has("native-selection.req"),false);
 }
 assert.equal(actions,0);
});
test("static guard: no gesture or apply fallback",()=>{
 const p=fs.readFileSync("NativePlanner.cs","utf8"),c=fs.readFileSync("Palette.cs","utf8"),a=fs.readFileSync("NativeApply.cs","utf8");
 assert.doesNotMatch(p,/SendInput|mouse_event|\.Invoke\(|\.Select\(\)|apply\.req|SetForegroundWindow/);
 assert.match(p,/rev==focusRevision/);assert.match(p,/SequenceEqual\(folder\)/);
 assert.match(c,/Keys\.Escape\)\{Dismiss\(\);return true;/);assert.match(c,/Keys\.Enter\)\{VerifyNative/);
 assert.match(a,/native-selection\.req/);
 assert.match(a,/résultat non vérifié/);
 assert.match(a,/ExpectedProjectKey!=projectKey/);assert.match(c,/pointerProjectKey!=NativePlanner.TitleProjectKey/);assert.match(p,/TitleProjectKey\(WindowTitle\(host\)\),ExpectedProjectKey/);
 assert.doesNotMatch(a,/apply\.req/);
 assert.doesNotMatch(a,/openHits/);
});

test("project fingerprint normalizes file URI and long path, but rejects mismatches",()=>{
 for(const v of [LAB,LAB.toUpperCase(),"file:///"+LAB.replace(/\\/g,"/").replace(/ /g,"%20"),"\\\\?\\"+LAB,"/"+LAB.replace(/\\/g,"/")])assert.equal(sel.pathKey(v),labKey);
 for(const v of [LAB.replace("C:","D:"),LAB.replace("ExampleUser","other"),LAB+".bak",LAB.replace("Temp","Other"),"file://other/"+LAB])assert.notEqual((()=>{try{return sel.pathKey(v)}catch{return null}})(),labKey);
});


test("fingerprint agrees with Node SHA-256 for multilingual and long paths",()=>{
 const crypto=require("node:crypto");for(const p of [LAB,"D:\\Montage\\été fête.prproj","C:\\Users\\John\\"+"a".repeat(120)+".prproj"]){assert.equal(sel.pathKey(p),crypto.createHash("sha256").update(sel.canonicalPath(p),"utf16le").digest("hex"))}
 assert.throws(()=>sel.pathKey("C:\\Users\\other\\..\\x.prproj"));
});
test("same name and different path rejected",async()=>{
 const m=mock(),v=sel.verifier(m.pp,()=>110);await v(req("A"),"epoch");m.project.path=LAB.replace("Temp","Elsewhere");await assert.rejects(v(req("B"),"epoch"));
});

