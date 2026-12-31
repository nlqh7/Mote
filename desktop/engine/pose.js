// Local space in hundredths of a standing cat. +x rump, +y far side, +z up.
const Mote = (() => {
  const tau = Math.PI*2, sin = t => Math.sin(t*tau), cos = t => Math.cos(t*tau)
  const clamp = t => Math.min(1,Math.max(0,t)), mix = (a,b,t) => a+(b-a)*t
  const lerp = (a,b,t) => a.map((v,i)=>mix(v,b[i],t))
  const cycle = t => t-Math.floor(t)
  const smooth = t => clamp(t)**2*(3-2*clamp(t))
  function hermite(a,b,u,v,t) {
    return mix(a,b,smooth(t))+t*(1-t)*((1-t)*u-t*v)
  }
  // Cyclic Hermite animation with nonuniform timing, continuous across frame 0.
  function spline(keys,t) {
    const n=keys.length, at=i=>keys[(i+n)%n], time=i=>at(i)[0]+Math.floor(i/n)
    let k=0
    while(k<n-1 && time(k+1)<=t) k++
    const h=time(k+1)-time(k)
    return at(k).slice(1).map((a,j)=>{
      const slope=i=>h*(at(i+1)[j+1]-at(i-1)[j+1])/(time(i+1)-time(i-1))
      return hermite(a,at(k+1)[j+1],slope(k),slope(k+1),(t-time(k))/h)
    })
  }
  // shoulder x,z · pelvis x,z · lumbar arch · skull x,z · pitch in radians.
  const gallop=[
    [0,   -14,31, 13,36, 2.4, -26,55,-.04],
    [.14, -17,33, 17,32, 1.2, -28,57, .014],
    [.30, -22,39, 22,29,  .4, -34,62, .175],
    [.44, -22,37, 23,30, -.6, -33.6,60, .28],
    [.58, -20,33, 20,34, -.2, -32,56, .215],
    [.71, -16,29, 15,38, 1.6, -28,52, .113],
    [.86, -13,30, 12,40, 2.75,-25,53, .026]
  ]
  const periods={idle:4,walk:.72,run:.44}
  const strides={idle:0,walk:45,run:154}
  const padHeight=6.7
  function foot(kind,p,front,side) {
    const run=kind==='run', near=side<0
    const duty=run?(front?.305:.246):.593
    const offset=run?(front?.49:.006)+(near?.021:-.021):(front?.244:.976)+(near?0:.5)
    const q=cycle(p-offset), stride=strides[kind]
    const home=front?-18.8:15.8
    const start=run?(front?-51:-7.1)+(near?-2.3:2.3):home-stride*duty/2
    const swing=(q-duty)/(1-duty), air=kind!=='idle' && swing>0
    let x=home,z=padHeight,roll=0
    if(kind!=='idle') x=start+q*stride
    if(air) {
      // Lift the wrist first. Let the hind toes trail through push-off.
      const lift=run?(front?12.5:11.3):7.7
      const split=run?(front?.155:.13):(front?.216:.305)
      const reach=run?(front?-9:32.6):start+duty*stride+.9
      const peak=run?(front?.85:.785):.89
      const back=run?start-2:start-.35
      const a=swing, L=stride*(1-duty)
      if(a<split) x=hermite(start+duty*stride,reach,L*split,0,a/split)
      else if(a<peak) x=mix(reach,back,smooth((a-split)/(peak-split)))
      else x=hermite(back,start,0,L*(1-peak),(a-peak)/(1-peak))
      z+=lift*Math.sin(Math.PI*a)**(run?1.62:1.37)*(1+(run?.1:.15)*sin(a))
      roll=(front?1:-1)*Math.sin(Math.PI*a)**2*(run?1:.76)
    }
    return {front,side,air,q,roll,pad:[x,side*(run?(front?8.9:9.7):(front?11.7:11.15)),z]}
  }
  function pose(kind,phase) {
    const p=cycle(phase),run=kind==='run', walk=kind==='walk'
    const wave=cos(2*p-.16), breath=sin(p)
    const [sx,sz,hx,hz,arch,x,z,pitch]=run?spline(gallop,p):
      walk?[-18.5-.95*sin(2*p),35.5+2.1*wave,19.5,33.3-1.8*wave,.7+.6*sin(2*p),-27.8-.82*sin(2*p),61+1.78*cos(2*p-.26),.012+.031*sin(2*p)]:
        [-18,35+.62*breath,19,33.3,.75,-26.8,61+.87*breath,.012*sin(p-.18)]
    const shoulder=[sx,0,sz], hip=[hx,0,hz], head=[x,0,z]
    const spine=lerp(shoulder,hip,.53)
    spine[2]+=arch
    if(walk){
      shoulder[1]=1.65*sin(p+.19)
      hip[1]=-1.9*sin(p+.1)
      head[1]=1.25*sin(p+.135)
    }
    const legs=[]
    for(const side of [-1,1]) for(const front of [true,false]) {
      const leg=foot(kind,p,front,side)
      const root=(front?shoulder:hip).slice()
      root[1]=side*(front?5.8:6.8)+.48*root[1]
      root[0]+=(leg.pad[0]-root[0])*(front?.14:.18)
      root[2]-=2+(walk?side*1.45*sin(p+(front?0:.38)):0)
      legs.push({...leg,root})
    }
    // Integrate tangent angles so that the tail cannot change length on a turn.
    const tail=[[hx+10,0,hz+3]]
    for(let i=0;i<16;i++) {
      const u=(i+.5)/16, delay=p-.255*u+(run?.137:walk?.49:0)
      const angle=run?.36+.153*cos(delay-.225)+.175*u+.233*sin(delay-.175)*u-.116*sin(u*.83):
        .488+1.39*(1-(1-u)**1.45)+(walk?.20*cos(2*p-.31*u+.215):.082*sin(delay+.24))
      const sway=run?.235*sin(delay+.12)*(.42+.58*u):walk?.295*sin(p-.19*u+.18)*u:(.23+.28*u)*sin(delay+.42)*u+.042
      const [a,b,c]=tail[i], len=4.02
      tail.push([a+len*Math.cos(angle)*Math.cos(sway),b+len*Math.sin(sway),c+len*Math.sin(angle)*Math.cos(sway)])
    }
    const resting=kind==='idle'
    const pulse=(center,width)=>Math.exp(-(((p-center)/width)**2))
    const ears=resting?[pulse(.44,.019)+.48*pulse(.508,.015),.62*pulse(.47,.024)]:[0,0]
    const blink=resting?smooth((p-.632)/.021)*(1-smooth((p-.664)/.036)):0
    if(resting){
      head[1]=.95*sin(p)
      head[2]-=blink*.15
    }
    return {shoulder,spine,hip,head,pitch,legs,tail,blink,ears,gallop:run?1:0,seated:0,headYaw:resting?.042*sin(p):0}
  }
  function blend(a,b,t) {
    const out={}
    for(const k of ['head','shoulder','spine','hip']) out[k]=lerp(a[k],b[k],t)
    for(const k of ['pitch','blink','gallop','seated']) out[k]=mix(a[k],b[k],t)
    for(const k of ['curl','lift','swipe','reach','smile','lids','tuck'])out[k]=mix(a[k]||0,b[k]||0,t)
    out.ears=lerp(a.ears,b.ears,t)
    out.tail=a.tail.map((v,i)=>lerp(v,b.tail[i],t))
    out.legs=a.legs.map((l,i)=>{
      const r=b.legs[i]
      return {...(t<.5?l:r),pad:lerp(l.pad,r.pad,t),root:lerp(l.root,r.root,t),roll:mix(l.roll,r.roll,t)}
    })
    return out
  }
  return {pose,blend,periods,strides,lerp,mix,smooth,clamp,cycle,tau,padHeight}
})()

// Additional motions share the same spine, feet, head and tail as locomotion.
;(() => {
  const {smooth,clamp,tau,lerp,pose}=Mote
  Object.assign(Mote.periods,{sit:4,loading:3.2,lieDown:2.1,sleep:3.6,wake:2.8,
    pawLeft:.42,pawRight:.42,pawBoth:.52,spinFall:3.6,purr360:2.6,stretch:2.8,meow:1.1,roll:.64})
  function rest(p,sit,curl,reach,t) {
    const wave=Math.sin(t*tau)
    const shape=(v,a,b,c)=>lerp(lerp(lerp(v,a,sit),b,curl),c,reach)
    p.curl=curl*(1-reach)
    p.reach=reach
    p.seated=sit*(1-curl)*(1-reach)
    p.shoulder=shape(p.shoulder,[-12,0,39],[-16,0,15],[-12,0,19])
    p.spine=shape(p.spine,[.5,0,32],[1,2,18.6+wave*.78],[4,0,26])
    p.hip=shape(p.hip,[14,0,13.75],[16,1,13.9+wave*.32],[22,0,39])
    p.head=shape(p.head,[-15,0,71+wave],[-25,1,20+wave*.55],[-24,0,32+wave])
    if(p.curl)p.twirl=(p.twirl||0)-.29*p.curl
    p.headYaw+=p.curl*.83+p.seated*.39
    p.pitch+=-.19*p.curl+.29*reach
    if(p.curl)p.ears=[.65*p.curl,.08*p.curl]
    for(const l of p.legs){
      const f=l.front,s=l.side
      l.root=(f?p.shoulder:p.hip).slice();l.root[1]+=s*6.4
      l.pad=shape(l.pad,[f?-17:-1,s*10.5,6.7],[f?-12:7,s*7,6.7],[f?-50:17,s*10,6.7])
    }
    const low=Math.max(sit,curl)*(1-reach)
    const base=p.tail
    p.tail=[[p.hip[0]+9,p.hip[1]-2,p.hip[2]+3]]
    for(let i=1;i<=16;i++){
      const u=(i-.5)/16
      const sweep=-u*(1.29+.105*wave+1.99*curl)-.51-.78*curl
      const drop=-.92*smooth(((.525-.165*curl)-u)/.42)+(.62-.37*curl)*smooth((u-.69)*3)+.066*wave*u*u
      const angle=.85+1.04*(1-(1-u)**2)+.25*Math.sin((t-u*.22)*tau)*u
      const d=shape(base[i].map((v,j)=>v-base[i-1][j]),
        [4.02*Math.cos(drop)*Math.cos(sweep),4.02*Math.cos(drop)*Math.sin(sweep),4.02*Math.sin(drop)],
        [4.02*Math.cos(drop)*Math.cos(sweep),4.02*Math.cos(drop)*Math.sin(sweep),4.02*Math.sin(drop)],
        [4*Math.cos(angle),.36*wave,4*Math.sin(angle)])
      const prev=p.tail[i-1],len=4.02/Math.hypot(...d)
      if(low>.7&&prev[2]+len*d[2]<3.4)d[2]=Math.min(0,(3.4-prev[2])/len)
      p.tail.push(prev.map((v,j)=>v+4.02*d[j]/Math.hypot(...d)))
    }
  }
  Mote.meow=function(p,t,volume=1){
    const rise=smooth(t/.20),fade=1-smooth((t-.68)/.29)
    const open=rise*fade,amount=.45+.55*volume
    const smile=smooth((t-.085)/.105)*(1-smooth((t-.69)/.14))
    p.pitch+=.49*open*amount
    p.head[2]+=3.3*open*amount
    p.head[0]+=2.8*open
    p.blink=Math.max(p.blink,smile)
    p.smile=smile
    p.mouth=open*(.38+.62*volume)
    p.bubble=(.66+.34*volume)*smooth((t-.018)/.165)*(1-smooth((t-.745)/.225))
    p.loud=volume
    p.ears=p.ears.map(f=>f+.24*open)
    if(p.bubble>.01)p.fx='meow'
    return p
  }
  Mote.clip=function(kind,phase,yaw=0,volume=1){
    // Turn the chin outwards in resting poses. Mirror the shoulder wind-up
    // on the far side of the camera while keeping the requested paw.
    if(Math.cos(yaw)<0&&(kind.startsWith('paw')||['sleep','wake','lieDown','sit','loading','spinFall'].includes(kind))){
      const other=kind==='pawLeft'?'pawRight':kind==='pawRight'?'pawLeft':kind
      const p=Mote.clip(other,phase,Math.asin(Math.sin(yaw)))
      if(p.hand)p.hand*=-1
      for(const a of [p.head,p.hip,p.spine,p.shoulder,...p.tail])a[1]*=-1
      p.ears.reverse()
      p.legs=[2,3,0,1].map(i=>{
        const l=p.legs[i]
        l.side*=-1;l.root[1]*=-1;l.pad[1]*=-1
        return l
      })
      p.twirl=-(p.twirl||0);p.bank=-(p.bank||0);p.headYaw*=-1
      return p
    }
    if(kind in Mote.strides)return pose(kind,phase)
    const t=clamp(phase),r=(a,b)=>smooth((t-a)/(b-a))
    const window=(a,b,c,d)=>r(a,b)*(1-r(c,d))
    const wave=Math.sin(t*tau), p=pose('idle',t)
    p.blink=0
    if(kind==='sit'||kind==='loading'){
      rest(p,1,0,0,t)
      p.blink=window(.58,.606,.618,.65)
      p.headYaw+=.12*wave
      if(kind==='loading'){
        p.head[2]+=1.8*Math.cos(t*tau*2)
        p.headYaw+=.065*Math.sin(t*tau*2)
        p.fx='loading'
      }
    }else if(['sleep','lieDown','wake','stretch','roll'].includes(kind)){
      const rise=kind==='wake',down=kind==='lieDown'
      if(kind==='roll'){
        // Roll forward around the lateral axis with the paws tucked inside.
        rest(p,0,1,0,t)
        p.tuck=1;p.twirl=0
        p.somersault=tau*t-.115*wave
        p.pitch=-.43
        p.headYaw=.12
        p.head=[-12,-1,21];p.spine=[4,0,34];p.hip=[12,1,24];p.shoulder=[-7,0,18]
        for(const l of p.legs){
          l.root=[l.front?-6:8,l.side*6,20]
          l.pad=[l.front?-7:4,l.side*7,10]
        }
        p.tail=p.tail.map((_,i)=>{
          const a=2.92*i/16
          return [22*Math.cos(a),-16*Math.sin(a),27-18*Math.sin(a)]
        })
        p.blink=window(.1,.19,.56,.74)
      }else{
        const curl=rise?1-r(.218,.397):down?r(.43,.735):kind==='sleep'?1:0
        const stretch=rise?window(.333,.48,.645,.817):kind==='stretch'?1:0
        rest(p,down?r(.045,.27):0,curl,stretch,t)
        if(down){
          // First settle on the haunches, then lower the chest, then the chin.
          p.blink=window(.183,.225,.245,.307)+r(.71,.86)
          p.head[2]+=5*window(.475,.65,.68,.84)
          p.head[0]-=5*window(.41,.57,.61,.735)
          p.shoulder[2]-=4*window(.43,.58,.63,.74)
          p.lids=r(.68,.86)
        }else if(rise){
          p.head[2]+=9*window(.04,.185,.22,.39)-3.5*stretch
          p.headYaw-=.21*window(.06,.19,.24,.38)
          p.blink=1-r(.012,.107)+window(.395,.495,.62,.752)
          p.hip[2]+=3.5*stretch
          p.pitch+=.09*stretch
          p.lids=1-r(0,.1)
        }else if(kind==='stretch'){
          p.head[0]-=2.4*wave
          p.head[2]-=2*wave
          p.hip[2]+=2*wave
          p.blink=window(.486,.524,.545,.591)
        }else{
          p.blink=1;p.lids=1
        }
        if(p.lids>.01)p.fx='sleep'
      }
    }else if(kind.startsWith('paw')){
      const both=kind==='pawBoth',hand=both?0:kind==='pawLeft'?-1:1
      const up=window(0,.252,.29,.47),strike=window(.29,.465,.55,.93)
      const push=window(.04,.285,.31,.48)
      const load=window(.355,.506,.552,.976),rebound=window(.58,.8,.81,1)
      p.lift=up;p.swipe=strike;p.hand=hand
      p.shoulder[0]+=5*push-10*load
      p.shoulder[1]-=hand*4.4*up
      p.shoulder[2]+=(both?19:7)*push-11*load
      p.spine[1]-=hand*2.7*up
      p.spine[2]+=6*push-4*load
      p.hip[2]-=3*push-1.8*load
      p.head[0]+=4*push-8*load
      p.head[1]-=hand*4.2*up
      p.head[2]+=(both?15:7)*push-(both?17:14)*load+2*rebound
      const oblique=smooth(Math.abs(Math.cos(yaw))*1.8)
      p.twirl=(both?.38*oblique:-hand*.16)*up
      p.headYaw+=hand*.14*up
      p.pitch+=.105*push-.135*load
      p.ears=[.33*load,.38*load]
      for(const l of p.legs){
        const side=l.side
        if(!l.front){l.root[2]-=3*push;continue}
        l.root=[p.shoulder[0],p.shoulder[1]+side*7,p.shoulder[2]-1]
        if(hand&&side!==hand)continue
        const scoop=window(.01,.18,.25,.46)
        const high=window(.052,.265,.28,.454)
        l.pad[0]-=(both?4:hand<0?-6:14)*up+34*strike+9*window(.27,.372,.375,.456)
        l.pad[1]+=side*((both?31:35)*high+(both?-3:-6)*strike)
        l.pad[2]+=(both?60:hand<0?55:48)*high+6*scoop+6*window(.60,.68,.73,.92)
        l.roll=.62*up+.3*rebound
      }
      // Bend from the base with a lag at the tip, conserving each link.
      const restTail=p.tail
      p.tail=[[p.hip[0]+10,0,p.hip[2]+3]]
      for(let i=1;i<=16;i++){
        const u=i/16,a=restTail[i],b=restTail[i-1]
        const swing=.32*window(.02+.09*u,.246+.07*u,.28+.09*u,.48+.09*u)
          -.32*window(.32+.074*u,.49+.08*u,.54+.08*u,.915+.07*u)
        const angle=Math.atan2(a[2]-b[2],a[0]-b[0])-swing-(both?.67*(1-oblique)*up:0)
        const bank=(both?.43*oblique:hand<0?.76*oblique:.16)*up*(.45+.55*u)
        const [x,y,z]=p.tail[i-1]
        p.tail.push([x+4.02*Math.cos(angle)*Math.cos(bank),y+4.02*Math.sin(bank),z+4.02*Math.sin(angle)*Math.cos(bank)])
      }
      p.hit=window(.427,.466,.539,.685)
    }else if(kind==='meow'){
      Mote.meow(p,t,volume)
    }else if(kind==='purr360'||kind==='spinFall'){
      const fall=kind==='spinFall'
      const spin=fall?r(.025,.44):r(.12,.74)
      p.twirl=tau*spin*(fall?2:1)
      const action=fall?window(.02,.19,.38,.46):window(.04,.15,.78,.95)
      const step=pose('walk',spin*3)
      for(let i=0;i<4;i++){
        const l=p.legs[i]
        l.pad=lerp(l.pad,step.legs[i].pad,action*.7)
        l.pad[2]+=action*(fall?8:2)
      }
      p.headYaw+=action*.24
      p.head[1]+=3.2*Math.sin(t*tau*11)*action
      p.blink=fall?window(.78,.865,.89,.96):action
      p.smile=fall?0:action
      if(fall){
        const flop=window(.45,.575,.754,.915)
        rest(p,0,flop,0,t)
        p.twirl-=.33*flop
        p.bank=flop*(2.77+.14*Math.sin(t*tau*5))
        p.head[2]+=flop*5
        p.headYaw-=flop*1.68
        p.pitch-=.08*flop
        p.tail=p.tail.map((a,i)=>lerp(a,[p.hip[0]+7+i*3.95,0,25+4*Math.sin(i*.22+t*16)],flop))
        for(const l of p.legs){
          const kick=Math.sin(t*tau*7+l.side*1.4+(l.front?0:2))
          l.pad[0]+=flop*(l.front?-9:15)+6*flop*kick
          l.pad[2]-=flop*(16+6*kick)
        }
        if(t>.195&&t<.87)p.fx=flop>.34?'stars':'dizzy'
      }else if(action>.2)p.fx='heart'
    }
    p.fxTime=t
    return p
  }
})()
