"use strict";
// Read-only challenge. Never serialize project paths, clip IDs or preset names.
const TICKS_PER_SECOND=254016000000;
const LAB_FILE="Provouille - Test jetable.prproj";
const LAB_DIR="Provouille-1797743927186";
function need(b){if(!b)throw Error("unverified")}
function guid(g){
 const v=String(g);
 need(/^\{?[\da-f]{8}(-[\da-f]{4}){3}-[\da-f]{12}\}?$/i.test(v)&&/[1-9a-f]/i.test(v));return v;
}
function ticks(v){
 if(v&&typeof v.ticks==="string"&&/^\d+$/.test(v.ticks)&&v.ticks.length<=20)return v.ticks;
 if(typeof v==="string"&&/^\d+$/.test(v)&&v.length<=20)return v;
 if(typeof v==="number"&&Number.isInteger(v)&&v>=0&&v<1e16)return String(v);
 throw Error("unverified");
}
function seconds(v){
 need(v&&typeof v.seconds==="number"&&isFinite(v.seconds)&&v.seconds>=0&&v.seconds<1e9);
 const s=String(v.seconds);
 need(s.length>0&&s.length<=32&&/^\d+(\.\d+)?$/.test(s));
 return s;
}
function boundName(s){
 const v=String(s);
 need(v.length>0&&v.length<=256&&v===v.trim()&&!/[\u0000-\u001f\u007f\t\\\/]/.test(v));
 return v;
}
async function readName(obj,label){
 need(obj);
 if(typeof obj.getName==="function")return boundName(await obj.getName());
 if(typeof obj.name==="string")return boundName(obj.name);
 throw Error(label||"unverified");
}
async function projectPath(p){
 if(typeof p.path==="string"&&p.path)return p.path;
 if(typeof p.getPath==="function")return String(await p.getPath());
 throw Error("P01");
}
// Canonical Windows project path; never write the path itself into the bridge.
function canonicalPath(raw){
 let n=String(raw||"");
 need(n.length>0&&n.length<=512);
 if(/^file:\/\/\/[A-Za-z]:\//i.test(n)) n=decodeURIComponent(n.substring(8));
 n=n.replace(/\//g,"\\");
 if(/^\\\\\?\\[A-Za-z]:\\/.test(n))n=n.substring(4);
 if(/^\\[A-Za-z]:\\/.test(n))n=n.substring(1);
 n=n.replace(/^([A-Za-z]:)\\Utilisateurs\\/i,"$1\\Users\\");
 need(/^[A-Za-z]:\\[^<>:"|?*\u0000-\u001f]+\.prproj$/i.test(n));
 need(n.substring(3).split("\\").every(x=>x&&x!=="."&&x!==".."&&!/[. ]$/.test(x)));
 return n.normalize("NFC").toLowerCase();
}
// Standard SHA-256, hashing UTF-16LE to avoid a dependency on UXP TextEncoder.
function pathKey(raw){
 const value=canonicalPath(raw),bytes=[];
 for(let i=0;i<value.length;i++){const c=value.charCodeAt(i);bytes.push(c&255,c>>>8)}
 const bit=bytes.length*8;bytes.push(128);while(bytes.length%64!==56)bytes.push(0);
 bytes.push(0,0,0,0,(bit>>>24)&255,(bit>>>16)&255,(bit>>>8)&255,bit&255);
 const k=[0x428a2f98,0x71374491,0xb5c0fbcf,0xe9b5dba5,0x3956c25b,0x59f111f1,0x923f82a4,0xab1c5ed5,0xd807aa98,0x12835b01,0x243185be,0x550c7dc3,0x72be5d74,0x80deb1fe,0x9bdc06a7,0xc19bf174,0xe49b69c1,0xefbe4786,0x0fc19dc6,0x240ca1cc,0x2de92c6f,0x4a7484aa,0x5cb0a9dc,0x76f988da,0x983e5152,0xa831c66d,0xb00327c8,0xbf597fc7,0xc6e00bf3,0xd5a79147,0x06ca6351,0x14292967,0x27b70a85,0x2e1b2138,0x4d2c6dfc,0x53380d13,0x650a7354,0x766a0abb,0x81c2c92e,0x92722c85,0xa2bfe8a1,0xa81a664b,0xc24b8b70,0xc76c51a3,0xd192e819,0xd6990624,0xf40e3585,0x106aa070,0x19a4c116,0x1e376c08,0x2748774c,0x34b0bcb5,0x391c0cb3,0x4ed8aa4a,0x5b9cca4f,0x682e6ff3,0x748f82ee,0x78a5636f,0x84c87814,0x8cc70208,0x90befffa,0xa4506ceb,0xbef9a3f7,0xc67178f2];
 const h=[0x6a09e667,0xbb67ae85,0x3c6ef372,0xa54ff53a,0x510e527f,0x9b05688c,0x1f83d9ab,0x5be0cd19],r=(x,n)=>(x>>>n)|(x<<(32-n));
 for(let off=0;off<bytes.length;off+=64){const w=new Array(64);for(let i=0;i<16;i++){let p=off+i*4;w[i]=(bytes[p]<<24)|(bytes[p+1]<<16)|(bytes[p+2]<<8)|bytes[p+3]}
 for(let i=16;i<64;i++){const a=w[i-15],b=w[i-2];w[i]=(w[i-16]+(r(a,7)^r(a,18)^(a>>>3))+w[i-7]+(r(b,17)^r(b,19)^(b>>>10)))|0}
 let [a,b,c,d,e,f,g,j]=h;for(let i=0;i<64;i++){const t=(j+(r(e,6)^r(e,11)^r(e,25))+((e&f)^(~e&g))+k[i]+w[i])|0,u=((r(a,2)^r(a,13)^r(a,22))+((a&b)^(a&c)^(b&c)))|0;j=g;g=f;f=e;e=(d+t)|0;d=c;c=b;b=a;a=(t+u)|0}
 [a,b,c,d,e,f,g,j].forEach((v,i)=>h[i]=(h[i]+v)|0)}
 return h.map(v=>(v>>>0).toString(16).padStart(8,"0")).join("");
}
function integerFps(timebase){
 const tb=Number(timebase);
 need(Number.isInteger(tb)&&tb>0&&TICKS_PER_SECOND%tb===0);
 const fps=TICKS_PER_SECOND/tb;
 need(Number.isInteger(fps)&&fps>=1&&fps<=120);
 return fps;
}
function nonDrop(format){
 const v=String(format);
 need(v.length>0&&v.length<=64&&!/drop|DF/i.test(v));
 return v;
}
async function sample(pp,expectedPathKey){
 let stage='S00'; try{
 stage='S01';
 const p=await pp.Project.getActiveProject(),s=await p.getActiveSequence();
 stage='S02';
 const actualPathKey=pathKey(await projectPath(p));need(/^[a-f0-9]{64}$/.test(expectedPathKey||"")&&actualPathKey===expectedPathKey);
 stage='S03';
 const projectName=await readName(p,"project");
 need(projectName.length>0);
 stage='S04';
 const selection=await s.getSelection(),a=await selection.getTrackItems();
 need(a.length===1);
 stage='S05';
 const c=a[0],index=await c.getTrackIndex();
 need(Number.isInteger(index)&&index>=0&&index<=256&&await c.getIsSelected()===true&&await c.isDisabled()===false);
 stage='S06';
 const track=await s.getVideoTrack(index);
 need(await track.getIndex()===index&&guid(await track.getMediaType())===guid(await c.getMediaType()));
 stage='S07';
 const type=pp.Constants.TrackItemType.CLIP;
 need(type!=null&&await c.getType()===type);
 stage='S08';
 const selected=[];
 for(const item of await track.getTrackItems(type,false))if(await item.getIsSelected())selected.push(item);
 need(selected.length===1);
 stage='S09';
 const timebase=ticks(await s.getTimebase());
 const fps=integerFps(timebase);
 stage='S10';
 const zero=ticks(await s.getZeroPoint());
 stage='S11';
 const format=nonDrop(await s.getSequenceVideoTimeDisplayFormat());
 async function key(v){
  const asset=await v.getProjectItem(),id=String(await asset.getId());
  need(id&&id!=="undefined"&&id!=="null"&&id!=="[object Object]");
  const times=await Promise.all([v.getStartTime(),v.getEndTime(),v.getInPoint(),v.getOutPoint()]);
  const t=times.map(ticks);need(t[0]!==t[1]&&t[2]!==t[3]);
  need(Number(t[0])%Number(timebase)===0&&Number(t[1])%Number(timebase)===0);
  const clipName=await readName(v,"clip");
  return JSON.stringify([id,...t,clipName,seconds(times[0]),seconds(times[1])]);
 }
 stage='S12';
 const k=await key(c);need(k===await key(selected[0]));
 stage='S13';
 const sequenceName=await readName(s,"sequence");
 const clipName=await readName(c,"clip");
 const startTime=await c.getStartTime(),endTime=await c.getEndTime();
 stage='S14';
 const proof={
  projectGuid:guid(p.guid),
  sequenceGuid:guid(s.guid),
  sequenceName:sequenceName,
  clipName:clipName,
  start:ticks(startTime),
  end:ticks(endTime),
  startSeconds:seconds(startTime),
  endSeconds:seconds(endTime),
  track:index,
  timebase:timebase,
  fps:fps,
  zero:zero,
  format:format,
  lab:1
 };
 stage='S15';
 return {key:JSON.stringify([actualPathKey,projectName,proof.projectGuid,proof.sequenceGuid,index,k,sequenceName,clipName,proof.start,proof.end,proof.startSeconds,proof.endSeconds,timebase,fps,zero,format]),proof:proof};
 }catch(e){throw Error(/^P\d\d$/.test(e.message)?e.message:stage)}
}
function encodeProof(proof){
 need(proof&&typeof proof==="object");
 const projectGuid=guid(proof.projectGuid),sequenceGuid=guid(proof.sequenceGuid);
 const sequenceName=boundName(proof.sequenceName),clipName=boundName(proof.clipName);
 const start=ticks(String(proof.start)),end=ticks(String(proof.end));
 const startSeconds=seconds({seconds:Number(proof.startSeconds)}),endSeconds=seconds({seconds:Number(proof.endSeconds)});
 const timebase=ticks(String(proof.timebase)),zero=ticks(String(proof.zero)),format=nonDrop(proof.format);
 const fps=integerFps(timebase);
 need(fps===Number(proof.fps)&&proof.lab===1);
 need(start!==end&&Number.isInteger(proof.track)&&proof.track>=0&&proof.track<=256);
 const fields=[projectGuid,sequenceGuid,sequenceName,clipName,start,end,startSeconds,endSeconds,String(proof.track),timebase,String(fps),zero,format,"1"];
 need(fields.every(f=>String(f).indexOf("\t")<0&&String(f).indexOf("\n")<0&&String(f).length<=256));
 const text=fields.join("\t");
 need(text.length<=1400);
 return text;
}
function verifier(pp,clock=Date.now){
 let first=null;
 return async function verify(request,epoch){
  const [v,id,phase,ms,gen,expectedPathKey,...extra]=request.split("\t"),now=clock();
  const old=first;first=null;
  need(!extra.length&&v==="SEL2"&&/^[a-f0-9]{32}$/.test(id)&&gen===epoch&&epoch&&/^\d+$/.test(ms)&&now>=+ms&&now-Number(ms)<900);
  if(phase==="B")need(old&&old.id===id&&old.gen===gen&&now>=old.at&&now-old.at<2000);
  else need(phase==="A");
  const a=await sample(pp,expectedPathKey),b=await sample(pp,expectedPathKey);
  need(a.key===b.key);
  need(encodeProof(a.proof)===encodeProof(b.proof));
  const end=clock();need(end>=now&&end-Number(ms)<900);
  if(phase==="A")first={id,gen,at:end,k:a.key,proof:encodeProof(a.proof)};
  else need(a.key===old.k&&encodeProof(a.proof)===old.proof);
  return [v,id,phase,String(end),"OK",encodeProof(a.proof)].join("\t");
 };
}
module.exports={verifier,sample,encodeProof,boundName,canonicalPath,pathKey};




