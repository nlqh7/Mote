// Coordinates in 40px preview units. The screen is a projection of the floor.
;(() => {
  const {cycle,smooth,mix,clamp,pose,blend,strides,padHeight}=Mote
  const tilt=.37461, unit=40/99, reach=19.1
  const limit=(x,m)=>Math.max(-m,Math.min(m,x))
  const wrap=x=>Math.atan2(Math.sin(x),Math.cos(x))
  const length=Math.hypot
  const tracks={}
  // Shake detection in screen CSS pixels (unitCss converts Follower units to CSS px).
  // Segments motion at true turning points and keeps only immediate straight reversals,
  // then judges hard vs soft shakes on separate criteria instead of windowed travel sum.
  class ShakeSense {
    constructor(){this.reset()}
    reset(){
      this.anchor=null;this.seg=null;this.strokes=[]
      this.lastSampleMs=null;this.lastChainMs=-1e9
    }
    point(x,y,ms){
      if(!this.anchor){
        this.anchor={x,y,t:ms};this.seg={px:x,py:y,pt:ms,ex:x,ey:y,et:ms,path:0,pathE:0}
        return
      }
      const a=this.anchor,dx=x-a.x,dy=y-a.y,step=Math.hypot(dx,dy),s=this.seg
      if(step<2.5){
        if(Math.hypot(s.ex-s.px,s.ey-s.py)<4)s.pt=ms
        return
      }
      this.anchor={x,y,t:ms};s.path+=step
      const lx=s.ex-s.px,ly=s.ey-s.py,len=Math.hypot(lx,ly)
      if(len<4){s.ex=x;s.ey=y;s.et=ms;s.pathE=s.path;return}
      const back=((x-s.ex)*lx+(y-s.ey)*ly)/len
      if(back>=0){s.ex=x;s.ey=y;s.et=ms;s.pathE=s.path;return}
      if(-back<Math.max(5,.1*len))return
      this.strokes.push({len,dur:Math.max(4,s.et-s.pt),path:s.pathE,ux:lx/len,uy:ly/len,t0:s.pt,t:s.et,mx:(s.ex+s.px)/2,my:(s.ey+s.py)/2})
      if(this.strokes.length>24)this.strokes.shift()
      const nx=x-s.ex,ny=y-s.ey,nl=Math.hypot(nx,ny)
      this.seg={px:s.ex,py:s.ey,pt:s.et,ex:x,ey:y,et:ms,path:nl,pathE:nl}
    }
    chain(lenMin=7){
      const out=[]
      for(let i=this.strokes.length-1;i>=0;i--){
        const c=this.strokes[i],prev=out[out.length-1]
        if(c.len<lenMin||c.dur>600||c.path/c.len>1.27+(c.len<32?4.5:1.5)/c.len)break
        if(prev&&(c.ux*prev.ux+c.uy*prev.uy>-.78||prev.t0-c.t>60))break
        out.push(c)
      }
      return out
    }
    read(ms){
      const raw=this.chain(7),chain=(raw.length&&ms-raw[0].t<420)?raw:[]
      const out={kind:null,n:chain.length,len:0}
      if(!chain.length)return out
      const sum=(a,f)=>a.reduce((t,v)=>t+f(v),0)
      const even=a=>Math.min(...a.map(s=>s.len))/Math.max(...a.map(s=>s.len))
      const speed=a=>sum(a,s=>s.len)/Math.max(1,sum(a,s=>s.dur))*1000
      for(const s of chain.slice(0,2))out.len=Math.max(out.len,s.len)
      // Hard shake: latest 4 long, fast strokes. Only path to dizziness (spinFall).
      if(chain.length>=4){
        const q=chain.slice(0,4),len=sum(q,s=>s.len),dur=sum(q,s=>s.dur)
        if(dur<=1000&&len/4>=55&&len/Math.max(1,dur)*1000>=1100&&q.every(s=>s.len/Math.max(4,s.dur)*1000>=420)&&even(q)>=.25){
          out.kind='hard';return out
        }
      }
      // Soft shake: gentle steady rhythm, explicitly speed-capped below hard range
      // and suppressed while accelerating so light wiggles never flip into hard ones.
      const p=[]
      for(const s of chain){if(ms-s.t0<2600&&s.len>=12&&s.len<=200&&s.dur>=60)p.push(s);else break}
      if(p.length<3)return out
      const len=sum(p,s=>s.len),dur=sum(p,s=>s.dur),n=p.length,v=speed(p)
      const r0=p[0],r2=p[Math.min(2,n-1)]
      const drift=Math.hypot(r0.mx-r2.mx,r0.my-r2.my)
      const cur=this.seg,curLen=cur?Math.hypot(cur.ex-cur.px,cur.ey-cur.py):0
      const curSpeed=curLen/Math.max(30,cur?cur.et-cur.pt:30)*1000
      const growing=speed(p.slice(0,2))>1.5*speed(p.slice(2))||(curLen>.6*p[0].len&&curSpeed>1.875*v)
      if(ms-p[n-1].t0>=450&&dur/n<=360&&v>=40&&v<1100&&speed(p.slice(0,2))<1100&&even(p.slice(0,Math.min(3,n)))>=.3&&drift<1.1*len/n&&!growing){
        out.kind='soft'
      }
      return out
    }
  }
  function entry(kind,legs){
    const samples=tracks[kind]??=Array.from({length:36},(_,i)=>pose(kind,i/36).legs)
    let min=Infinity,phase=0
    samples.forEach((set,i)=>{
      let err=0
      for(let j=0;j<4;j++){
        const a=set[j].pad,b=legs[j].pad
        err+=(a[0]-b[0])**2+2*(a[2]-b[2])**2
      }
      if(err<min){min=err;phase=i/samples.length}
    })
    return phase
  }

  Mote.Follower=class {
    constructor(x,y,angle=.7){
      this.x=x;this.y=y;this.yaw=angle;this.goal=null
      this.vx=this.vy=this.ux=this.uy=this.turn=this.rate=0
      this.lastInput=-10;this.dash=0;this.heading=angle;this.sign=1
      this.speed=0;this.time=0;this.phase=0;this.move=0;this.run=0
      this.jumps=0;this.feet=[];this.contacts=4
      this.blinkAt=2.27;this.blinkIndex=0;this.tailWave=0
      this.kind='idle';this.pose=pose('idle',0);this.still=0
      this.neck=0;this.lean=0;this.action=null;this.grip=null
      this.sense=new ShakeSense();this.unitCss=1;this.shakeArmed=true;this.softLatch=false;this.shakeHardCdUntilMs=-1e9;this.shakeSoftCdUntilMs=-1e9;this.purrFarMs=0;this.purrOriginCss=null;this.purrLenCss=40;this.lastCssPos=null
    }
    reframe(x,y){
      // A viewport change translates the entire in-flight step, including
      // its lift-off point. The pointer is reacquired on the next input.
      const dx=x-this.x,dy=y-this.y
      this.x=x;this.y=y
      for(const f of this.feet){
        f.x+=dx;f.y+=dy
        if(f.step){f.startX+=dx;f.startY+=dy}
      }
      for(const a of [this.action,this.action?.next]){
        if(a?.point)a.point={x:a.point.x+dx,y:a.point.y+dy}
      }
      this.goal=this.anchor=null
      this.resetShake()
    }
    play(kind,dir=1,wheelDelta=0){
      if(!Object.hasOwn(Mote.periods,kind))return
      // Shake reactions run their course: clicks/wheel never cut short spinFall or purr360.
      if(this.action&&(this.action.kind==='spinFall'||this.action.kind==='purr360'))return
      if(kind==='roll'&&Number.isFinite(wheelDelta)&&wheelDelta){this.scrollRoll(wheelDelta);return}
      const a=this.action, paw=kind.startsWith('paw')
      if(a&&((paw&&a.kind.startsWith('paw'))||(kind==='roll'&&a.kind==='roll'))){
        // Finish the impact before taking the latest repeated input.
        a.next={kind,dir,point:this.goal,time:this.time}
        return
      }
      const point=this.goal
      this.action={kind,start:this.time,dir,point,approach:paw&&point&&length(point.x-this.x,point.y-this.y)>32}
      this.still=0
    }
    vocalize(level){
      const loud=Math.max(0,Math.min(1,level))
      const a=this.action
      // Priority matches original K(t): spinFall, early paw impacts and grip/stretch outrank meow,
      // and purr360 keeps its shake guard. Never write fields onto a non-meow action.
      if(this.grip?.active)return
      if(a&&a.kind!=='meow'){
        const earlyPaw=a.kind.startsWith('paw')&&this.time-a.start<Mote.periods[a.kind]*.62
        if(a.kind==='spinFall'||a.kind==='purr360'||a.kind==='stretch'||earlyPaw)return
      }
      if(a?.kind!=='meow'){
        this.play('meow')
        if(this.action?.kind!=='meow')return
        this.loud=loud
      }else{
        // Repeated slider input holds the expression open without restarting the rise.
        this.action.start=Math.max(this.action.start,this.time-.52*Mote.periods.meow)
        this.action.point=this.goal
      }
      this.action.loud=loud
      this.action.volumeHold=this.time+.24
    }
    // A wheel gesture is one continuous motion, not a queue of full clips.
    scrollRoll(delta){
      const dir=Math.sign(delta),old=this.action
      if(!old?.wheel){
        const rolling=this.kind==='roll'
        const phase=rolling?(this.pose.somersault||0)/Mote.tau:0
        this.action={kind:'roll',start:this.time,dir,point:this.goal,wheel:{
          phase,velocity:rolling?(old?.dir||dir)/Mote.periods.roll:0,
          energy:0,dir,last:this.time,stop:null}}
      }
      const w=this.action.wheel
      if(w.dir!==dir)w.energy*=.2
      w.dir=dir;w.last=this.time;w.stop=null
      w.energy=Math.min(3,w.energy+Math.min(300,Math.abs(delta))/100)
      this.still=0;this.resetShake()
    }
    advanceRoll(a,dt){
      const w=a.wheel
      w.energy*=Math.exp(-dt/.125)
      const active=this.time-w.last<.135
      if(active){
        const target=w.dir*(0.85+1.76*(1-Math.exp(-w.energy*.57)))
        // Responsive acceleration, and a genuine zero crossing on reversal.
        w.velocity+=(target-w.velocity)*(1-Math.exp(-dt/(target*w.velocity<0?.042:.037)))
      }else{
        if(w.stop===null){
          const direction=Math.sign(w.velocity)||w.dir
          w.stop=direction>0?Math.ceil(w.phase):Math.floor(w.phase)
        }
        // Complete the nearest forward revolution with a damped landing.
        // This also lets a new wheel event immediately release the landing.
        const remaining=w.stop-w.phase
        const cap=4.4+.55*smooth((this.time-a.start-.15)/.35)
        w.velocity=limit(w.velocity+dt*(34*34*remaining-68*w.velocity),cap)
      }
      w.phase+=w.velocity*dt
      if(!active&&Math.abs(w.stop-w.phase)<.009&&Math.abs(w.velocity)<.15){
        this.action=null;this.still=0
        return false
      }
      return true
    }
    // A grip follows an actual object contact, not a fixed stretch/attack clip.
    grasp(x,y,radius,kind,latched=false){
      if(this.action&&this.action.kind==='spinFall')return
      let g=this.grip
      if(!g?.active){
        if(this.action&&this.action.kind==='purr360')this.shakeSoftCdUntilMs=this.time*1000+1200
        this.action=null;this.resetShake()
        g=this.grip={active:true,weight:g?.weight||0}
      }
      const height=kind==='yarn'?Math.max(15,Math.min(27,radius/unit*1.12)):9
      const dx=this.x-x,dy=this.y-.92718*height*unit-y
      const n=length(dx,dy)
      // Once the toy is held, turn with its intended travel, rather than
      // walking backward forever. The attachment travels around the body
      // as the shoulders turn; the raw mouse goal does not snap the toy.
      if(latched&&g.cx!=null){
        const mx=x-g.cx,my=(y-g.cy)/tilt
        if(length(mx,my)>.28){
          const angle=Math.atan2(my,-mx)
          g.travelYaw=g.travelYaw==null?angle:g.travelYaw+wrap(angle-g.travelYaw)*.58
          g.travelAt=this.time
        }
      }
      const ux=latched?Math.cos(this.yaw):n>1?dx/n:Math.cos(this.yaw)
      const uy=latched?-Math.sin(this.yaw):n>1?dy/n:-Math.sin(this.yaw)
      Object.assign(g,{active:true,cx:x,cy:y,x:x+ux*radius*.68,y:y+uy*radius*.46-(kind==='yarn'?radius*.23:0),radius,kind,height,latched})
      this.aim(g.x,g.y+.92718*g.height*unit)
      this.still=0
    }
    dropGrip(){
      if(this.grip)this.grip.active=false
    }
    applyGrip(p,dt){
      const g=this.grip
      if(!g)return
      const yaw=this.yaw+(p.twirl||0),c=Math.cos(yaw),s=Math.sin(yaw)
      const dx=(g.x-this.x)/unit
      const dy=((this.y-g.y)/unit-.92718*g.height)/tilt
      const ax=dx*c+dy*s,ay=dy*c-dx*s
      // Extend the forelimbs as the cat arrives. If the object outruns leg
      // reach, use a reaching pose until the body catches up; never stretch
      // a paw arbitrarily across the screen.
      const room=Math.hypot(ax+14,ay,g.height-24)
      const reach=smooth((69-room)/29)*smooth((-ax-12)/16)
      const goal=g.active?mix(g.latched?.76:.31,1,reach):0
      g.weight+=(goal-g.weight)*(1-Math.exp(-dt/(g.active?.052:.085)))
      if(!g.active&&g.weight<.012){this.grip=null;return}
      const w=g.weight
      // The head stays over the low chest instead of chasing the held paw.
      // A longer forelimb reach and a low spine put the weight on the hind feet.
      const shoulder=Mote.lerp(p.shoulder,[-14,p.shoulder[1]*.45,24],w)
      const hip=Mote.lerp(p.hip,[22,p.hip[1]*.65,31],w)
      const ds=shoulder.map((v,i)=>v-p.shoulder[i]),dh=hip.map((v,i)=>v-p.hip[i])
      p.shoulder=shoulder;p.hip=hip
      p.spine=Mote.lerp(p.spine,[3,0,27.5],w)
      p.head=Mote.lerp(p.head,[-15.5,0,51],w)
      p.pitch=mix(p.pitch,.025,w)
      p.headYaw=mix(p.headYaw||0,limit(ay*.008,.16),w)
      p.tail=p.tail.map(pt=>pt.map((v,i)=>v+dh[i]))
      p.reach=Math.max(p.reach||0,.88*w)
      p.lift=Math.max(p.lift||0,.24*w)
      const spread=Math.max(5.6,Math.min(7.8,g.radius/unit*.35))
      let error=0,n=0,sumX=0,sumY=0
      for(const l of p.legs){
        const shift=l.front?ds:dh
        l.root=l.root.map((v,i)=>v+shift[i])
        if(!l.front)continue
        const desired=[Math.min(l.root[0]-7,ax),ay+l.side*spread,g.height]
        const delta=desired.map((v,i)=>v-l.root[i])
        const ratio=Math.min(1,42/Math.max(.01,Math.hypot(...delta)))
        const bounded=l.root.map((v,i)=>v+delta[i]*ratio)
        l.pad=Mote.lerp(l.pad,bounded,w);l.roll*=1-w
        const [a,b,z]=l.pad
        const sx=this.x+unit*(a*c-b*s),sy=this.y-unit*(tilt*(a*s+b*c)+.92718*z)
        error+=length(sx-g.x,sy-g.y);sumX+=sx;sumY+=sy;n++
      }
      // Diagnostic contact point in projection units; no visible marker.
      p.gripWeight=w;p.gripError=error/Math.max(1,n);p.gripPoint=[g.x,g.y];p.gripCenter=[sumX/Math.max(1,n),sumY/Math.max(1,n)];p.gripActive=g.active
    }
    aim(x,y){
      if(x===this.goal?.x&&y===this.goal.y)return
      if(!this.goal){
        this.px=this.x-Math.cos(this.yaw)*reach
        this.py=this.y+Math.sin(this.yaw)*reach*tilt
      }
      const shakeAct=this.action&&(this.action.kind==='spinFall'||this.action.kind==='purr360')
      const gap=length(x-this.px,y-this.py)
      if(!shakeAct){
        if(gap>125 && (this.time-this.lastInput>.065 || gap>300)){
          this.dash=.285
          this.bound=gap*5.4
          this.ux=this.uy=0
        }else if(this.dash && length(x-this.x,y-this.y)<55)this.dash=0
      }else this.dash=0
      const asleep=(this.kind==='sleep'||this.kind==='lieDown'&&this.phase>.72)&&!this.action
      this.goal={x,y}
      // spinFall is never cut by pointer travel (original rule); purr360 early-exit is
      // handled by continuous far-time in shakeSample. Other clips keep point-follow cancel.
      if(this.action&&!shakeAct){
        const a=this.action, origin=a.point
        const distance=origin?length(x-origin.x,y-origin.y):Infinity
        if(a.wheel)a.point=this.goal
        else if((distance>14&&!(a.kind==='meow'&&a.volumeHold>this.time)) || (a.kind==='stretch' && distance>3)){
          this.action=null
        }
      }
      if(!this.anchor||length(x-this.anchor.x,y-this.anchor.y)>1.5){
        if(asleep&&gap<16)this.play('wake')
        this.anchor={x,y};this.still=0
      }
      this.lastInput=this.time
    }
    update(dt){
      if(!(dt>0))return this.pose
      const n=Math.ceil(dt*165),a=this.px,b=this.py
      const dx=this.goal?this.goal.x-a:0,dy=this.goal?this.goal.y-b:0
      const u=1-Math.exp(-dt/.042)
      this.ux+=((this.dash?0:dx/dt)-this.ux)*u
      this.uy+=((this.dash?0:dy/dt)-this.uy)*u
      for(let i=1;i<=n;i++){
        if(this.goal){this.px=a+dx*i/n;this.py=b+dy*i/n}
        this.step(dt/n)
      }
      this.shakeSample(dt*1000)
      return this.pose
    }
    steer(dt){
      const ease=t=>1-Math.exp(-dt/t)
      const dx=this.px-this.x,dy=(this.py-this.y)/tilt
      const flow=length(this.ux,this.uy/tilt)
      const gap=length(dx,dy)
      const back=(Math.cos(this.yaw)*this.ux-Math.sin(this.yaw)*this.uy/tilt)/(flow+1)
      const lead=Math.min(.058,27/(flow+1))*(1-smooth(back)*smooth((gap-4)/14))
      const near=smooth((20-gap)/15)
      const pivot=near*12
      let ax=dx+lead*this.ux,ay=dy+lead*this.uy/tilt+pivot
      const holding=this.grip?.active
      const hold=this.action&&!this.action.approach&&(gap<32||this.action.kind==='purr360'||this.action.kind==='spinFall')
      if(holding){
        const grip=this.grip
        if(grip.latched&&grip.travelYaw!=null)this.heading=grip.travelYaw
        else if(gap>3)this.heading=Math.atan2(dy,-dx)
      }
      else if(hold)this.heading=this.yaw
      else if(this.goal && length(ax,ay)>3 && this.still<.40){
        const bearing=Math.atan2(ay,-ax)
        const course=Math.atan2(this.uy/tilt,-this.ux)
        const weight=smooth((flow-14)/32)*(1-smooth(back*1.25))
        let arc=wrap(course-bearing)
        if(Math.abs(arc)>3)arc=Math.sign(Math.cos(this.yaw))*Math.abs(arc)
        this.heading=bearing+arc*weight*.66
      }
      if(!hold && this.goal && this.still>=.40){
        // Rotate towards the viewer about the point in front of the paws.
        this.heading=Math.cos(this.yaw)<0?2.25:.89
      }
      // Use the normal damped turn so a volume change is readable even when
      // the cat was sleeping, running sideways or facing away from the viewer.
      if(this.action?.kind==='meow')this.heading=Math.PI/2
      let delta=wrap(this.heading-this.yaw)
      if(Math.abs(delta)>2.75){
        if(Math.abs(this.rate)<.5)this.sign=Math.cos(this.yaw)<0?-1:1
        delta=this.sign*Math.abs(delta)
      }
      else if(Math.abs(delta)>.2)this.sign=Math.sign(delta)
      const omega=this.still>.40?13:14+17*smooth((flow-115)/215)+7*smooth((Math.abs(delta)-1.3)/1.2)
      this.rate+=dt*(delta*omega*omega-2*omega*this.rate)
      this.rate=limit(this.rate,21)
      this.yaw+=this.rate*dt
      this.turn+=(this.rate-this.turn)*ease(.082)
      this.neck+=(limit(delta*.44,.48)-this.neck)*ease(.047)
      const c=Math.cos(this.yaw),s=Math.sin(this.yaw)
      // Yield instead of backing away when a pointer crosses the muzzle.
      const open=smooth((gap-13)/7)
      const follow=mix(open,1,smooth((this.still-.32)/.5))
      const radius=Math.min(reach,gap+smooth((this.still-.32)/.5)*reach)
      const across=smooth((Math.abs(dx)-8)/12)
      const along=mix(across,1,Math.max(smooth((this.still-.32)/.5),smooth((Math.abs(dy)-21)/15)))
      const turnIn=smooth((-c*dx+3)/12)
      const gripReach=this.grip?.kind==='yarn'?22.4:20.3
      const tx=this.goal?(holding?this.px+c*gripReach:mix(this.x,this.px+c*radius*turnIn,along)):this.x
      const ty=this.goal?(holding?this.py-s*gripReach*tilt:mix(this.y,this.py-s*reach*tilt,Math.max(follow,near*s*s))):this.y
      // The same damped integrator handles isolated jumps and dense input.
      // Never assign a destination directly, even after a long frame.
      const w=holding?68:mix(56,16,smooth(this.dash/.18))
      const oldSpeed=this.speed
      if(this.action&&this.action.kind==='spinFall'){
        // Dizziness plays out where the cat fell; body does not chase cursor mid-fall.
        this.vx=0;this.vy=0
      }else{
      this.vx+=dt*(w*w*(tx-this.x)-2*w*this.vx)
      this.vy+=dt*(w*w*(ty-this.y)-2*w*this.vy)
      if(this.dash&&!holding){
        const cap=this.bound/length(this.vx,this.vy)
        if(cap<1){this.vx*=cap;this.vy*=cap}
      }
      this.x+=this.vx*dt;this.y+=this.vy*dt
      }
      this.speed=length(this.vx,this.vy)
      this.drive=length(this.vx,this.vy/tilt)
      this.lean+=(limit((this.speed-oldSpeed)/dt/3300,1)-this.lean)*ease(.07)
      this.rateOfTravel??=0
      this.rateOfTravel+=(this.drive-this.rateOfTravel)*ease(.053)
      // During a reversal, body-centre motion includes the arc about the paws.
      // Only sustained forward travel should trigger a gallop.
      const forward=Math.max(0,-this.vx*c+this.vy*s/tilt)
      this.forwardSpeed??=0
      this.forwardSpeed+=(forward-this.forwardSpeed)*ease(.078)
    }
    transition(kind,duration,restart=false){
      if(this.kind===kind&&!restart)return
      this.from=this.pose;this.elapsed=0;this.duration=duration
      this.kind=kind
      this.sideYaw=this.yaw
      this.phase=strides[kind]?entry(kind,this.pose.legs):0
    }
    resetShake(){this.sense.reset()}
    inShakeAction(){
      if(this.action){if(this.action.kind==='spinFall')return 'spinFall';if(this.action.kind==='purr360')return 'purr360'}
      if(this.kind==='spinFall')return 'spinFall'
      if(this.kind==='purr360')return 'purr360'
      return null
    }
    startShake(kind){
      this.action={kind,start:this.time,dir:1,point:this.goal,approach:false}
      this.still=0
    }
    // Runs once per input frame (not per physics substep) on real elapsed clock (this.time).
    shakeSample(frameMs){
      if(!this.goal){this.resetShake();return}
      const now=this.time*1000,k=this.unitCss||1,gx=this.goal.x*k,gy=this.goal.y*k
      // purr360 early exit only when cursor stays far continuously >140ms (original far rule).
      if(this.action&&this.action.kind==='purr360'){
        const ox=this.purrOriginCss?this.purrOriginCss.x:gx,oy=this.purrOriginCss?this.purrOriginCss.y:gy
        const farDist=Math.max(80,(this.purrLenCss||40)*1.2)
        this.purrFarMs=Math.hypot(gx-ox,gy-oy)>farDist?this.purrFarMs+frameMs:0
        if(this.purrFarMs>140){
          this.action=null;this.purrFarMs=0;this.shakeSoftCdUntilMs=now+1200;this.softLatch=true
          this.transition('idle',.1,true)
        }
      }
      // Feed ShakeSense on cursor samples (skip while left-button dragging, on teleports after idle).
      const prev=this.lastCssPos
      const stepCss=prev?Math.hypot(gx-prev.x,gy-prev.y):0
      const gapMs=prev?now-prev.ms:1e9
      if(!prev||stepCss>0)this.lastCssPos={x:gx,y:gy,ms:now}
      const teleport=stepCss>150&&gapMs>70
      if(this.grip?.active||teleport){this.resetShake()}
      else{
        if(gapMs>300)this.resetShake()
        this.sense.point(gx,gy,now)
      }
      const r=this.sense.read(now)
      if(r.n>=2)this.sense.lastChainMs=now
      const curShake=this.inShakeAction()
      // Re-arm (original rA/s): 350ms chain quiet, past hard cooldown, not in a shake clip.
      if(now-this.sense.lastChainMs>350&&now>=this.shakeHardCdUntilMs&&!curShake){
        this.shakeArmed=true;this.softLatch=false
      }
      const meow=this.action&&this.action.kind==='meow'
      if(curShake==='spinFall'||meow||!this.shakeArmed||now<this.shakeHardCdUntilMs)return
      if(r.kind==='hard'){
        // Hard shake can take over immediately even from purr360.
        this.shakeArmed=false;this.softLatch=true;this.resetShake()
        this.startShake('spinFall')
      }else if(r.kind==='soft'&&!(this.softLatch||now<this.shakeSoftCdUntilMs||curShake==='purr360')){
        this.softLatch=true;this.shakeArmed=true;this.purrFarMs=0
        this.purrLenCss=r.len||40;this.purrOriginCss={x:gx,y:gy}
        this.startShake('purr360')
      }
    }
    select(gait,dt){
      const a=this.action
      if(a?.wheel){
        if(this.advanceRoll(a,dt))return ['roll',cycle(a.wheel.phase)]
      }else if(a){
        if(a.approach){
          if(length(a.point.x-this.x,a.point.y-this.y)>29&&this.time-a.start<.32)return [gait,null]
          a.approach=false;a.start=this.time
        }
        const t=(this.time-a.start)/Mote.periods[a.kind]
        if(a.next&&t>=(a.kind==='roll'?1:.62)&&(a.kind!=='roll'||this.time-a.next.time<.24)){
          this.action={...a.next,start:this.time}
          this.transition(a.next.kind,.075,true)
          return [a.next.kind,0]
        }
        if(t<1)return [a.kind,t]
        this.action=null;this.still=a.kind==='lieDown'?3.71:0
        const endMs=this.time*1000
        if(a.kind==='spinFall'){this.shakeHardCdUntilMs=endMs+1200;this.shakeArmed=false;this.resetShake()}
        else if(a.kind==='purr360'){this.shakeSoftCdUntilMs=endMs+1200;this.softLatch=true}
      }
      if(this.goal&&this.still>=.85&&this.drive<8){
        if(this.still<2.45)return ['sit',(this.still-.85)/4]
        if(this.still<3.71)return ['lieDown',.4+(this.still-2.45)/2.1]
        return ['sleep',cycle((this.still-3.71)/3.6)]
      }
      return [gait,null]
    }
    step(dt) {
      this.time+=dt;this.still=this.grip?.active?0:this.still+dt;this.dash=Math.max(0,this.dash-dt)
      const ease=t=>1-Math.exp(-dt/t)
      this.steer(dt)
      const v=this.rateOfTravel
      const active=(this.drive>1||v>5)&&v>(this.kind==='idle'?4:1.9)||Math.abs(this.rate)>1.3
      const gait=active?(this.grip?.active?'walk':this.forwardSpeed>(this.kind==='run'?59:88)?'run':'walk'):'idle'
      const [kind,progress]=this.select(gait,dt)
      this.transition(kind,kind==='sit'?.29:kind==='idle'?.16:kind==='roll'?.11:.094)
      this.move+=((active?1:0)-this.move)*ease(.075)
      this.run+=((gait==='run'?1:0)-this.run)*ease(.096)
      const cadence=strides[gait]?Math.min(gait==='run'?4.6:3.4,
        Math.max(Math.abs(this.rate)*.135,this.drive/(strides[gait]*unit))):.25
      this.phase=progress??cycle(this.phase+dt*cadence)
      // Use the orientation at entry so slight turns cannot flip the resting pose.
      const loud=this.action?.loud??1
      this.loud=mix(this.loud??loud,loud,ease(.05))
      let p=Mote.clip(kind,this.phase,this.sideYaw,this.loud)
      if(kind==='roll'){
        const w=this.action.wheel
        if(w){
          const angle=(w.phase%1)*Mote.tau
          p.somersault=angle-.115*Math.sin(angle)
        }else p.somersault*=this.action.dir
      }
      if(progress===null){
        p.blink=0
        p.headYaw=this.neck+.04*Math.sin(this.time*1.57)*(1-this.move)
      }
      if(this.from){
        this.elapsed+=dt
        const q=this.elapsed/this.duration
        const tail=p.tail
        const target=p
        p=blend(this.from,target,smooth(q))
        p.headYaw=mix(this.from.headYaw||0,target.headYaw||0,smooth(q))
        p.mouth=mix(this.from.mouth||0,target.mouth||0,smooth(q))
        for(const key of ['bubble','smile'])p[key]=mix(this.from[key]||0,target[key]||0,smooth(q))
        p.bank=(target.bank||0)+wrap(this.from.bank||0)*(1-smooth(q))
        p.somersault=(target.somersault||0)+wrap(this.from.somersault||0)*(1-smooth(q))
        p.twirl=(target.twirl||0)+(wrap(this.from.twirl||0)-wrap(target.twirl||0))*(1-smooth(q))
        p.fx=target.fx;p.loud=target.loud;p.fxTime=target.fxTime;p.hit=target.hit;p.hand=target.hand
        if(q<2)p.tail=tail.map((v,i)=>Mote.lerp(this.from.tail[i],v,smooth(q/(1+i/16))))
        else this.from=null
      }
      const since=this.time-this.blinkAt
      p.blink=Math.max(p.blink,smooth(since/.058)*(1-smooth((since-.087)/.113)))
      if(since>.22){
        this.blinkIndex++
        this.blinkAt+=this.blinkIndex%7===5?.34:2.52+2.75*cycle(this.blinkIndex*.618034)
      }
      p.head[2]-=.75*p.blink+2.8*this.lean
      p.shoulder[2]-=1.7*this.lean
      p.pitch+=.02*p.blink-.05*this.lean
      p.head[1]-=this.neck*8
      this.tailWave+=dt*(2.2+3.8*this.run)
      const sway=Math.sin(this.tailWave)*this.run*.24
      let joint=p.tail[0]
      for(let i=1;i<p.tail.length;i++){
        const a=p.tail[i],u=i/16,b=p.tail[i-1]
        const phi=-this.turn*.052*u+sway*u*u
        const X=a[0]-joint[0],Y=a[1]-joint[1],Z=a[2]-joint[2]
        const len=4.02/Math.max(.0001,length(X,Y,Z))
        joint=a
        p.tail[i]=[b[0]+len*(X*Math.cos(phi)-Y*Math.sin(phi)),
          b[1]+len*(Y*Math.cos(phi)+X*Math.sin(phi)),b[2]+len*Z]
      }
      if(p.hand!=null&&this.action?.point)this.aimPaws(p,this.action.point)
      this.applyGrip(p,dt)
      this.plant(p,dt)
      this.pose=p
    }
    aimPaws(p,point){
      const yaw=this.yaw+(p.twirl||0),c=Math.cos(yaw),s=Math.sin(yaw)
      // Map the click onto the floor at the bottom of the pads. Limit reach
      // so a late pointer event cannot stretch the foreleg across the screen.
      const x=(point.x-this.x)/unit,y=(this.y-point.y)/(unit*tilt)
      const a=Math.max(-64,Math.min(-30,x*c+y*s)),b=limit(y*c-x*s,18)
      const w=smooth((this.phase-.29)/.16)*(1-smooth((this.phase-.586)/.31))
      for(const l of p.legs)if(l.front&&(!p.hand||p.hand===l.side)){
        l.pad[0]=mix(l.pad[0],a,w)
        l.pad[1]=mix(l.pad[1],b+(p.hand?0:l.side*7.8),w)
      }
    }
    strikePoint(){
      const p=this.pose
      if(!(p.hit>.1))return null
      const yaw=this.yaw+(p.twirl||0),c=Math.cos(yaw),s=Math.sin(yaw)
      let x=0,y=0,n=0
      for(const l of p.legs)if(l.front&&(!p.hand||l.side===p.hand)){
        const [a,b]=l.pad
        x+=unit*(a*c-b*s);y-=unit*tilt*(a*s+b*c);n++
      }
      return {x:this.x+x/n,y:this.y+y/n}
    }
    plant(p,dt){
      if(p.tuck>.05||Math.abs(p.bank||0)>.05){
        this.contacts=0;this.feet.length=0;return
      }
      const angle=this.yaw+(p.twirl||0)
      const c=Math.cos(angle),s=Math.sin(angle)
      const excess=smooth((this.drive-305)/350)
      const pivot=smooth((Math.abs(this.rate)-2)/10)
      this.contacts=0
      for(let i=0;i<4;i++){
        const l=p.legs[i], [x,y,z]=l.pad
        // Shorten contact in a sprint. At extreme speed the leg recovers in flight.
        const lift=excess*6*smooth((Math.abs((l.q||0)-.13)-.022)/.091)
        const h=z+lift+4*pivot*(.6+.4*Math.cos(Mote.tau*(this.phase+i*.25)))
        const tx=this.x+unit*(x*c-y*s),ty=this.y-unit*tilt*(x*s+y*c)
        const f=this.feet[i]??={x:tx,y:ty,lock:false,h:0,step:0}
        if(l.front&&(p.gripWeight||0)>.018){
          // An object-held forepaw is not a floor contact.
          f.x=tx;f.y=ty;f.lock=false;f.step=0;f.skip=false;f.h=0
          continue
        }
        const X=(f.x-this.x)/unit,Y=(this.y-f.y)/(unit*tilt)
        const localX=X*c+Y*s,localY=Y*c-X*s
        const err=length(localX-x,localY-y)
        const striking=l.front&&p.hand!=null&&(!p.hand||p.hand===l.side)&&p.swipe>.01
        const swing=h>padHeight+.40||striking||(!p.curl&&p.hand==null&&Math.abs(Math.sin((p.twirl||0)/2))>.05)
        const release=err>10||Math.abs(localY-y)>6||this.move<.23&&err>1
        if(f.lock&&(swing||release)){
          f.lock=false
          if(!swing){
            f.step=1;f.startX=f.x;f.startY=f.y
            if(this.drive>305)f.skip=true
          }
        }
        if(!f.lock){
          if(swing){f.step=0;f.skip=false}
          if(f.skip||err>20)f.step=0
          if(f.step>0){
            f.step=Math.max(0,f.step-dt/.078)
            const u=smooth(1-f.step)
            f.x=mix(f.startX,tx,u);f.y=mix(f.startY,ty,u)
            f.h=4.2*Math.sin(Math.PI*f.step)
          }else{
            f.x=tx;f.y=ty;f.h=f.skip?4:0
          }
          f.lock=!swing && !f.step && !f.skip
        }
        if(f.lock)this.contacts++
        const A=(f.x-this.x)/unit,B=(this.y-f.y)/(unit*tilt)
        l.pad=[A*c+B*s,B*c-A*s,Math.max(h,padHeight+f.h)]
      }
    }
  }
})()
