"use strict";

const asSearch = s => String(s).normalize("NFD").replace(/[\u0300-\u036f]/g, "").toLowerCase().trim();
const aliases = {
  "BAV Temporal Grid": ["Gridvouille", "Temporal Grid", "grille", "split screen"],
  "AE.ADBE Gaussian Blur 2": ["flou gaussien", "Gaussian Blur", "blur"],
  "AE.ADBE Lumetri": ["Couleur Lumetri", "color"],
  "PR.ADBE Geometry2": ["Transformation", "Transform"],
};

function videoCatalog(matchNames, displayNames) {
  const validPairs = matchNames.length === displayNames.length;
  const seen = new Set();
  return matchNames.flatMap((id, i) => {
    if (typeof id !== "string" || seen.has(id)) return [];
    seen.add(id);
    return [{
      id: "v:" + id, kind: "video", matchName: id,
      name: id === "BAV Temporal Grid" ? "Gridvouille" : (validPairs && displayNames[i] || id.replace(/^(AE|PR)\.ADBE /, "")),
      indexedName: validPairs ? displayNames[i] : null,
      aliases: aliases[id] || [],
    }];
  });
}

function rank(entries, query, max = 12) {
  const tokens = asSearch(query).split(/\s+/).filter(Boolean);
  return entries.map(item => {
    const name = asSearch(item.name);
    const searchable = [name, ...item.aliases.map(asSearch), asSearch(item.matchName || "")];
    let score = 0;
    for (const token of tokens) {
      if (name === token) score += 100;
      else if (name.startsWith(token)) score += 65;
      else if (name.includes(token)) score += 40;
      else if (searchable.some(name => name.includes(token))) score += 22;
      else return null;
    }
    return {item, score: score + (item.kind === "preset" ? 3 : 0)};
  }).filter(Boolean).sort((a,b) => b.score - a.score || a.item.name.localeCompare(b.item.name)).slice(0,max).map(x=>x.item);
}
function sec(t) {
  const s = t && t.seconds;
  if (!Number.isFinite(s)) throw Error("Timecode inaccessible.");
  return s;
}
function decodeValue(k) {
  const v = k?.value;
  const scalar = v !== null && typeof v === "object" && "value" in v ? v.value : v;
  if (typeof scalar === "boolean" || typeof scalar === "string" || Number.isFinite(scalar)) return scalar;
  throw Error("Paramètre complexe non pris en charge.");
}
const finiteScalar = x => typeof x === "string" || typeof x === "boolean" || Number.isFinite(x);
function validPreset(p) {
  return p && typeof p.id === "string" && p.id.startsWith("p:") && typeof p.name === "string" && p.name.length <= 80 && !!p.name.trim() &&
    typeof p.matchName === "string" && p.matchName.length > 0 && p.matchName.length < 200 &&
    Array.isArray(p.params) && p.params.length <= 128 &&
    p.params.every(z=>z && Number.isInteger(z.index) && z.index >= 0 && z.index < 128 &&
      ("value" in z ? finiteScalar(z.value) : Array.isArray(z.keys) && z.keys.length > 0 && z.keys.length <= 300 &&
        z.keys.every(k=>k && Number.isFinite(k.offset) && k.offset >= -0.000001 && finiteScalar(k.value) &&
          (k.mode == null || Number.isInteger(k.mode) && k.mode >= 0 && k.mode <= 5))));
}
function loadPresets(file) {
  let obj;
  try { obj=JSON.parse(file); } catch { throw Error("Fichier de presets invalide."); }
  if (obj?.version !== 1 || !Array.isArray(obj.presets) || obj.presets.length > 500 || !obj.presets.every(validPreset) ||
      new Set(obj.presets.map(p=>p.id)).size!==obj.presets.length) throw Error("Format de presets incompatible.");
  return obj.presets.map(p=>({...p, aliases:[], kind:"preset"}));
}
async function selection(ppro, kind) {
  const project = await ppro.Project.getActiveProject();
  const sequence = project && await project.getActiveSequence();
  if (!sequence) throw Error("Ouvre une séquence Premiere.");
  const sel = await sequence.getSelection();
  const cls = kind === "audio" ? ppro.AudioClipTrackItem : ppro.VideoClipTrackItem;
  const clips=[]; for(const c of await sel.getTrackItems()){if(typeof cls==="function" && c instanceof cls) clips.push(c);else if(typeof c.getMediaType==="function" && String(await c.getMediaType()).toLowerCase()===kind) clips.push(c);}
  if (!clips.length) throw Error(kind === "audio" ? "Sélectionne un clip audio." : "Sélectionne un clip vidéo.");
  const asset = async clip => {
    const [track,start,end,inPoint,outPoint,item] = await Promise.all([
      clip.getTrackIndex(),clip.getStartTime(),clip.getEndTime(),clip.getInPoint(),clip.getOutPoint(),clip.getProjectItem()
    ]);
    if(!item || typeof item.getId!=="function") throw Error("Identifiant du clip inaccessible.");
    return JSON.stringify([track,sec(start),sec(end),sec(inPoint),sec(outPoint),String(await item.getId())]);
  };
  const signature=JSON.stringify([project.guid.toString(),sequence.guid.toString(),
    (await Promise.all(clips.map(asset))).sort()]);
  return {project,clips,signature};
}
async function catalog(ppro) {
  const m = await ppro.VideoFilterFactory.getMatchNames();
  const d = await ppro.VideoFilterFactory.getDisplayNames();
  const v = videoCatalog(m,d);
  if (!ppro.AudioFilterFactory) return v;
  const names = await ppro.AudioFilterFactory.getDisplayNames();
  return v.concat([...new Set(names)].map(name=>({id:"a:"+name,name,kind:"audio",aliases:[]})));
}
async function capture(ppro, clip, component, name) {
  name = name.trim();
  if (!name || name.length>80) throw Error("Donne un nom de 1 à 80 caractères.");
  const matchName = await component.getMatchName();
  if (!(await ppro.VideoFilterFactory.getMatchNames()).includes(matchName)) throw Error("Cet effet intégré ne peut pas être ajouté.");
  const count = component.getParamCount();
  if (count > 128) throw Error("Cet effet possède trop de paramètres.");
  const params = [];
  let clipIn, clipOut;
  for(let index=0;index<count;index++) {
    const p = component.getParam(index);
    if (!p) throw Error("Paramètre inaccessible.");
    if (!await p.isTimeVarying()) {
      params.push({index,value:decodeValue(await p.getStartValue())});
      continue;
    }
    if (clipIn==null) {
      if ((await clip.getSpeed())!==1 || await clip.isSpeedReversed()) throw Error("Presets animés : utilise un clip à vitesse normale.");
      clipIn = sec(await clip.getInPoint());
      clipOut = sec(await clip.getOutPoint());
    }
    const times = p.getKeyframeListAsTickTimes();
    if (!times.length || times.length>300) throw Error("Nombre d’images clés non pris en charge.");
    const keys = [];
    for(const t of times) {
      const offset=sec(t)-clipIn;
      if (offset < -0.000001 || sec(t)>clipOut+0.000001) throw Error("Image clé hors des points d’entrée et de sortie.");
      const mode=p.getInterpolationAtKeyframe(t);
      if (mode!==ppro.Constants.InterpolationMode.LINEAR && mode!==ppro.Constants.InterpolationMode.HOLD)
        throw Error("La courbe n’est ni linéaire ni en maintien. Applique ce preset depuis Premiere pour la conserver.");
      keys.push({offset:Math.max(0,offset),value:decodeValue(p.getKeyframePtr(t)),mode});
    }
    params.push({index,keys});
  }
  const id = "p:" + Date.now().toString(36) + "-" + Math.random().toString(36).slice(2,9);
  return {id,name,matchName,params,aliases:[],kind:"preset"};
}

async function apply(ppro, item) {
  const {project,clips,signature} = await selection(ppro,item.kind);
  const stack = [];
  for(const clip of clips) {
    const chain=await clip.getComponentChain();
    const effect=item.kind==="audio" ? await ppro.AudioFilterFactory.createComponentByDisplayName(item.name,clip) :
      await ppro.VideoFilterFactory.createComponent(item.matchName);
    if (!effect) throw Error("Effet absent de Premiere.");
    if (item.kind==="video" && item.indexedName && (typeof effect.getDisplayName==="function" ? await effect.getDisplayName()!==item.indexedName : typeof effect.getMatchName==="function" ? await effect.getMatchName()!==item.matchName : (await ppro.VideoFilterFactory.getMatchNames()).indexOf(item.matchName)<0))
      throw Error("Le nom de l’effet ne correspond pas au catalogue. Recharge les effets.");
    const commands=[];
    if(item.kind==="preset") {
      if (!validPreset(item)) throw Error("Preset invalide.");
      const animated=item.params.some(x=>x.keys);
      let clipIn=0, clipOut=0;
      if(animated) {
        if ((await clip.getSpeed())!==1 || await clip.isSpeedReversed()) throw Error("Un clip sélectionné n’est pas à vitesse normale.");
        clipIn=sec(await clip.getInPoint());
        clipOut=sec(await clip.getOutPoint());
      }
      for(const row of item.params) {
        if(row.index >= effect.getParamCount()) throw Error("La version de cet effet ne correspond pas au preset.");
        const param=effect.getParam(row.index);
        if (!param) throw Error("Paramètre d’effet indisponible.");
        if("value" in row) {
          const key=param.createKeyframe(row.value);
          commands.push(()=>param.createSetValueAction(key));
        } else {
          if (!await param.areKeyframesSupported()) throw Error("Images clés indisponibles pour cet effet.");
          commands.push(()=>param.createSetTimeVaryingAction(true));
          for(const k of row.keys) {
            const m=ppro.Constants.InterpolationMode;
            if(k.mode!==m.LINEAR && k.mode!==m.HOLD) throw Error("Interpolation non prise en charge.");
            if(clipIn+k.offset>clipOut+0.000001) throw Error("Un clip sélectionné est trop court pour ce preset.");
            const value=param.createKeyframe(k.value);
            value.position=ppro.TickTime.createWithSeconds(clipIn+k.offset);
            if(!await value.setTemporalInterpolationMode(k.mode)) throw Error("Interpolation refusée par Premiere.");
            commands.push(()=>param.createAddKeyframeAction(value));
          }
        }
      }
    }
    stack.push({chain,effect,commands});
  }
  const latest=await selection(ppro,item.kind);
  if(latest.signature!==signature) throw Error("La sélection ou la séquence a changé. Réessaie.");
  let success=false;
  project.lockedAccess(()=>{
    success=project.executeTransaction(tx=>{
      const add = action => {
        if (!action || tx.addAction(action) === false) throw Error("Premiere a refusé une action. Aucun résultat n’est confirmé.");
      };
      for(const s of stack) {
        add(s.chain.createAppendComponentAction(s.effect));
        for(const command of s.commands) add(command());
      }
    }, "Searchouille : "+item.name);
  });
  if(!success) throw Error("Premiere n’a pas appliqué le résultat.");
  return stack.length;
}

module.exports={asSearch,rank,catalog,selection,capture,apply,loadPresets,validPreset,videoCatalog};
