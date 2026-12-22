"use strict";
// Two independent writers. Only the latest operation for each stable catalog ID survives.
function parse(text){
  const map=new Map();
  for(const line of (text||"").split(/\r?\n/)){
    const [n,on,key]=line.split("\t");
    if(key && /^\d{1,15}$/.test(n) && /^[01]$/.test(on)){
      try{map.set(decodeURIComponent(key),{n:+n,on:on==="1"});}catch{}
    }
  }
  return map;
}
function merge(panel,native){
  const all=new Map(panel);
  for(const [key,v] of native)if(!all.has(key)||all.get(key).n<=v.n)all.set(key,v);
  return all;
}
function save(map){
  return [...map].map(([id,v])=>[v.n,+v.on,encodeURIComponent(id)].join("\t")).join("\n")+"\n";
}
function star(doc,item,on,change){
  const b=doc.createElement("button");
  b.type="button"; b.className="star"; b.textContent=on?"★":"☆";
  b.setAttribute("aria-pressed",String(on));
  b.setAttribute("aria-label",(on?"Retirer des favoris : ":"Ajouter aux favoris : ")+item.name);
  b.addEventListener("click",e=>{e.stopPropagation();e.preventDefault();change(item.id,!on);});
  return b;
}
module.exports={parse,merge,save,star};
