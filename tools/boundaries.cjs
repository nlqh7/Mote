const assert=require('node:assert/strict')
const M=require('./load.cjs')
function run(seq,interval,hz=120){
 const c=new M.Follower(100,100);let n=0,last=0,rev=null,firstReverse=null,angle
 for(let i=0;i<3*hz;i++){
  if(n<seq.length&&i>=Math.round(interval*n*hz/1000)){
   const d=seq[n++]
   if(d<0&&firstReverse===null)firstReverse=i
   last=i;angle=c.action?.wheel?.phase*360||0
   c.play('roll',Math.sign(d),d)
  }
  c.update(1/hz)
  if(!c.action)return [Math.round((i+1-last)*1000/hz),Math.round(angle),rev]
  const w=c.action.wheel
  if(w.dir<0&&w.velocity< -1/6&&rev===null)rev=Math.round((i+1-firstReverse)*1000/hz)
 }
}
const cases=[[[120],1],[Array(8).fill(120),75],[[120,120,120,120,-120,-120,-120,-120,-120],60],[Array(10).fill(12),40]]

for(const hz of [60,120,144]){
  const [single,rapid,reverse,fine]=cases.map(a=>run(...a,hz))
  console.log({hz,single,rapid,reverse,fine})
  assert.ok(single[0]>=395&&single[0]<=465)
  assert.ok(reverse[0]>=350&&reverse[0]<=440&&reverse[2]>0&&reverse[2]<=58)
  assert.ok(rapid[1]>295&&rapid[1]<360&&fine[1]>100&&fine[1]<148)
}
const cat=new M.Follower(0,0)
cat.vocalize(1)
let previous=0
for(let i=0;i<40;i++){
  const p=cat.update(1/120)
  assert.ok(p.bubble>=previous&&p.bubble-previous<.085)
  if(i===12)assert.ok(p.bubble>0&&p.bubble<.9)
  previous=p.bubble
}
assert.ok(previous>.99)
for(let i=0;i<100;i++){
  cat.vocalize(.05)
  cat.update(1/60)
  assert.equal(cat.kind,'meow')
}
assert.ok(cat.pose.mouth<.43&&cat.pose.bubble<.69)
for(let i=0;i<75;i++)cat.update(1/60)
assert.notEqual(cat.kind,'meow')
console.log('Meow entrance, sustained level and release passed')
