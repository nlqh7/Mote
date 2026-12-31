const M=require('./load.cjs')
const assert=require('node:assert/strict')
for(const v of [5,25,45,60,100,150,240,300]){
  const cat=new M.Follower(0,0,Math.PI)
  let total=0,land=0,air=0,maxDrift=0
  const old=[]
  for(let i=0;i<480;i++){
    cat.aim(25+v*i/60,0)
    cat.update(1/60)
    if(i<60)continue
    let down=0
    for(let j=0;j<4;j++){
      const f=cat.feet[j],z=cat.pose.legs[j].pad[2]
      if(z<7.1){
        down++
        if(old[j]?.z<7.1)maxDrift=Math.max(maxDrift,Math.abs(f.x-old[j].x))
      }
      old[j]={x:f.x,z}
    }
    if(!down)air++
    total++;land+=down
    const t=cat.pose.tail
    for(let j=1;j<t.length;j++){
      const length=Math.hypot(...t[j].map((x,k)=>x-t[j-1][k]))
      assert.ok(Math.abs(length-4.02)<1e-6)
    }
  }
  console.log('px/s',v,'mean grounded paws',land/total,'air fraction',air/total,'max dx',maxDrift)
  assert.equal(cat.jumps,0)
  assert.ok(maxDrift<.01)
  assert.ok(land/total>.6)
}
const cat=new M.Follower(100,205,0)
cat.aim(80,205)
cat.update(1/60)
cat.aim(760,205)
let peak=0,close
for(let i=1;i<=30;i++){
  const {x,y}=cat
  cat.update(1/60)
  peak=Math.max(peak,Math.hypot(cat.x-x,cat.y-y))
  if(Math.hypot(cat.x-760,cat.y-205)<40)close??=i/60
}
console.log('isolated step', {peak,close})
assert.ok(close<=.30 && peak<120)
assert.equal(cat.jumps,0)
for(let i=0;i<120;i++)cat.update(1/60)
assert.ok(cat.speed<.01)
assert.equal(cat.contacts,4)

for(const [v,angle] of [[600,0],[900,0],[1400,0],[600,Math.PI/2],[900,-.8],[120,0]]){
  for(const hz of [30,60,120]){
    const yaw=Math.PI-Math.atan2(Math.sin(angle)/.37461,Math.cos(angle))
    const c=new M.Follower(0,0,yaw)
    let peak=0
    for(let i=1;i<=2*hz;i++){
      const d=25+v*Math.min(i/hz,2-i/hz),{x,y}=c
      c.aim(d*Math.cos(angle),d*Math.sin(angle));c.update(1/hz)
      peak=Math.max(peak,Math.hypot(c.x-x,c.y-y))
      assert.ok(Number.isFinite(c.pose.head[0]))
      assert.ok(Math.abs(c.yaw-yaw)<.4 || i>hz)
    }
    if(hz===60)console.log({v,angle,peak})
    assert.ok(peak<(v+300)/hz)
    assert.ok(Math.cos(c.yaw-yaw)<-.94)
    for(let k=0;k<hz*5;k++)c.update(1/hz)
    assert.equal(c.kind,'sleep')
    assert.equal(c.contacts,4)
    c.aim(c.goal.x+4,c.goal.y);c.update(.015)
    assert.equal(c.kind,'wake')
    c.aim(c.goal.x+100,c.goal.y);c.update(.03)
    assert.notEqual(c.kind,'wake')
  }
}
