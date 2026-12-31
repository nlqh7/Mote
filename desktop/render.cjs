'use strict'
const fs = require('node:fs')
const path = require('node:path')
const {createCanvas} = require('@napi-rs/canvas')
const Mote = Function(['pose','ink','follow','softstep-data','softstep']
  .map(n=>fs.readFileSync(path.join(__dirname,'engine',n+'.js'),'utf8')).join('\n')+'\nreturn Mote')()

// Optional local x64 vector kernel. Scalar fallback keeps the same float grid.
if (process.env.MOTE_AVX2==='1') {
  const roundField=require('./blur.node')
  Mote.Ink.prototype.round=function(){
    roundField(this.field,this.filtered,this.w,Math.max(2,Math.round(4.3*this.s*this.s)))
  }
}
const upload=process.env.MOTE_TILE ? require('./pixels.node') : null
class Tile {
  draw(input) {
    let [x,y,dt,press,buttons,wheel,cssSize,scale,soft,ginger,reset,seq]=input
    const meowLevel=input.length>12?input[12]:-1
    const size=Math.round(cssSize*scale)
    if(size<20 || size>384)throw Error('invalid size')
    if(!this.cat || reset || this.size!==size){
      this.size=size
      this.ax=Math.floor(size*1.65); this.ay=Math.floor(size*1.7)
      this.c=createCanvas(Math.ceil(size*3.3),Math.ceil(size*2.48))
      this.ctx=this.c.getContext('2d')
      this.cat=new Mote.Follower(x*40/size+19,y*40/size,0)
      this.ink=new Mote.Ink(size<=48?70:114)
      this.volumeDrag=false; this.held=false; this.heldTime=0; this.downX=x; this.downY=y
      this.packet=Buffer.alloc(48+(upload?0:this.c.width*this.c.height*4))
      this.dest=new Uint32Array(this.packet.buffer,this.packet.byteOffset+48)
    }
    const {cat,ink,c,ctx,ax,ay,packet,dest}=this
    ink.soft=!!soft&&!!Mote.skinSoftStep;ink.ginger=!!ginger
    const u=40/size
    dt=Math.max(.001,Math.min(.05,dt))
    cat.unitCss=cssSize/40
    if(this.volumeDrag&&(buttons&1)&&!(press&1)&&cat.action?.kind==='meow'){
      // Keep the expression alive between sparse mixer callbacks on long drags.
      cat.vocalize(cat.action.loud)
    }
    cat.aim(x*u,y*u)
    // A left-button drag is only a provisional grip. A master-volume event
    // identifies a volume slider; retain that decision until pointer-up.
    if(!(buttons&1)||press&1)this.volumeDrag=false
    if(meowLevel>=0&&(buttons&1)){
      this.volumeDrag=true
      if(this.held){this.held=false;cat.dropGrip()}
      if(cat.action?.kind==='pawLeft')cat.action=null
    }
    if(press&1){
      this.downX=x;this.downY=y;this.heldTime=0
      if(!this.volumeDrag)cat.play('pawLeft')
    }
    if(press&2)cat.play('pawRight')
    if(press&4)cat.play('pawBoth')
    if(wheel&&meowLevel<0)cat.play('roll',Math.sign(wheel),wheel)
    // Volume key impulses (queued in press, never in held buttons): loud up, soft down, medium mute.
    if(press&8)cat.vocalize(1)
    if(press&16)cat.vocalize(0.2)
    if(press&32)cat.vocalize(0.45)
    // Continuous loudness from post-change system master volume (-1 = none, 0..1 = loudness level).
    if(meowLevel>=0)cat.vocalize(meowLevel)
    if((buttons&1)&&!this.volumeDrag){
      this.heldTime+=dt
      if((this.heldTime>.18&&Math.hypot(x-this.downX,y-this.downY)>7*scale)||this.held){
        this.held=true;cat.grasp(x*u,y*u,4*u,'file',true)
      }
    }else{
      this.heldTime=0
      if(this.held){this.held=false;cat.dropGrip();cat.aim(x*u,y*u)}
    }
    const begin=performance.now(),p=cat.update(dt)
    ctx.clearRect(0,0,c.width,c.height)
    ink.draw(ctx,p,cat.yaw,ax,ay,size)
    // Skia raw pixels are already premultiplied. Only swap red and blue.
    if(upload)upload(c.data())
    else {
    const raw=c.data(),src=new Uint32Array(raw.buffer,raw.byteOffset,raw.length/4)
    if(src.length!==dest.length)throw Error('invalid stride')
    for(let i=0;i<src.length;i++){
      const pixel=src[i]
      dest[i]=(pixel&0xff00ff00)|((pixel>>>16)&255)|((pixel&255)<<16)
    }
    }
    const kind=cat.action?.kind||cat.kind
    const values=[seq,Math.round(cat.x/u-ax),Math.round(cat.y/u-ay),c.width,c.height,
      Math.round((performance.now()-begin)*1000),this.held?1:0,kind.length]
    values.forEach((n,i)=>packet.writeInt32LE(n,i*4))
    if(kind.length>15)throw Error('invalid state')
    packet.write(kind,32,'ascii')
    // Final padding byte in the 48-byte frame header. Use the displayed pose,
    // not pointer-down: an approaching or interrupted cat has not landed a paw.
    packet[47]=(cat.kind.startsWith('paw') && p.hit>.02 && !this.held ? 1 : 0) | (p.fx==='meow' && p.mouth>.035 && p.bubble>.12 && Math.sin(cat.yaw+(p.headYaw||0))>.12 && !this.held ? 2 : 0)
    return packet
  }
}
module.exports={Tile,Mote}
if(require.main===module){
  const tile=new Tile()
  // One request in flight. The next request acknowledges the whole previous tile.
  const lines=require('node:readline').createInterface({input:process.stdin})
  lines.on('line',line=>{
    const a=line.split(' ').map(Number)
    if((a.length!==12&&a.length!==13)||!a.every(Number.isFinite))throw Error('invalid request')
    process.stdout.write(tile.draw(a))
  })
  process.stdout.write('MOT5')
}
