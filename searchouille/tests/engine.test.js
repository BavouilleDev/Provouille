"use strict";
const assert=require("node:assert/strict");
const E=require("../uxp/engine");
const test=require("node:test");
const tick=seconds=>({seconds});
const mock=({latest=null,keyMode=2}={})=>{
 const history=[];
 const sampled={getStartValue:async()=>({value:{value:0.5}}),isTimeVarying:async()=>false};
 const keyed={isTimeVarying:async()=>true,getKeyframeListAsTickTimes:()=>[tick(6),tick(7)],getKeyframePtr:t=>({value:{value:t.seconds*10}}),getInterpolationAtKeyframe:()=>keyMode};
 const template={getMatchName:async()=>"fixture",getParamCount:()=>2,getParam:i=>[sampled,keyed][i]};
 class VideoClipTrackItem {
  constructor(id=1,len=5){this.id=id;this.len=len;}
  async getTrackIndex(){return 0}
  async getStartTime(){return tick(20)}
  async getEndTime(){return tick(20+this.len)}
  async getInPoint(){return tick(5)}
  async getOutPoint(){return tick(5+this.len)}
  async getProjectItem(){return {getId:()=>this.id}}
  async getSpeed(){return 1}
  async isSpeedReversed(){return false}
  async getComponentChain(){return {createAppendComponentAction:()=>["append",this.id]}}
 }
 const first = new VideoClipTrackItem();
 let count=0;
 const sequence={guid:{toString:()=>"sequence"},getSelection:async()=>({getTrackItems:async()=>[++count>1&&latest!=null ? new VideoClipTrackItem(latest) : first]})};
 const project={guid:{toString:()=>"project"},getActiveSequence:async()=>sequence,lockedAccess:f=>f(),executeTransaction:f=>{f({addAction:a=>history.push(a)});return true;}};
 const ppro={
  VideoClipTrackItem,
  Constants:{InterpolationMode:{HOLD:1,LINEAR:2}},
  TickTime:{createWithSeconds:tick},
  Project:{getActiveProject:async()=>project},
  VideoFilterFactory:{
   getMatchNames:async()=>["fixture","BAV Temporal Grid"],
   getDisplayNames:async()=>["Example","Gridvouille"],
   createComponent:async()=>({
    getDisplayName:async()=>"Example",
    getParamCount:()=>2,
    getParam:i=>({
      areKeyframesSupported:async()=>true,
      createKeyframe:value=>({value,setTemporalInterpolationMode(v){this.mode=v;return true;}}),
      createSetValueAction:x=>["static",i,x.value],
      createSetTimeVaryingAction:()=>["animate",i],
      createAddKeyframeAction:x=>["key",i,x.position.seconds,x.value,x.mode]
    })
   })
  }
 };
 return {ppro,first,template,history};
};
test("effect aliases and case-insensitive search",async()=>{
 const x=mock();const r=await E.catalog(x.ppro);
 assert.equal(E.rank(r,"Temporal Grid")[0].name,"Gridvouille");
 assert.equal(E.rank([{id:"x",name:"Dégradé",aliases:[]}],"degrade")[0].id,"x");
});
test("apply selected Premiere effect via one computed transaction",async()=>{
 const x=mock();const r=await E.catalog(x.ppro);
 assert.equal(await E.apply(x.ppro,r[0]),1);
 assert.deepEqual(x.history,[["append",1]]);
});
test("capture values and retime linear scalar keys from the clip in-point",async()=>{
 const x=mock();const preset=await E.capture(x.ppro,x.first,x.template,"Zoom test");
 assert(E.validPreset(preset));
 assert.deepEqual(preset.params[1].keys.map(k=>k.offset),[1,2]);
 assert.equal(await E.apply(x.ppro,preset),1);
 assert.deepEqual(x.history,[["append",1],["static",0,0.5],["animate",1],["key",1,6,60,2],["key",1,7,70,2]]);
});
test("reject same-count selection drift and unsupported easing without changing project",async()=>{
 const x=mock({latest:99,keyMode:0});const r=await E.catalog(x.ppro);
 await assert.rejects(E.apply(x.ppro,r[0]),/sélection/);
 await assert.rejects(E.capture(x.ppro,x.first,x.template,"Bezier test"),/courbe/);
 assert.equal(x.history.length,0);
});
test("preset JSON validation rejects forged kinds, invalid rows and oversized keys",()=>{
 const fixture={id:"p:test",name:"Test",matchName:"fixture",params:[{index:0,value:true}],kind:"video"};
 assert.equal(E.loadPresets(JSON.stringify({version:1,presets:[fixture]}))[0].kind,"preset");
 assert.throws(()=>E.loadPresets(JSON.stringify({version:1,presets:[{...fixture,params:[{index:-1,value:true}]}]})));
 assert.throws(()=>E.loadPresets(JSON.stringify({version:1,presets:[fixture,fixture]})));
});
