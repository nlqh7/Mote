const assert=require('node:assert/strict')
const M=require('./load.cjs')
const catAt=yaw=>{
  const c=new M.Follower(150,200,yaw)
  c.aim(150-19.1*Math.cos(yaw),200+19.1*.37461*Math.sin(yaw))
  return c
}
let trials=0,maxError=0
for(const hz of [30,60,120]){
  const dt=1/hz
  for(let j=0;j<8;j++)for(const paw of ['pawLeft','pawRight','pawBoth']){
    const c=catAt(j*M.tau/8)
    c.play(paw)
    let hit=false
    for(let i=0;i<hz*.6;i++){
      c.update(dt)
      if(c.phase<.47||c.phase>.55||!c.strikePoint())continue
      const {x,y}=c.strikePoint()
      maxError=Math.max(maxError,Math.hypot(x-c.goal.x,y-c.goal.y))
      hit=true
    }
    assert.ok(hit,paw+' '+j+' '+hz)
    trials++
  }
  const c=catAt(.89)
  c.play('pawLeft')
  const hits=new Set()
  for(let i=0;i<hz;i++){
    if(i===Math.round(hz*.12))c.play('pawLeft')
    c.update(dt)
    if(c.strikePoint())hits.add(c.action)
  }
  assert.equal(hits.size,2)
  c.update(4)
  assert.equal(c.kind,'sleep')
  c.aim(c.goal.x+4,c.goal.y)
  c.update(.05)
  assert.equal(c.kind,'wake')
  for(let j=0;j<6;j++){
    c.aim(c.goal.x+3,c.goal.y)
    c.update(dt)
  }
  assert.notEqual(c.kind,'wake')
  c.aim(810,220)
  c.play('pawRight')
  let arrived=false
  for(let i=0;i<hz;i++){
    c.update(dt)
    if(c.strikePoint()){
      assert.ok(Math.hypot(c.x-810,c.y-220)<30)
      arrived=true
    }
  }
  assert.ok(arrived)
  c.play('roll',1)
  c.update(.49)
  assert.ok(c.pose.somersault>Math.PI)
  c.play('roll',-1)
  c.update(.38)
  assert.ok(c.pose.somersault<-1)
  c.aim(180,300);c.update(.22)
  assert.ok(!c.pose.somersault)
  for(const [amp,expected] of [[6,undefined],[19,'purr360'],[46,'spinFall']]){
    const k=new M.Follower(0,0)
    for(let i=0;i<hz*1.25&&!k.action;i++){
      k.aim(amp*Math.sin(i*dt*24),0)
      k.update(dt)
    }
    assert.equal(k.action?.kind,expected)
  }
  const idle=new M.Follower(0,0)
  idle.update(2.34)
  assert.ok(idle.pose.blink>.95)
  idle.update(.27)
  assert.equal(idle.pose.blink,0)
}
// A small viewport can arrive between lift and touchdown, even on a
// short frame. Compare local joint coordinates with the untranslated cat.
const pair=[0,1].map(()=>new M.Follower(240,375,.88))
for(const c of pair){
  c.aim(183,352);c.play('pawLeft')
  for(let i=0;i<21;i++)c.update(.05)
  c.goal=null
}
assert.ok(pair[0].feet.some(f=>f.step))
pair[1].reframe(145,122)
for(let i=0;i<20;i++){
  const [a,b]=pair.map(c=>c.update(.006))
  a.legs.forEach((l,j)=>l.pad.forEach((v,k)=>assert.ok(Math.abs(v-b.legs[j].pad[k])<1e-6)))
}
console.log({trials,maxError})
assert.ok(maxError<.1)
