// Local diagnostics, enabled by tools/preview.cjs --record and /?record.
// Only timing and movement measurements, no images or global input.
(() => {
  const stage=document.getElementById('play'),point=document.getElementById('point')
  const status=document.createElement('output')
  status.style='position:fixed;top:74px;z-index:8;left:50%;transform:translateX(-50%);pointer-events:none'
  document.body.append(status)
  if(new URLSearchParams(location.search).has('bench')){
    const cat=new Mote.Follower(640,360),ink=new Mote.Ink(70)
    const ctx=document.createElement('canvas').getContext('2d')
    ctx.canvas.width=1280;ctx.canvas.height=720
    const costs=[]
    for(let i=0;i<840;i++){
      const t=i/60,begin=performance.now()
      if(t<9)cat.aim(640+440*Math.sin(t*t*.39),360+135*Math.sin(t*1.63))
      const x=cat.x,y=cat.y
      cat.update(1/60)
      ctx.clearRect(x-60,y-65,120,90)
      ink.draw(ctx,cat.pose,cat.yaw,cat.x,cat.y,40)
      if(i>=120)costs.push(performance.now()-begin)
    }
    costs.sort((a,b)=>a-b)
    status.textContent='离屏计算 720 次 · P95 '+costs[Math.floor(.95*costs.length)].toFixed(2)+' ms'
    return
  }
  const frames=[],events=[]
  let start=0,done=false,last=[0,0]
  status.textContent='点击画布开始测量，再点一次结束'
  stage.addEventListener('pointermove',e=>{
    last=[e.clientX,e.clientY]
    if(start&&!done)events.push({t:performance.now()-start,p:last,trusted:e.isTrusted,type:e.pointerType})
  })
  window.moteSample=({cat,cost,x,y,size,mode})=>{
    if(!start||done||size!==40||mode!=='follow')return
    const p=cat.pose
    frames.push({t:performance.now()-start,p:last,x,y,cost,speed:cat.speed,run:cat.run,move:cat.move,
      kind:cat.kind,phase:cat.phase,yaw:cat.yaw,jumps:cat.jumps,contacts:cat.contacts,blink:p.blink,tip:p.tail.at(-1),
      dot:Number(point.style.opacity),tracked:document.body.classList.contains('tracking')})
    if(frames.length>=6000)finish()
  }
  async function finish(){
    done=true
    const sorted=frames.map(f=>f.cost).sort((a,b)=>a-b)
    const r=await fetch('/capture',{method:'POST',body:JSON.stringify({events,frames,
      dpr:devicePixelRatio,w:innerWidth,h:innerHeight,ua:navigator.userAgent})})
    status.textContent=r.ok?'已测量 '+frames.length+' 帧 · '+events.length+' 事件 · p95 '+(sorted[Math.floor(.95*sorted.length)]||0).toFixed(2)+' ms':'测量失败'
  }
  stage.addEventListener('click',e=>{
    if(done||e.target!==stage)return
    if(start){finish();return}
    start=performance.now();last=[e.clientX,e.clientY];status.textContent='测量中 · 点击结束'
  })
})()
