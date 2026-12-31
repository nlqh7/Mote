// Mote runs from local files as well as the loopback preview.
;(() => {
  const $=id=>document.getElementById(id)
  const el=(tag,host,cls)=>{
    const node=document.createElement(tag)
    if(cls)node.className=cls
    host.append(node)
    return node
  }
  const choice=(host,text,fn)=>{
    const b=el('button',host);b.textContent=text;b.onclick=fn
    return b
  }
  const pressed=(node,on)=>node.setAttribute('aria-pressed',String(on))
  const icon=(button,playing,what='')=>{
    button.setAttribute('aria-label',(playing?'Pause':'Play')+what)
    button.innerHTML='<svg width="16" height="16" viewBox="0 0 16 16" fill="currentColor"><path d="'+
      (playing?'M3 1h4v14H3zm6 0h4v14H9z':'M3 1v14l12-7z')+'"/></svg>'
  }
  const head=(ginger=false)=>`<svg viewBox="0 0 44 44" fill="none" aria-hidden="true">
    <path fill="${ginger?'#f39138':'#09090e'}" stroke="#faf9f3" stroke-width="2.2" d="M4 24Q2 11 6 4Q8 0 18 12Q22 11 26 12Q36 1 38 5Q41 13 39 24Q40 38 22 40Q4 39 4 24Z"/>
    ${ginger?'<path fill="#b95b22" d="M16 13l3 7-1-8m2 0 2 9 2-9m2 0-1 8 4-7"/>' : ''}
    <g fill="#0c0a0b" stroke="${ginger?'#fff4cc':'#ffca48'}" stroke-width="2.1"><ellipse cx="15" cy="26" rx="3.6" ry="4.2"/><ellipse cx="29" cy="26" rx="3.6" ry="4.2"/></g>
    </svg>`
  $('mark').innerHTML=head()
  const mini=new Mote.Ink(70),ink=new Mote.Ink(114)
  function surface(canvas,limit=2){
    const w=canvas.clientWidth,h=canvas.clientHeight,r=Math.min(devicePixelRatio,limit)
    const a=Math.round(w*r),b=Math.round(h*r)
    if(!w||!h)return
    if(canvas.width!==a)canvas.width=a
    if(canvas.height!==b)canvas.height=b
    const ctx=canvas.getContext('2d')
    ctx.setTransform(a/w,0,0,b/h,0,0)
    return {ctx,w,h}
  }
  function oval(ctx,x,y,rx,ry,color){
    ctx.fillStyle=color;ctx.beginPath();ctx.ellipse(x,y,rx,ry,0,0,Mote.tau);ctx.fill()
  }
  const gold='#ebb539'
  const smallScreen=()=>Math.min(innerWidth,innerHeight)<560
  let page,paused=false,last=0,handle,ginger=false
  try{ginger=localStorage.getItem('mote-coat')==='ginger'}catch{}
  function chooseCoat(next){
    ginger=ink.ginger=mini.ginger=next
    for(const node of document.querySelectorAll('.coat'))pressed(node,(node.dataset.coat==='ginger')===ginger)
    try{localStorage.setItem('mote-coat',ginger?'ginger':'black')}catch{}
    if(page==='sheet')sheet.refresh()
    if(page==='play')dock.refresh()
    if(page)draw(0)
  }
  for(const b of document.querySelectorAll('.coat')){
    b.innerHTML=head(b.dataset.coat==='ginger')
    b.onclick=()=>chooseCoat(b.dataset.coat==='ginger')
  }
  chooseCoat(ginger)

  const clips=[
    ['idle','Idle',32,true],['walk','Walk',16,true],['run','Run',12,true],
    ['sit','Sit',32,true],['loading','Loading',32,true],['lieDown','Lie down',32],
    ['sleep','Sleep',32,true],['wake','Wake up',42],['pawLeft','Left paw',16],
    ['pawRight','Right paw',16],['pawBoth','Both paws',20],['spinFall','Spin and fall',48],
    ['purr360','Purr and turn',40],['stretch','Stretch',24,true],['meow','Meow',28],['roll','Roll',24,true]
  ].map(([id,name,n,loop])=>({id,name,n,loop,seconds:Mote.periods[id]}))
  function createSheet(){
    const scrub=$('scrub'),view=$('view')
    let clip=clips[1],angle=0,bones=false,playing=true,rate=1,phase=0,frame=0
    const dirs=[],rates=[],strips=[]
    let shown=null,shownFrame=-1,shownSlot=-1,visibleMain=true
    const timeAt=(k,i)=>i/(k.loop?k.n:k.n-1)
    function status(){
      for(const k of clips)pressed(k.button,k===clip)
      for(const [b,a] of dirs)pressed(b,a===angle)
      for(const [b,v] of rates)pressed(b,rate===v)
      pressed($('bones'),bones)
      $('bones').textContent=bones?'Hide bones':'Show bones'
      icon($('pause'),playing)
      scrub.max=clip.n-1
    }
    function position(row,node,slot){
      node.style.left=((slot%row.cols+.5)*row.cw)+'px'
      node.style.top=((Math.floor(slot/row.cols)+.79)*row.ch)+'px'
      node.style.width=row.cw*.76+'px';node.style.height=row.cw*.25+'px'
    }
    function main(dt=0){
      if(page!=='sheet')return
      if(playing&&dt)phase=Mote.cycle(phase+dt*rate/clip.seconds)
      frame=clip.loop?Math.min(clip.n-1,Math.floor(phase*clip.n+1e-8)):Math.round(phase*(clip.n-1))
      // Frame labels and thumbnails are discrete; the playing cat isn't.
      if(shown!==clip||shownFrame!==frame){
        const row=clip.row
        scrub.value=frame
        $('count').textContent='Frame '+(frame+1)+' of '+clip.n
        let slot=0
        row.frames.forEach((f,i)=>{if(f<=frame)slot=i})
        if(shown!==clip||shownSlot!==slot){
          if(shown&&shown!==clip)shown.row.now.hidden=true
          row.now.hidden=false
          if(row.cols)position(row,row.now,slot)
        }
        shown=clip;shownFrame=frame;shownSlot=slot
      }
      if(!visibleMain)return
      const {ctx,w,h}=surface(view)
      const s=Math.min(w/158,h/146),x=w/2,y=h*.79,r=66*s
      ctx.clearRect(0,0,w,h)
      oval(ctx,x,y,r,r*.375,document.documentElement.classList.contains('dark')?'#333339':'#e0e0dd')
      for(let i=0;i<8;i++){
        const a=i*Math.PI/4,active=a===angle
        oval(ctx,x-r*.90*Math.cos(a),y+r*.338*Math.sin(a),active?9:4,active?3.4:1.6,active?gold:'#bdbdba')
      }
      ink.draw(ctx,Mote.clip(clip.id,playing?phase:timeAt(clip,frame),angle),angle,x,y,s*86,bones)
    }
    function select(k,i=0,play=false){
      clip=k;frame=(i+k.n)%k.n;phase=timeAt(k,frame)
      playing=play;status();main()
    }
    function paint(row){
      if(!row.dirty||!row.visible||page!=='sheet')return
      const {ctx,w,h}=surface(row.canvas,1.5)
      if(row.next===0)ctx.clearRect(0,0,w,h)
      // Don't rasterize a full 16-thumbnail strip in one interactive frame.
      const until=performance.now()+2.5,k=row.k
      do{
        const i=row.next++,f=row.frames[i]
        const size=row.cw*(k.id==='run'?.6:k.id==='stretch'?.65:.74)
        const x=row.cw*(i%row.cols+.5),y=row.ch*(Math.floor(i/row.cols)+.78)
        mini.draw(ctx,Mote.clip(k.id,timeAt(k,f),angle),angle,x,y,size,bones)
      }while(row.next<row.frames.length&&performance.now()<until)
      row.dirty=row.next<row.frames.length
    }
    function refresh(){
      if(page!=='sheet')return
      const width=$('rows').clientWidth
      if(!width)return
      for(const row of strips){
        const {k}=row
        row.cols=width>=1100?16:width>=640?8:4
        const n=Math.min(k.n,width<640?8:16)
        row.cw=width/row.cols;row.ch=Math.round(row.cw*1.12)
        row.frames=Array.from({length:n},(_,i)=>k.loop?Math.floor(i*k.n/n):Math.round(i*(k.n-1)/(n-1)))
        row.canvas.style.height=Math.ceil(n/row.cols)*row.ch+'px'
        row.meta.textContent=(n===k.n?'':n+' of ')+k.n+' frames, '+k.seconds+' s'
        row.next=0;row.dirty=true;row.hover.hidden=true
      }
      shownFrame=-1;shownSlot=-1
      status();main()
    }
    const observer=new IntersectionObserver(list=>{
      for(const e of list)e.target.row.visible=e.isIntersecting
    },{rootMargin:'180px'})
    new IntersectionObserver(([entry])=>{
      visibleMain=entry.isIntersecting
      if(visibleMain&&page==='sheet')main()
    }).observe(view)
    for(const k of clips){
      k.button=choice($('clips'),k.name,()=>select(k,0,true))
      const group=el('section',$('rows')),title=el('h3',group)
      title.textContent=k.name
      const row=k.row={k,meta:el('span',title),frames:[],dirty:true,next:0}
      const box=el('div',group,'strip')
      row.now=el('i',box);row.hover=el('i',box,'hover')
      row.now.hidden=row.hover.hidden=true
      row.canvas=el('canvas',box);row.canvas.row=row
      row.canvas.setAttribute('aria-label',k.name+' frames')
      observer.observe(row.canvas);strips.push(row)
      function cell(e){
        return Math.floor(e.offsetX/row.cw)+row.cols*Math.floor(e.offsetY/row.ch)
      }
      row.canvas.onpointermove=e=>{
        const i=cell(e)
        row.hover.hidden=e.pointerType!=='mouse'||row.frames[i]==null
        if(!row.hover.hidden)position(row,row.hover,i)
      }
      row.canvas.onpointerleave=()=>row.hover.hidden=true
      row.canvas.onclick=e=>{
        const i=row.frames[cell(e)]
        if(i==null)return
        select(k,i);window.scrollTo({top:0,behavior:'instant'})
      }
    }
    for(const [i,v] of [7,6,5,0,null,4,1,2,3].entries()){
      if(v===null){el('i',$('dirs'));continue}
      const a=v*Math.PI/4
      const b=choice($('dirs'),'↖↑↗←·→↙↓↘'[i],()=>{angle=a;refresh()})
      b.ariaLabel='Facing '+['left','down left','down','down right','right','up right','up','up left'][v]
      dirs.push([b,a])
    }
    for(const v of [.25,.5,1])rates.push([choice($('rates'),v+'x',()=>{rate=v;status()}),v])
    $('bones').onclick=()=>{bones=!bones;refresh()}
    $('pause').onclick=()=>{
      playing=!playing
      if(!playing)phase=timeAt(clip,frame)
      status();main()
    }
    $('prev').onclick=()=>select(clip,frame-1)
    $('next').onclick=()=>select(clip,frame+1)
    scrub.oninput=()=>select(clip,+scrub.value)
    return {refresh,draw(dt){
      if(playing||!dt)main(dt)
      for(const row of strips){if(row.visible&&row.dirty){paint(row);break}}
    }}
  }
  const sheet=createSheet()
  let elapsed=0
  function hero(dt){
    elapsed+=dt
    const {ctx,w,h}=surface($('hero').firstElementChild)
    ctx.clearRect(0,0,w,h)
    const r=Math.min(w*.435,h*.55)
    oval(ctx,w*.5,h*.68,r,r*.375,gold)
    ink.draw(ctx,Mote.pose('idle',elapsed/4),.75+.07*Math.sin(elapsed*1.3),w*.50,h*.68,r*.97)
  }

  const canvas=$('stage'),point=$('point'),yarn=$('yarn'),file=$('file')
  const ctx=canvas.getContext('2d')
  let cat,size=100,mode=0,previous,mouse,dot=0,intro=0,empty=true
  let grab=null,controlPress=null,automatic=null,hideMeter,meterBack,volumePointer=null,level=50,hasOpened=false,selectedFile=null,menuOwner=null
  try{const saved=localStorage.getItem('mote-demo-volume');if(saved!=null&&Number.isFinite(+saved))level=Math.max(0,Math.min(100,+saved))}catch{}
  const meterBox=$('meter'),volume=$('volume')
  const options=['Auto','40 px','2×']
  const standard=()=>page==='sheet'?73:mode===1?40:(smallScreen()?112:100)*(mode===2?2:1)
  const ground=()=>$('moves').getBoundingClientRect().top-15
  const toUnit=v=>v*40/size
  const toScreen=v=>v*size/40
  function cursorOver(x,y){
    if(!cat)return
    // Let the hotspot reach header and edge controls; the body may clip at an edge.
    cat.aim(toUnit(Math.max(0,Math.min(innerWidth,x))),
      toUnit(Math.max(0,Math.min(innerHeight,y))))
  }
  function release(){
    controlPress=null
    document.body.classList.remove('tracking')
    if(cat){cat.goal=null;cat.anchor=null;cat.lastInput=-10}
    mouse=null;dot=0;point.style.opacity='0'
  }
  function viewport(reset=false){
    const scale=standard(),old=size
    size=scale
    surface(canvas)
    ctx.clearRect(0,0,innerWidth,innerHeight)
    previous=null
    if(page==='home')return
    if(reset||!cat||empty){
      cat=new Mote.Follower(toUnit(innerWidth*.5-24),toUnit(page==='play'?innerHeight*.54:104),.88)
      if(intro){cat.play('sit');cat.pose=Mote.clip('sit',0);cat.kind='sit'}
    }else{
      const x=Math.max(22,Math.min(toUnit(innerWidth)-22,cat.x*old/size))
      const y=Math.max(42,Math.min(toUnit(innerHeight)-8,cat.y*old/size))
      cat.reframe(x,y)
    }
    $('size').textContent=options[mode]
    if(page==='play'){
      file.style.left=innerWidth-(innerWidth<=760?39:60)+'px'
      file.style.top=document.querySelector('header').offsetHeight+54+'px'
      ball.scale=yarn.getBoundingClientRect().width/82
      ball.next=0;ball.struck=null
      ball.vx=ball.vy=0;moveYarn(innerWidth*.754,ground()*.79)
      dock.refresh();positionMeter()
    }else sheet.refresh()
  }
  function moveYarn(x,y){
    const b=ball
    const prev=b.x
    b.x=Math.max(40,Math.min(innerWidth-40,x))
    b.y=Math.max(88,Math.min(ground()-22,y))
    if(prev!=null)b.turn+=(b.x-prev)*2.7
    yarn.style.left=b.x+'px'
    yarn.style.top=b.y+'px'
    b.lines.setAttribute('transform','rotate('+b.turn+' 24 25)')
  }
  const ball={lines:yarn.querySelector('g'),vx:0,vy:0,turn:0,next:0}
  function roll(dt){
    const b=ball
    if(intro||grab||automatic?.id==='stretch')return
    const paw=cat.strikePoint(),attack=cat.kind.startsWith('paw')||cat.action?.approach
    const cx=b.x-17*b.scale,cy=b.y-4*b.scale
    const dx=cx-toScreen(paw?.x??cat.x),dy=cy-toScreen(paw?.y??cat.y)
    const contact=paw&&b.struck!==cat.action&&Math.hypot(dx,dy)<21*b.scale+size*.09
    const bump=!attack&&cat.speed>38&&Math.hypot(dx,dy)<size*.46+21*b.scale
    if(contact||cat.time>b.next&&bump){
      const speed=Math.min(460,(contact?300:160)+cat.speed*1.3)
      const u=dx-(contact?size*.32*Math.cos(cat.yaw):0)
      const v=dy+(contact?size*.17*Math.sin(cat.yaw):0)
      const d=Math.max(1,Math.hypot(u,v))
      b.vx=speed*u/d;b.vy=speed*v/d-36;b.next=cat.time+.55
      if(contact)b.struck=cat.action
    }
    if(Math.hypot(b.vx,b.vy)<2)return
    const x=b.x+b.vx*dt,y=b.y+b.vy*dt,decay=Math.exp(-dt*3.6)
    moveYarn(x,y)
    b.vx*=decay*(x===b.x?1:-.52)
    b.vy*=decay*(y===b.y?1:-.52)
  }
  function positionMeter(){
    const narrow=innerWidth<=760,top=document.querySelector('header').offsetHeight,bottom=ground()-16
    const height=Math.min(narrow?200:230,Math.max(72,bottom-top-28))
    Object.assign(meterBox.style,{left:(narrow?14:28)+'px',top:Math.round(top+(bottom-top-height)/2)+'px',width:(narrow?32:40)+'px',height:height+'px'})
  }
  function paintMeter(value){
    volume.value=Math.round(value);volume.setAttribute('aria-valuetext',Math.round(value)+'%')
    meterBox.style.setProperty('--meter-level',value/100)
    meterBox.classList.toggle('quiet',value<55)
    meterBox.classList.toggle('silent',value===0)
  }
  function closeMeter(){
    clearTimeout(hideMeter);clearTimeout(meterBack)
    if(volumePointer!=null&&volume.hasPointerCapture(volumePointer))volume.releasePointerCapture(volumePointer)
    volumePointer=null;meterBox.classList.remove('open','held');meterBox.setAttribute('aria-hidden','true');volume.disabled=true
  }
  function keepMeter(){
    clearTimeout(hideMeter)
    hideMeter=setTimeout(()=>{if(volumePointer==null)closeMeter()},1600)
  }
  function meter(value=level){
    if(page!=='play')return
    positionMeter();paintMeter(value);volume.disabled=false;meterBox.setAttribute('aria-hidden','false');meterBox.classList.add('open');keepMeter()
  }
  function previewMeter(){
    clearTimeout(meterBack)
    meter(level>80?level-20:level+20)
    meterBack=setTimeout(()=>meter(level),800)
  }
  function changeVolume(next){
    clearTimeout(meterBack)
    next=Math.max(0,Math.min(100,Math.round(next)))
    const changed=next!==level;level=next;meter(level)
    try{localStorage.setItem('mote-demo-volume',String(level))}catch{}
    if(changed&&!paused&&cat?.action?.kind!=='meow')cat?.play('meow')
  }
  function pointerVolume(y){
    const b=meterBox.getBoundingClientRect()
    changeVolume((b.bottom-y)/Math.max(1,b.height)*100)
  }
  function act(id){
    if(page!=='play'||paused)return
    if(intro){intro=Math.min(.75,intro);if(cat.action?.kind==='sit')cat.action=null}
    empty=false
    if(automatic?.id==='stretch')cat.dropGrip()
    automatic=null
    if(id==='walk'||id==='stretch'){
      const x=toScreen(cat.x),y=toScreen(cat.y)
      const dx=x>innerWidth*.5?-1:1
      automatic={id,x,y,dx,t:0}
      cat.action=null
      if(id==='stretch'){
        const rect=yarn.getBoundingClientRect()
        automatic.ball=[rect.left+rect.width*.5,rect.top+rect.height*.5]
        automatic.desiredX=automatic.ball[0];automatic.desiredY=automatic.ball[1]
      }
    }else{
      if(id==='lieDown'&&!cat.goal)cat.aim(cat.x-Math.cos(cat.yaw)*20.5,cat.y+Math.sin(cat.yaw)*7.68)
      if(id==='meow')previewMeter()
      if(id==='loading'&&cat.action?.kind==='loading'){cat.action=null;return}
      cat.play(id)
    }
  }
  function simulate(dt){
    if(!automatic)return
    const a=automatic
    a.t+=dt
    const y=Math.min(ground()-18,Math.max(145,a.y))
    if(a.id==='walk'){
      const x=a.x+a.dx*Math.min(160,size*1.6)*Mote.smooth(a.t/1.9)
      cursorOver(x,y)
      if(a.t>=1.9)automatic=null
    }else{
      const [u,v]=a.ball
      if(!a.held){
        holdYarn(a)
        if(a.attached||a.t>1.7){a.held=true;a.t=0}
        return
      }
      const q=Mote.smooth(a.t/1.25)
      const x=Mote.mix(u,innerWidth*(u>innerWidth*.5?.32:.68),q)
      const z=Mote.mix(v,y,q)-Math.sin(q*Math.PI)*60
      a.desiredX=x;a.desiredY=z;holdYarn(a)
      if(q===1&&a.t>1.47){cat.dropGrip();automatic=null}
    }
  }
  function createDock(){
    const specs=[
      ['walk','Move',.28],['pawLeft','Left click',.27],['pawRight','Right click',.27],
      ['pawBoth','Middle click',.27],['stretch','Drag yarn',.2],['loading','Load',.3],
      ['roll','Scroll',.23],['meow','Volume',.36],['purr360','Shake gently',.29],
      ['spinFall','Shake hard',.55],['sleep','Rest',.4]
    ]
    let hover,active
    const items=specs.map(([id,text,t])=>{
      const b=choice($('moves'),'',()=>act(id==='sleep'?'lieDown':id))
      const tile=el('canvas',b)
      el('span',b).textContent=text
      const item={id,b,tile,t}
      b.onpointerenter=()=>{hover=item}
      b.onpointerleave=()=>{hover=null;paint(item)}
      return item
    })
    function paint(item,at=item.t){
      if(page!=='play')return
      const s=surface(item.tile,1.5)
      if(!s)return
      const {ctx,w,h}=s
      ctx.clearRect(0,0,w,h)
      const selected=active===item
      pressed(item.b,selected)
      if(selected)oval(ctx,w*.5,h*.79,w*.43,w*.16,gold)
      const angle=item.id.startsWith('paw')?1.13:item.id==='spinFall'?.15:.77
      const p=Mote.clip(item.id,at,angle)
      const scale=['spinFall','pawBoth','walk','meow'].includes(item.id)?.64:.72
      mini.draw(ctx,p,angle,w*.5,h*.78,h*scale)
    }
    return {
      refresh(){items.forEach(i=>paint(i))},
      tick(dt){
        const kind=cat.grip?.active?'stretch':(({run:'walk',lieDown:'sleep',sit:'sleep',wake:'sleep'})[cat.kind]||cat.kind)
        const next=items.find(i=>i.id===kind)
        if(next!==active){
          const prev=active;active=next
          if(prev)paint(prev)
          if(next)paint(next)
        }
        if(hover)paint(hover,Mote.cycle(cat.time/Mote.periods[hover.id]))
      }
    }
  }
  const dock=createDock()
  function draw(dt,wall=dt){
    if(page==='home'){hero(dt);return}
    if(page==='sheet')sheet.draw(wall)
    const begin=performance.now()
    const tick=paused?0:dt
    if(previous)ctx.clearRect(...previous)
    if(intro&&tick){
      intro=Math.max(0,intro-wall)
      if(intro<=.75&&cat.action?.kind==='sit'){
        cat.action=null
        if(!mouse)cat.still=1.05
      }
      if(intro<=.75&&mouse)cursorOver(...mouse)
    }
    if(tick&&!intro&&empty&&!cat.goal&&!cat.action&&!window.moteSample){
      const seated=cat.kind==='sit'
      cat.aim(cat.x-Math.cos(cat.yaw)*19.1,cat.y+Math.sin(cat.yaw)*7.15)
      if(seated)cat.still=1.05
    }
    if(tick){
      simulate(tick)
      if(grab&&(grab.moved||performance.now()-grab.started>=180))holdObject()
    }
    const p=tick?cat.update(tick):cat.pose
    if(tick&&page==='play'){
      const holder=grab?.object===yarn&&grab.held?grab:automatic?.id==='stretch'?automatic:null
      if(holder?.attached)carryYarn(tick,holder,p)
    }
    let x=toScreen(cat.x),y=toScreen(cat.y),drawSize=size
    if(intro){
      const large=Math.max(size,Math.min(innerWidth*.44,(innerHeight-220)*.54,288))
      const weight=Mote.smooth(intro/.75)
      drawSize=Mote.mix(size,large,weight)
      x=Mote.mix(x,innerWidth*.47,weight)
      y=Mote.mix(y,(ground()+68)*.5+large*.546,weight)
    }
    previous=[Math.floor(x-drawSize*1.65),Math.floor(y-drawSize*1.7),Math.ceil(drawSize*3.3),Math.ceil(drawSize*2.48)]
    if(page==='play'||mouse||innerWidth>=760&&(scrollY<30||!empty))
      (drawSize<=48?mini:ink).draw(ctx,p,cat.yaw,x,y,drawSize)
    if(mouse){
      const distance=Math.hypot(mouse[0]-x,mouse[1]-y)
      const target=.58*Mote.smooth((distance-size*.6)/Math.max(12,size*.28))
      dot+=(target-dot)*(1-Math.exp(-tick/(target>dot?.03:.083)))
      point.style.opacity=dot<.006?'0':dot.toFixed(3)
    }
    if(page==='play'){if(tick)roll(tick);dock.tick(tick)}
    const cost=performance.now()-begin
    if(window.moteSample&&page==='play')window.moteSample({cat,canvas,dt,cost,mode:'follow',size,x,y})
  }
  function frame(t){
    const dt=last?Math.max(0,(t-last)/1000):0
    last=t
    draw(Math.min(.05,dt),dt)
    if(page==='sheet'||!paused)handle=requestAnimationFrame(frame)
  }
  function schedule(){
    cancelAnimationFrame(handle);last=0
    icon($('freeze'),!paused,' cursor')
    if(document.hidden)cancelGrab()
    if(paused||document.hidden)release()
    if(!document.hidden&&(page==='sheet'||!paused))handle=requestAnimationFrame(frame)
  }
  function change(){
    const initial=!page,retained=document.body.classList.contains('tracking')&&mouse?[...mouse]:null
    closeMeter()
    page=location.hash==='#sheet'?'sheet':['#play','#x'].includes(location.hash)||location.search.includes('record')?'play':'home'
    document.body.dataset.view=page
    for(const id of ['play','home','sheet'])$(id).hidden=id!==page
    for(const id of ['play','sheet']){
      const b=$(id+'Tab')
      b.textContent=id==='play'?(page==='home'?'Playground':'Play'):'Sprite sheet'
      if(page===id)b.setAttribute('aria-current','page')
      else b.removeAttribute('aria-current')
    }
    window.scrollTo(0,0)
    paused=false;empty=true;automatic=null;cancelGrab();menu.hidden=true;menuOwner=null;selectNote(null,true)
    if(initial&&location.search.includes('record'))mode=1
    intro=page==='play'&&!hasOpened&&mode===0&&!matchMedia('(prefers-reduced-motion: reduce)').matches?2.55:0
    if(page==='play')hasOpened=true
    release();ctx.clearRect(0,0,innerWidth,innerHeight)
    viewport(true)
    if(retained&&page!=='home')followPoint(...retained,true)
    draw(0);schedule()
  }

  const isEditor=target=>target instanceof Element&&!!target.closest('dialog[open],textarea,input:not([type="range"]),[contenteditable]:not([contenteditable="false"])')
  function followPoint(x,y,fine){
    empty=false
    if(automatic?.id==='stretch')cat.dropGrip()
    automatic=null
    mouse=fine?[x,y]:null
    document.body.classList.toggle('tracking',fine)
    if(fine)point.style.transform='translate('+x+'px,'+y+'px)'
    else{dot=0;point.style.opacity='0'}
    if(intro>0)intro=Math.min(intro,.75)
    if(intro&&cat.action?.kind==='sit')cat.action=null
    if(!grab?.held)cursorOver(x,y)
  }
  function track(e){
    if(!e.isPrimary)return
    if(!cat||page==='home'||document.hidden||!document.hasFocus()||$('note').open||isEditor(e.target)){cancelGrab();release();return}
    const x=e.clientX,y=e.clientY
    // Suspending the follower must never suspend ordinary desktop UI input.
    // The held object follows pointer capture, independently of animation.
    if(grab?.pid===e.pointerId&&e.pointerType==='mouse'&&!(e.buttons&1))cancelGrab()
    if(controlPress?.pid===e.pointerId&&Math.hypot(x-controlPress.x,y-controlPress.y)>4)controlPress.moved=true
    const inside=x>=0&&x<innerWidth&&y>=0&&y<innerHeight
    if(paused||!inside)release()
    else{
      if(volumePointer===e.pointerId&&cat.action?.kind==='meow')cat.action.point={x:toUnit(x),y:toUnit(y)}
      followPoint(x,y,e.pointerType==='mouse')
    }
    if(grab?.pid===e.pointerId){
      const dx=x-grab.x,dy=y-grab.y
      if(Math.hypot(dx,dy)>4)grab.moved=true
      if(!grab.moved)return
      if(grab.object===yarn){
        grab.last=performance.now()
        grab.desiredX=grab.u+dx;grab.desiredY=grab.v+dy
        // In pause the toy remains ordinary UI. Otherwise the hands carry it.
        if(paused)moveYarn(grab.desiredX,grab.desiredY)
      }else{
        grab.cx=Math.max(34,Math.min(innerWidth-34,grab.u+dx))
        grab.cy=Math.max(90,Math.min(ground()-38,grab.v+dy))
        grab.object.style.left=grab.cx+'px'
        grab.object.style.top=grab.cy+'px'
      }
      if(!paused)holdObject()
    }
  }
  function holdYarn(owner){
    if(!owner.attached&&cat.grip?.active&&cat.pose.gripWeight>.76&&(cat.pose.gripError??99)<toUnit(15))owner.attached=true
    const targetX=owner.attached?Math.max(40,Math.min(innerWidth-40,owner.desiredX)):ball.x
    const targetY=owner.attached?Math.max(88,Math.min(ground()-22,owner.desiredY)):ball.y
    cat.grasp(toUnit(targetX-17*ball.scale),toUnit(targetY-4*ball.scale),toUnit(21*ball.scale),'yarn',!!owner.attached)
  }
  function carryYarn(dt,owner,p){
    const g=cat.grip
    if(!g?.active||!p.gripCenter)return
    // Move the physical ball from the actual projected paws. The pointer
    // provides only a desired location; it cannot teleport the held ball.
    const cx=toScreen(p.gripCenter[0]+g.cx-g.x)+17*ball.scale
    const cy=toScreen(p.gripCenter[1]+g.cy-g.y)+4*ball.scale
    const boundX=Math.max(40,Math.min(innerWidth-40,owner.desiredX))
    const boundY=Math.max(88,Math.min(ground()-22,owner.desiredY))
    const bound=.76+.18*Mote.smooth(p.gripWeight||0)
    const follow=1-Math.exp(-dt/.024)
    const x=Mote.mix(boundX,cx,bound),y=Mote.mix(boundY,cy,bound)
    const oldX=ball.x,oldY=ball.y
    moveYarn(Mote.mix(oldX,x,follow),Mote.mix(oldY,y,follow))
    const damp=1-Math.exp(-dt/.052)
    ball.vx=Mote.mix(ball.vx,Math.max(-650,Math.min(650,(ball.x-oldX)/Math.max(dt,.001))),damp)
    ball.vy=Mote.mix(ball.vy,Math.max(-650,Math.min(650,(ball.y-oldY)/Math.max(dt,.001))),damp)
  }
  function holdObject(){
    if(paused||!grab)return
    if(!grab.held){grab.held=true;intro=0}
    if(grab.object===yarn)holdYarn(grab)
    else cat.grasp(toUnit(grab.cx+grab.ix),toUnit(grab.cy+grab.iy),toUnit(grab.radius),'file')
  }
  addEventListener('pointerover',e=>{if(e.pointerType==='mouse'&&!grab)track(e)})
  addEventListener('pointermove',track)
  addEventListener('pointerdown',e=>{
    if(page==='home'||$('note').open||!e.isPrimary)return
    controlPress=null
    track(e)
    if(isEditor(e.target))return
    if(!e.target.closest('#menu')){
      menu.hidden=true;menuOwner=null
      selectNote(e.target.closest('.file'),true)
    }
    if(e.target.closest('input,#menu'))return
    const object=e.target.closest('.file,#yarn')
    if(object){
      if(e.button!==0||grab){
        if(!paused&&object!==yarn&&!grab&&e.button<=2)clickPaw(e.button)
        return
      }
      // We own this in-page drag, not a native file/text transfer.
      e.preventDefault()
      if(object===yarn&&document.activeElement===yarn)yarn.blur()
      automatic=null;empty=false
      const rect=object.getBoundingClientRect()
      ball.vx=ball.vy=0
      const now=performance.now(),u=rect.left+rect.width*.5,v=rect.top+rect.height*.5
      const icon=object.querySelector('svg').getBoundingClientRect()
      grab={object,pid:e.pointerId,last:now,started:now,x:e.clientX,y:e.clientY,u,v,
        cx:u,cy:v,desiredX:u,desiredY:v,ix:icon.left+icon.width*.5-u,iy:icon.top+icon.height*.5-v,radius:Math.min(icon.width,icon.height)*.43}
      try{object.setPointerCapture(e.pointerId)}catch{/* window listeners continue the drag */}
      if(object===yarn&&!paused)cursorOver(e.clientX,e.clientY)
      return
    }
    if(paused||e.button>2||e.target.closest('dialog'))return
    const control=e.target.closest('a,button,.strip')
    if(control){
      // Bottom demonstration buttons choose their own action on left click.
      // Ordinary controls receive the actual mouse button's gesture instead.
      if(control.id!=='freeze'&&!(e.button===0&&control.closest('#moves'))){
        controlPress={pid:e.pointerId,button:e.button,target:control,x:e.clientX,y:e.clientY,moved:false}
        if(e.button===1&&!control.matches('a'))e.preventDefault()
      }
      return
    }
    clickPaw(e.button)

    if(e.pointerType==='mouse')e.preventDefault()
  })
  function clickPaw(button){
    if(intro)intro=Math.min(intro,.74)
    if(!window.moteSample)cat.play(['pawLeft','pawBoth','pawRight'][button])
  }
  function cancelGrab(){
    if(!grab)return
    const {object,pid}=grab
    if(grab.held&&cat)cat.dropGrip()
    grab=null
    if(object===yarn)ball.vx=ball.vy=0
    if(object.hasPointerCapture(pid))object.releasePointerCapture(pid)
  }
  function drop(e){
    if(controlPress?.pid===e.pointerId){
      const p=controlPress
      controlPress=null
      if(!paused&&!p.moved&&p.button===e.button&&p.target.contains(e.target)&&Math.hypot(e.clientX-p.x,e.clientY-p.y)<=4)clickPaw(p.button)
    }
    if(!grab||grab.pid!==e.pointerId)return
    const fileClick=grab.object!==yarn&&!grab.moved
    if(paused){
      if(fileClick)grab.object.moteMenu(e.clientX,e.clientY)
      cancelGrab();return
    }
    if(grab.object===yarn){
      if(performance.now()-grab.last>90)ball.vx=ball.vy=0
      ball.next=cat.time+.5
      if(!grab.held&&!grab.moved){
        cursorOver(ball.x-17*ball.scale,ball.y-4*ball.scale)
        cat.play('pawBoth')
      }
    }
    if(grab.held){cat.dropGrip();cursorOver(e.clientX,e.clientY)}
    if(fileClick){
      if(!grab.held)clickPaw(0)
      grab.object.moteMenu(e.clientX,e.clientY)
    }
    grab=null
  }
  addEventListener('pointerup',drop)
  addEventListener('pointercancel',e=>{if(e.isPrimary){cancelGrab();release()}})
  addEventListener('lostpointercapture',e=>{if(grab?.pid===e.pointerId)cancelGrab()})
  addEventListener('dragstart',e=>{if(e.target.closest('.file,#yarn')&&!isEditor(e.target))e.preventDefault()},true)
  addEventListener('focusin',e=>{if(isEditor(e.target)){cancelGrab();release()}})
  addEventListener('blur',()=>{cancelGrab();release()})
  document.documentElement.addEventListener('pointerleave',e=>{if(e.isPrimary)release()})
  addEventListener('contextmenu',e=>{
    if(page!=='home'&&!paused&&!isEditor(e.target)&&!e.target.closest('a,input,dialog'))e.preventDefault()
  })
  addEventListener('wheel',e=>{
    if(page==='home'||paused||grab||e.ctrlKey||$('note').open||isEditor(e.target)||e.target.closest('input,#menu'))return
    const factor=e.deltaMode===1?16:e.deltaMode===2?innerHeight:1
    const delta=(Math.abs(e.deltaY)>=Math.abs(e.deltaX)?e.deltaY:e.deltaX)*factor
    if(!Number.isFinite(delta)||!delta)return
    intro=Math.min(intro,.75);if(automatic?.id==='stretch')cat.dropGrip();automatic=null
    cat.play('roll',Math.sign(delta),delta)
    // Passive handler: keep browser scrolling (notably the action sheet).
  },{passive:true})
  // The tiny desktop lives entirely in memory, including the editable notes.
  const note=$('note'),editor=note.querySelector('textarea'),menu=$('menu')
  function selectNote(node,pointer=false){
    const prev=selectedFile
    if(prev&&prev!==node){
      prev.classList.remove('selected','pointer-selected')
      if(pointer&&document.activeElement===prev)prev.blur()
    }
    selectedFile=node
    if(node){
      node.classList.add('selected')
      node.classList.toggle('pointer-selected',pointer)
      if(pointer)node.focus({preventScroll:true})
    }
  }
  function dismissFileMenu(restoreFocus=false){
    const owner=menuOwner
    menu.hidden=true;menuOwner=null
    if(restoreFocus&&owner?.isConnected){
      owner.classList.remove('pointer-selected')
      owner.focus({preventScroll:true})
    }
  }
  function bindNote(node,data){
    node.setAttribute('aria-haspopup','menu')
    const label=node.querySelector('span')
    function open(info=false){
      dismissFileMenu();release()
      note.querySelector('strong').textContent=label.textContent
      editor.readOnly=info
      editor.value=info?'Plain text document\n'+new TextEncoder().encode(data.text).length+' bytes\n\nOnly on this page':data.text
      editor.oninput=()=>{if(!info)data.text=editor.value}
      note.showModal();cat.play('meow')
    }
    function rename(){
      const input=el('input',node)
      input.ariaLabel='File name';input.maxLength=48;input.value=label.textContent
      label.hidden=true;input.focus();input.select()
      input.onkeydown=e=>{
        e.stopPropagation()
        if(e.key==='Escape')input.value=label.textContent
        if(['Enter','Escape'].includes(e.key))input.blur()
      }
      input.onblur=()=>{label.textContent=input.value.trim()||label.textContent;label.hidden=false;input.remove()}
    }
    function copy(alias){
      const other=file.cloneNode(true)
      other.removeAttribute('id')
      other.classList.remove('selected','pointer-selected')
      other.querySelector('input')?.remove()
      const span=other.querySelector('span')
      span.hidden=false
      span.textContent=(alias?'↗ ':'Copy of ')+label.textContent
      const r=node.getBoundingClientRect()
      other.style.left=(r.left>110?r.left-68:r.right+64)+'px'
      other.style.top=Math.min(ground()-46,r.top+62)+'px'
      $('play').append(other);bindNote(other,alias?data:{text:data.text})
    }
    function showMenu(x,y,keyboard=false){
      selectNote(node,!keyboard);menuOwner=node;menu.replaceChildren()
      for(const spec of [['Open',open],null,['Get info',()=>open(true)],['Rename',rename],['Duplicate',()=>copy(false)],['Make alias',()=>copy(true)],null,['Toggle tag',()=>node.classList.toggle('tagged')],node===file?null:['Remove copy',()=>{if(selectedFile===node)selectNote(null,true);node.remove()}]]){
        if(!spec){el('hr',menu);continue}
        const b=choice(menu,spec[0],()=>{dismissFileMenu();spec[1]()})
        b.setAttribute('role','menuitem')
      }
      menu.hidden=false
      const rect=node.getBoundingClientRect(),w=menu.offsetWidth,h=menu.offsetHeight
      // Keep the selected icon unobscured so a normal double click still opens it.
      let left=rect.right+8,top=y+1
      if(left+w>innerWidth-8)left=rect.left-w-8
      if(left<8){left=x-w/2;top=rect.bottom+8;if(top+h>innerHeight-8)top=rect.top-h-8}
      menu.style.left=Math.max(8,Math.min(innerWidth-w-8,left))+'px'
      menu.style.top=Math.max(8,Math.min(innerHeight-h-8,top))+'px'
      if(keyboard)menu.querySelector('[role=menuitem]')?.focus({preventScroll:true})
    }
    node.moteMenu=showMenu
    node.ondblclick=e=>{if(!isEditor(e.target))open()}
    node.onclick=e=>{if(e.detail===0&&e.target===node){
      const r=node.getBoundingClientRect()
      showMenu(r.right,r.top,true)
    }}
    node.oncontextmenu=e=>{if(isEditor(e.target))return;e.preventDefault();showMenu(e.clientX,e.clientY)}
  }
  bindNote(file,{text:editor.value})
  menu.addEventListener('keydown',e=>{
    if(!['ArrowUp','ArrowDown','Home','End'].includes(e.key))return
    const items=[...menu.querySelectorAll('[role=menuitem]')],i=items.indexOf(document.activeElement)
    if(!items.length)return
    const next=e.key==='Home'?0:e.key==='End'?items.length-1:(i+(e.key==='ArrowUp'?-1:1)+items.length)%items.length
    e.preventDefault();items[next].focus({preventScroll:true})
  })
  yarn.onclick=e=>{if(e.detail===0)act('stretch')}
  $('play').ondblclick=e=>{if(e.target===$('play'))act('meow')}
  paintMeter(level)
  volume.addEventListener('pointerdown',e=>{
    if(e.button!==0||volumePointer!=null)return
    e.preventDefault()
    volumePointer=e.pointerId;meterBox.classList.add('held')
    try{volume.setPointerCapture(e.pointerId)}catch{}
    pointerVolume(e.clientY)
  })
  volume.addEventListener('pointermove',e=>{
    if(e.pointerId===volumePointer)pointerVolume(e.clientY)
    else if(meterBox.classList.contains('open'))keepMeter()
  })
  function finishVolume(e){
    if(e.pointerId!==volumePointer)return
    volumePointer=null;meterBox.classList.remove('held');keepMeter()
  }
  volume.addEventListener('pointerup',finishVolume)
  volume.addEventListener('pointercancel',finishVolume)
  volume.addEventListener('lostpointercapture',finishVolume)
  volume.addEventListener('input',()=>changeVolume(+volume.value))
  volume.addEventListener('keydown',e=>{
    const direction=({ArrowUp:2,ArrowRight:2,ArrowDown:-2,ArrowLeft:-2})[e.key]
    if(direction){e.preventDefault();changeVolume(+volume.value+direction)}
  })
  addEventListener('blur',()=>{if(volumePointer!=null)closeMeter()})
  $('theme').onclick=()=>{document.documentElement.classList.toggle('dark');draw(0)}
  $('size').onclick=()=>{
    mode=(mode+1)%3;intro=0;automatic=null
    if(['loading','sit'].includes(cat.action?.kind))cat.action=null
    ctx.clearRect(0,0,innerWidth,innerHeight)
    viewport()
    if(mouse)cursorOver(...mouse)
    draw(0)
  }
  $('freeze').onclick=e=>{
    paused=!paused;schedule()
    if(!paused&&e.detail&&e.pointerType==='mouse')followPoint(e.clientX,e.clientY,true)
  }
  addEventListener('keydown',e=>{
    if(e.key==='Tab'){release();document.querySelectorAll('.file.pointer-selected').forEach(n=>n.classList.remove('pointer-selected'))}
    if(e.repeat||e.altKey||e.metaKey||e.ctrlKey||$('note').open||page==='home')return
    if(e.key==='Escape'){if(!menu.hidden){dismissFileMenu(true);e.preventDefault();return}paused=true;cancelGrab();schedule();return}
    if(e.target.matches('input,textarea'))return
    if(page==='sheet'){
      const id=({ArrowRight:'next',ArrowLeft:'prev',' ':'pause'})[e.key]
      if(id&&!e.target.matches('button,a')){e.preventDefault();$(id).click()}
    }else{
      const key=({m:'meow',l:'loading',p:'purr360',f:'spinFall',s:'stretch',w:'wake'})[e.key.toLowerCase()]
      if(key)act(key)
    }
  })
  addEventListener('resize',()=>{release();viewport();draw(0)})
  addEventListener('hashchange',change)
  document.addEventListener('visibilitychange',schedule)
  change()
})()
