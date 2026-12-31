// Offline contact sheets for the two in-tree models. No web captures.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os')
const M=require('./load.cjs'),{createCanvas}=require('@napi-rs/canvas')
const out=process.argv[2]||path.join(os.tmpdir(),'mote-review')
fs.mkdirSync(out,{recursive:true})
function board(name,groups,size,cols){
  const cw=Math.ceil(size*1.96),ch=Math.ceil(size*1.54),left=93
  const count=groups.reduce((n,[,num])=>n+Math.ceil(num/cols)*2,0)
  const canvas=createCanvas(left+cw*cols,18+ch*count),ctx=canvas.getContext('2d')
  const ink=new M.Ink(size<=48?70:114)
  ctx.fillStyle='#eaeaea';ctx.fillRect(0,0,canvas.width,canvas.height)
  let y=9
  for(const [kind,n] of groups){
    for(let start=0;start<n;start+=cols){
      for(const soft of [false,true]){
        ink.soft=soft
        ctx.fillStyle='#343435';ctx.font='bold 13px Arial'
        ctx.fillText(soft?'SoftStep':'05',11,y+ch*.47)
        ctx.font='12px Arial'
        ctx.fillText(kind+' '+(start+1)+'–'+Math.min(n,start+cols),11,y+ch*.47+15)
        for(let i=start;i<Math.min(n,start+cols);i++){
          const views=kind==='views',angle=views?M.tau*i/n:0
          const p=M.clip(views?'idle':kind,views?0:i/n,angle)
          ink.draw(ctx,p,angle,left+cw*(i-start+.46),y+ch*.814,size)
        }
        y+=ch
      }
      ctx.fillStyle='#d6d6d6';ctx.fillRect(10,y-1,canvas.width-20,1)
    }
  }
  fs.writeFileSync(path.join(out,name+'.png'),canvas.toBuffer('image/png'))
}
board('cycles-40',[['views',8],['idle',32],['walk',16],['run',12]],40,8)
board('gaits',[['walk',16],['run',12]],80,8)
board('views',[['views',8]],144,4)
