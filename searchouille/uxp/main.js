"use strict";
const ppro=require("premierepro");
const {storage}=require("uxp");
const fs=storage.localFileSystem;
const engine=require("./engine.js");
const ftext={format:storage.formats.utf8};
const $=id=>document.getElementById(id);
const query=$("query"), results=$("results"), status=$("status"), capture=$("capture");
$("brand").textContent=window.PROVOUILLE_BRAND||"Searchouille";
let effects=[], presets=[], shown=[], at=0, busy=false, loading=false, data, bridge, timer, epoch="", pollBusy=false;
let entries=new Map();
const notice=t=>status.textContent=t;
const error=e=>notice((e.message||String(e))+' '+String(e.stack||'').slice(0,90));
function render(keep=false) {
  shown=engine.rank([...entries.values()],query.value,12);
  at=keep ? Math.min(at,Math.max(0,shown.length-1)) : 0;
  results.textContent="";
  shown.forEach((v,i)=>{
    const b=document.createElement("button"), name=document.createElement("span"), tag=document.createElement("span");
    b.className="result"; b.type="button"; b.setAttribute("role","option"); b.setAttribute("aria-selected",String(i===at));
    b.disabled=busy;
    name.className="label"; name.textContent=v.name;
    tag.className="kind"; tag.textContent={video:"VIDÉO",audio:"AUDIO",preset:"PRESET"}[v.kind];
    b.appendChild(name); b.appendChild(tag); results.appendChild(b);
    b.addEventListener("click",()=>perform(v).catch(error));
  });
  if(!shown.length&&!busy&&!loading) notice("Aucun résultat.");
}
async function perform(entry) {
  if(busy||!entry) return false;
  busy=true; render(true);
  try {
    const n=await engine.apply(ppro,entry);
    notice(entry.name+" · "+n+(n===1?" clip":" clips"));
    return true;
  } finally {busy=false;render(true);}
}
function reindex() {
  const values=presets.concat(effects);
  entries=new Map(values.map(e=>[e.id,e]));
  epoch=Date.now().toString(36)+"-"+Math.random().toString(36).slice(2,10);
  render();
}
async function read(folder,name) { return (await folder.getEntry(name)).read(ftext); }
async function write(folder,name,text) {
  const file=await folder.createFile(name,{overwrite:true});
  await file.write(text,ftext);
}
function payload() {return JSON.stringify({version:1,presets},null,2);}
async function publishCatalog() {
  if (!bridge) return;
  const rows=["PV1\t"+epoch+"\t"+String(Date.now()),...[...entries.values()].map(e=>
    [e.id,e.name,e.kind,e.aliases.join(" ")].map(encodeURIComponent).join("\t"))];
  await write(bridge,"catalog.tsv",rows.join("\n")+"\n");
}
async function save() {
  await write(data,"presets.json",payload());
  reindex();
  await publishCatalog();
}
async function refresh() {
  if(loading) return;
  loading=true;
  notice("Lecture des effets de Premiere…");
  try {effects=await engine.catalog(ppro);reindex();await publishCatalog();notice(effects.length+" effets · "+presets.length+" presets");}
  finally {loading=false;}
}
async function poll() {
  if(!bridge||busy||pollBusy) return;
  pollBusy=true;
  try {
    let file;
    try{file=await bridge.getEntry("apply.req");}catch{return;}
    if((await file.getMetadata()).size>4096) {await file.delete();return;}
    const raw=await file.read(ftext);
    await file.delete(); // Never retry an orphaned request after an uncertain Premiere mutation.
    const [v,g,t,encoded]=raw.trim().split("\t");
    if(v!=="PV1"||g!==epoch||!Number.isFinite(Number(t))||Math.abs(Date.now()-Number(t))>3500) return;
    const entry=entries.get(decodeURIComponent(encoded));
    if(entry) await perform(entry);
  } catch(e){error(e);} finally {pollBusy=false;}
}
function startPoll() {
  if(timer) clearInterval(timer);
  timer=setInterval(poll,260);
}
async function connect() {
  const chosen=await fs.getFolder();
  if(!chosen) return;
  if(chosen.name!=="Bridge") throw Error("Choisis le dossier Bridge de Provouille, pas tes projets.");
  const marker=(await read(chosen,"provouille-bridge.marker").catch(()=> "")).trim();
  if(marker!=="Provouille Searchouille Bridge v1") throw Error("Dossier non reconnu. Lance Searchouille.exe avant de le lier.");
  bridge=chosen;
  localStorage.setItem("pvBridge",await fs.createPersistentToken(chosen));
  await publishCatalog();startPoll();
  notice("Raccourci Windows lié · Ctrl+Alt+Espace");
}
async function selectCapture() {
  const {clips}=await engine.selection(ppro,"video");
  if(clips.length!==1) throw Error("Sélectionne un seul clip avec l’effet à capturer.");
  const chain=await clips[0].getComponentChain();
  $("effects").textContent="";
  let count=0;
  const addable=new Set(await ppro.VideoFilterFactory.getMatchNames());
  for(let i=0;i<chain.getComponentCount();i++){
    const component=chain.getComponentAtIndex(i);
    if(!component||!addable.has(await component.getMatchName())) continue;
    const b=document.createElement("button");
    b.textContent=typeof component.getDisplayName==="function" ? await component.getDisplayName() : await component.getMatchName();
    b.addEventListener("click",async()=>{
      if(busy) return;
      busy=true;
      try {
        const preset=await engine.capture(ppro,clips[0],component,$("name").value);
        if(presets.length>=500) throw Error("Limite de 500 presets atteinte.");
        presets=[preset,...presets]; await save();
        capture.hidden=true;capture.style.display='none';results.style.display='block'; query.value="";render();notice("Preset capturé : "+preset.name);
      } catch(e){error(e);} finally{busy=false;render(true);}
    });
    $("effects").appendChild(b);count++;
  }
  capture.hidden=false; capture.style.display='block';results.style.display='none';
  if(!count) notice("Aucun effet vidéo réutilisable sur ce clip.");
  $("name").focus();
}
let menuOpen=false;
function menu(open){
  menuOpen=open; if(open)capture.hidden=true;
  const el=$("settings");
  el.hidden=!open;
  el.style.display=open?"block":"none";
  for(const item of [query,results,status,capture]) item.style.display=open||item===capture&&capture.hidden?"none":"block";
  $("options").setAttribute("aria-expanded",String(open));
  if(open) el.scrollTop=0;
  (open?$("connect"):query).focus();
}
$("settings").addEventListener("keydown",e=>{
  if(e.key==="Escape"){e.preventDefault();menu(false);return;}
  const ids=["connect","import","save","refresh","export","options"];
  if(e.key==="Tab"||e.key==="ArrowDown"||e.key==="ArrowUp"){
    e.preventDefault();
    const i=ids.indexOf(e.target.id), n=ids.length;
    const next=$(ids[(i+(e.shiftKey||e.key==="ArrowUp"?-1:1)+n)%n]);
    next.focus();
    if(next.scrollIntoView)next.scrollIntoView(false);
  }
});
for(const [id,fn] of Object.entries({
  options:()=>menu(!menuOpen),
  refresh,
  connect,
  save:selectCapture,
  import:async()=>{
    const file=await fs.getFileForOpening({types:["json"]});
    if(!file) return;
    if((await file.getMetadata()).size>2_000_000) throw Error("Fichier de presets trop volumineux.");
    const incoming=engine.loadPresets(await file.read(ftext));
    const map=new Map(presets.map(x=>[x.id,x]));
    for(const p of incoming) if(!map.has(p.id)) map.set(p.id,p);
    if(map.size>500) throw Error("Limite de 500 presets atteinte.");
    presets=[...map.values()]; await save();notice("Presets importés · "+presets.length+" disponibles");
  },
  export:async()=>{const f=await fs.getFileForSaving("Searchouille-presets.json",{types:["json"]});if(f){await f.write(payload(),ftext);notice("Presets exportés.");}}
})){
  $(id).addEventListener("click",()=>{if(id!=="options")menu(false);Promise.resolve().then(fn).catch(error)});
}
query.addEventListener("input",()=>render());
query.addEventListener("keydown",event=>{
  if(event.key==="ArrowDown"||event.key==="ArrowUp") {
    event.preventDefault();
    if(shown.length) at=(at+shown.length+(event.key==="ArrowDown"?1:-1))%shown.length;
    render(true);
  } else if(event.key==="Enter"){event.preventDefault();perform(shown[at]).catch(error);}
  else if(event.key==="Escape"){query.value="";render();}
});
(async()=>{
  data=await fs.getDataFolder();
  let stored;
  try {stored=await read(data,"presets.json");} catch {}
  if(stored) presets=engine.loadPresets(stored);
  const token=localStorage.getItem("pvBridge");
  if(token) {
    try {
      const chosen=await fs.getEntryForPersistentToken(token);
      if((await read(chosen,"provouille-bridge.marker")).trim()==="Provouille Searchouille Bridge v1") bridge=chosen;
    } catch {localStorage.removeItem("pvBridge");}
  }
  await refresh();
  if(bridge) startPoll();
})().catch(error);
