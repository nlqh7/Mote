const M=require('./load.cjs'),{createCanvas}=require('@napi-rs/canvas')
const ctx=createCanvas(300,200).getContext('2d')
const soft=process.argv.includes('--softstep')
for(const resolution of [70,114]) {
  const ink=new M.Ink(resolution);ink.soft=soft
  for(const kind of ['idle','walk','run']){
    let holes=0,split=0,largest=0,drift=0,last
    for(let i=0;i<360;i++){
      const p=M.pose(kind,i/360)
      ctx.clearRect(0,0,300,200)
      ink.draw(ctx,p,kind==='idle'?i*M.tau/360:0,150,145,100)
      if(ink.areas.filter(a=>a>0).length!==1)split++
      if(ink.areas.some(a=>a<0))holes++
      largest=Math.max(largest,-Math.min(...ink.areas))
      p.legs.forEach((l,j)=>{
        if(last && !l.air && !last[j].air)
          drift=Math.max(drift,Math.abs(l.pad[0]-last[j].pad[0]-M.strides[kind]/360))
      })
      last=p.legs
    }
    console.log({resolution,kind,split,holes,largest,drift})
    if(split||drift>1e-6)process.exitCode=1
  }
}

const ink=new M.Ink(70);ink.soft=soft
let tested=0,splits=0
function check(p,yaw){
  ctx.clearRect(0,0,300,200)
  ink.draw(ctx,p,yaw,150,145,40)
  if(ink.areas.filter(x=>x>0).length!==1){
    if(splits<6)console.log('split',tested,ink.areas)
    splits++
  }
  tested++
}
for(const kind in M.periods)for(let n=0;n<160;n++){
  const yaw=M.tau*(n%11)/11
  check(M.clip(kind,n/160,yaw),yaw)
}
const follower=new M.Follower(0,0)
for(let i=0;i<1250;i++){
  if(i<950)follower.aim(320*Math.cos(i*.041),190*Math.sin(i*.072))
  if(i%97===32)follower.play(Object.keys(M.periods)[3+Math.floor(i/97)%13])
  check(follower.update(1/60),follower.yaw)
}
console.log({tested,splits})
if(splits)process.exitCode=1
