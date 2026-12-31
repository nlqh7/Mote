const {Tile}=require('../render.cjs')
const assert=require('node:assert/strict')
for(const soft of [0,1]){
 const tile=new Tile()
 let down=0, released=0, roll=0, hits=[], prev={}, sleep=0
 for(let i=0;i<460;i++){
  const press=({1:1,10:1,44:2,78:4,125:1})[i]||0
  const f=tile.draw([i>125&&i<160?400+i-125:400,200,1/60,press,i>=125&&i<156?1:0,i==175?120:0,40,1,soft,0,0,i])
  const kind=f.toString('ascii',32,32+f.readInt32LE(28)), held=f.readInt32LE(24), hit=f[47]
  if(hit&&!prev.hit)hits.push([kind,i])
  if(held&&!prev.held)down++
  if(!held&&prev.held)released++
  if(kind==='roll'&&prev.kind!==kind)roll++
  if(kind==='sleep')sleep++
  assert.ok(!held||!hit)
  prev={kind,hit,held}
 }
 assert.deepEqual(hits.map(h=>h[0]),['pawLeft','pawLeft','pawRight','pawBoth'])
 assert.ok(hits[0][1]>1&&hits[2][1]>44&&hits[3][1]>78)
 assert.ok(down===1&&released===1&&roll===1&&sleep>0)
 console.log({soft,hits,down,released,roll,sleep})
}

// Replay left-button volume drags through the actual Tile, including a late
// start after the renderer has already mistaken it for a file drag.
for(const soft of [0,1])for(const start of [0,27]){
 const tile=new Tile()
 let shown=0, held=0, first=-1
 for(let i=0;i<110;i++){
  const level=i>=start&&i<90&&(i-start)%5===0?.65:-1
  const f=tile.draw([400+i*2,200,.01,i===0?1:0,i<90?1:0,0,64,1,soft,soft,0,i,level])
  const p=tile.cat.pose,face=Math.sin(tile.cat.yaw+(p.headYaw||0))
  const visible=p.fx==='meow'&&p.mouth>.035&&p.bubble>.12&&face>.12&&!tile.held
  assert.equal(!!(f[47]&2),visible)
  if(i>=start&&tile.held)held++
  if(visible){shown++;if(first<0)first=i-start}
 }
 assert.equal(held,0)
 assert.ok(first>=0&&first<20&&shown>50)
 console.log('volume drag',{soft,start,first,shown})
}

const slider=new Tile()
for(let i=0;i<148;i++){
 const f=slider.draw([200+i,180,.01,i===0?1:0,i<120?1:0,0,64,1,0,0,0,i,i===1?.78:-1])
 if(i>25&&i<120)assert.ok(f[47]&2,'long slider drag retains visible face between volume updates')
}
