// Run with node CheckAfterEffects.cjs <exported Blank_link.jsx>.
// Exercise both matte APIs against a narrow assertion harness. This is not an Adobe renderer.
const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm'),assert=require('node:assert/strict')
const script=path.resolve(process.argv[2])
const code=new vm.Script(fs.readFileSync(script,'utf8'),{filename:script})
for(const modern of [true,false]){
  const comps=[],imports=[]
  let undo=0,opened=false
  class File {
    constructor(file){this.fsName=file;this.parent={fsName:path.dirname(file)};this.exists=fs.existsSync(file)}
  }
  class ImportOptions {constructor(file){this.file=file}}
  function layer(comp,source) {
    const keys={}
    const object={source, keys,
      property(group){
        assert.equal(group,'ADBE Transform Group')
        return {property(name){return {setValuesAtTimes(times,values) {
          assert.equal(times.length,115)
          assert.equal(values.length,times.length)
          assert.equal(times[0],0)
          assert.equal(times.at(-1),1.9)
          assert(values.flat().every(Number.isFinite))
          if(name==='ADBE Opacity')assert(values.every(v=>v>=0 && v<=100))
          if(name==='ADBE Scale')assert(values.flat().every(v=>v>0))
          keys[name]=values
        }}}}
      }}
    if(modern)object.setTrackMatte=(m,t)=>{object.trackMatteType=t;assert.equal(m.name,'Sweep')}
    comp.order.push(object)
    return object
  }
  const project={items:{
    addFolder(name){return {name}},
    addComp(name,w,h,par,len,fps){
      assert.equal(len,1.9);assert.equal(fps,60);assert.equal(par,1)
      const comp={name,w,h,order:[],openInViewer(){opened=true}}
      comp.layers={add(s){return layer(comp,s)},addSolid(){return layer(comp,{width:w,height:h})}}
      comps.push(comp)
      return comp
    }},
    importFile(opt){
      assert.equal(opt.sequence,false)
      const b=fs.readFileSync(opt.file.fsName)
      assert.equal(b.toString('ascii',1,4),'PNG')
      imports.push(opt.file.fsName)
      return {width:b.readUInt32BE(16),height:b.readUInt32BE(20)}
    }
  }
  const app={project,beginUndoGroup(){undo++},endUndoGroup(){undo--}}
  code.runInNewContext({File,ImportOptions,app,$:{fileName:script},TrackMatteType:{ALPHA:1}},{timeout:2000})
  assert.equal(undo,0)
  assert.equal(imports.length,8)
  assert(opened)
  assert.deepEqual(comps.map(c=>[c.w,c.h]),[[1152,764],[1920,1080]])
  for(const comp of comps){
    assert.deepEqual(comp.order.slice(1).map(l=>l.name),['Halo','Back','Stem','Weave','Beam','Sweep','Glint','Word'])
    assert.equal(comp.order[5].trackMatteType,1)
    assert.equal(comp.order[6].enabled,false)
    assert.equal(comp.order[0].keys['ADBE Opacity'].at(-1),comp.w===1152?0:100)
  }
  console.log('OK: timeline, layer files, alpha matte, 2 scenes, 115 key times, '+(modern?'new':'legacy')+' API simulation.')
}
