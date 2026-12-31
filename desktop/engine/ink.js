// Build a silhouette from swept, tapering sections in orthographic projection.
// A section chain has one distance buffer. Only anatomical joins are softened.
Mote.Ink=class {
  constructor(resolution=72) {
    this.s=resolution/100
    this.w=Math.ceil(2.32*resolution)
    this.h=Math.ceil(1.67*resolution)
    this.ox=Math.floor(this.w/2)
    this.oy=Math.floor(resolution*1.24)
    this.field=new Float32Array(this.w*this.h)
    this.part=new Float32Array(this.field.length).fill(1000)
    this.filtered=new Float32Array(this.field.length)
    this.links=new Int32Array(this.field.length*2)
    this.vertices=new Float32Array(this.field.length*4)
    this.bounds()
  }
  bounds(){
    this.x0=this.w; this.y0=this.h; this.x1=this.y1=0
  }
  section(a,b) {
    const [x,y,r]=a, dx=b[0]-x,dy=b[1]-y,dr=b[2]-r
    const len2=dx*dx+dy*dy, denom=len2-dr*dr
    if(denom<=0 && len2+dr*dr>0) return this.section(dr>0?b:a,dr>0?b:a)
    const ext=Math.max(r,b[2])+this.margin
    const l=Math.max(0,Math.floor(Math.min(x,b[0])-ext)), right=Math.min(this.w-1,Math.ceil(Math.max(x,b[0])+ext))
    const top=Math.max(0,Math.floor(Math.min(y,b[1])-ext)),bot=Math.min(this.h-1,Math.ceil(Math.max(y,b[1])+ext))
    this.x0=Math.min(l,this.x0);this.x1=Math.max(right,this.x1)
    this.y0=Math.min(top,this.y0);this.y1=Math.max(bot,this.y1)
    const f=this.part, slope=denom>0?dr/Math.sqrt(denom):0, inv=len2?1/len2:0
    for(let j=top;j<=bot;j++){
      const v=j-y
      for(let i=l,n=j*this.w+l;i<=right;i++,n++){
        const u=i-x
        const t=Math.max(0,Math.min(1,(dx*u+dy*v+slope*Math.abs(dx*v-dy*u))*inv))
        const X=u-t*dx,Y=v-t*dy
        const d=Math.sqrt(X*X+Y*Y)-r-dr*t
        if(d<f[n])f[n]=d
      }
    }
  }
  sweep(points,softness) {
    if(this.occluders){
      // Keep a short 3D profile only for overlap tests on moving paws.
      for(let i=1;i<points.length;i++){
        const a=points[i-1],b=points[i]
        const n=Math.ceil(Math.hypot(b[0]-a[0],b[1]-a[1],b[2]-a[2])/3)||1
        for(let j=i===1?0:1;j<=n;j++){
          const q=Mote.lerp(a,b,j/n)
          this.occluders.push([...this.project(q),q[3]*q[3],this.depth(q)])
        }
      }
    }
    const k=softness*this.s
    this.margin=k+1.5
    const pts=points.map(p=>{
      const [x,y]=this.project(p)
      return [this.ox+x*this.s,this.oy+y*this.s,p[3]*this.s]
    })
    for(let i=1;i<pts.length;i++)this.section(pts[i-1],pts[i])
    const a=this.field,b=this.part
    for(let j=this.y0;j<=this.y1;j++) {
      for(let i=j*this.w+this.x0,end=j*this.w+this.x1;i<=end;i++){
        const h=Math.max(0,k-Math.abs(a[i]-b[i]))
        a[i]=Math.min(a[i],b[i])-.25*h*h/k
        b[i]=1000
      }
    }
    this.bounds()
  }
  // Round local creases before tracing, never blur the final alpha or rim.
  round() {
    const w=this.w,f=this.field,b=this.filtered
    const passes=Math.max(2,Math.round(4.3*this.s*this.s))
    for(let pass=0;pass<passes;pass++){
      for(let n=w;n<f.length-w;n++) b[n]=(f[n-1]+2*f[n]+f[n+1])*.25
      for(let n=2*w;n<f.length-2*w;n++) f[n]=(b[n-w]+2*b[n]+b[n+w])*.25
    }
  }
  // Directed edge crossings. Trace every closed loop (including negative space).
  contours(ctx) {
    const f=this.field,w=this.w,L=this.links,V=this.vertices,s=this.s
    L.fill(-1)
    let first=L.length,last=0
    for(let j=0;j<this.h-1;j++)for(let i=0,n=j*w;i<w-1;i++,n++){
      const a=f[n],b=f[n+1],c=f[n+w+1],d=f[n+w]
      const mask=(a<0)|((b<0)<<1)|((c<0)<<2)|((d<0)<<3)
      if(!mask||mask===15)continue
      const top=2*n,left=top+1,right=top+3,bottom=top+2*w
      first=Math.min(first,top); last=Math.max(last,bottom)
      if((a<0)!==(b<0)){V[top*2]=(i+a/(a-b)-this.ox)/s;V[top*2+1]=(j-this.oy)/s}
      if((a<0)!==(d<0)){V[left*2]=(i-this.ox)/s;V[left*2+1]=(j+a/(a-d)-this.oy)/s}
      switch(mask){
        case 1:L[top]=left;break
        case 2:L[right]=top;break
        case 3:L[right]=left;break
        case 4:L[bottom]=right;break
        case 5:case 10:{
          const separate=a*c<=b*d
          if(mask===5){L[top]=separate?left:right;L[bottom]=separate?right:left}
          else{L[left]=separate?top:bottom;L[right]=separate?bottom:top}
          break
        }
        case 6:L[bottom]=top;break
        case 7:L[bottom]=left;break
        case 8:L[left]=bottom;break
        case 9:L[top]=bottom;break
        case 11:L[right]=bottom;break
        case 12:L[left]=right;break
        case 13:L[top]=right;break
        case 14:L[left]=top;break
      }
    }
    ctx.beginPath()
    this.areas=[]
    for(let seed=first;seed<=last;seed++){
      if(L[seed]<0)continue
      const second=L[seed]*2
      let i=seed,area=0
      do{
        const next=L[i]
        if(next<0)throw Error('Open silhouette at viewport edge')
        const x=V[2*i],y=V[2*i+1],u=V[2*next],v=V[2*next+1]
        if(i===seed)ctx.moveTo((x+u)/2,(y+v)/2)
        else ctx.quadraticCurveTo(x,y,(x+u)/2,(y+v)/2)
        area+=x*v-y*u
        L[i]=-1
        i=next
      }while(i!==seed)
      const p=seed*2
      ctx.quadraticCurveTo(V[p],V[p+1],(V[p]+V[second])/2,(V[p+1]+V[second+1])/2)
      ctx.closePath()
      this.areas.push(area/2)
    }
  }
  body(p) {
    const {lerp}=Mote,{head,hip,spine,shoulder,legs}=p
    const add=(a,x,y,z,r)=>[a[0]+x,a[1]+y,a[2]+z,r]
    const curl=p.curl||0
    this.sweep([[...shoulder,16.1],[...spine,16.15+1.8*curl],[...hip,17.85-1.6*curl]],7)
    this.sweep([add(shoulder,-2,0,2,14.75),add(lerp(shoulder,head,.53),-1,0,0,14),[...head,16]],10)
    if(p.seated>.01){
      const r=p.seated
      this.sweep([add(hip,-5,-4,-1,14.4*r),add(hip,-13,-8,-3,13.15*r),add(shoulder,-3,-5,-26*r,12.7*r)],7)
      this.sweep([add(shoulder,0,0,-1,12*r),add(shoulder,-5,2,-26*r,13.6*r)],5.5)
    }
    // The lateral cheek span is independent of the skull's profile radius.
    const skull=this.skull
    this.sweep([skull(-.6,-3.85,-2,20.2),skull(-.6,3.85,-2,20.2)],6)
    for(const side of [-1,1]) {
      const f=p.ears[side<0?0:1]
      const ear=(x,y,z,r)=>skull(x+f*2,side*(y+f*4),z*(1-.28*(p.tuck||0)-.11*curl)-f*3,r)
      this.sweep([skull(0,side*10,8,11.4),ear(.55,12.2,16,9.3),
        ear(1.55,13,23,6.9),ear(2.2,13.6,29,4.2),ear(2.45,13.75,34,1.5)],3.5)
    }
    const tail=p.tail.map((a,i)=>[...a,1.83+3.55*(1-i/16)**.95])
    this.sweep(tail,6.5)
    this.backdrop=this.occluders;this.occluders=null
    this.paths=[]
    for(const leg of legs) {
      const {front,root,pad,roll}=leg
      const dx=pad[0]-root[0],lift=Math.max(0,pad[2]-Mote.padHeight)
      const flex=Math.max(.15,1-Math.abs(dx)/32)
      const joint=lerp(root,pad,.54)
      joint[0]+=(front?1:-1)*(3.5+.32*Math.min(14,lift))*flex+1.2
      joint[2]+=front?-1:1.4
      const extended=p.gallop*Mote.smooth((-dx-5)/14)
      const folded=p.gallop*Mote.smooth((dx+2)/13)
      const wrist=add(pad,roll*1.15-dx*.095+(front?1.25:2.8)+extended*3.2,0,
        3.5+Math.abs(roll)*1.9-extended*2,6.18)
      if(!front)joint[0]+=3.6*folded
      const toe=add(pad,(front?-4.42:4.75)+roll*1.2+(front?0:folded*2.2),0,.76+Math.abs(roll)*2.45-extended*.68,6.13-extended*.41)
      if(front)joint[2]-=extended*2.1
      const heel=add(pad,front?0:-folded*2.55,0,.2,6.52+(front?0:folded*.72))
      const strength=front&&(!p.hand||leg.side===p.hand)?p.lift||0:0
      if(strength){
        joint[0]-=strength*8
        joint[2]-=strength*4
        wrist[0]+=strength*2
        wrist[1]-=leg.side*strength*4
        wrist[2]-=strength*6
        toe[0]+=strength*3.8
        toe[1]+=leg.side*strength*1.65
      }
      if(front&&p.reach){
        joint[2]-=3.6*p.reach
        joint[0]+=2*p.reach
      }
      const chain=[[...root,front?9.85:11.35],[...joint,front?7.65:8.2],wrist,heel,toe]
      this.paths.push(chain)
      this.sweep(chain,front?5.2:5.8)
    }
  }
  // Short occlusion strokes follow projected joint tangents. Fade into the
  // body at either end, and disappear when the limb faces away.
  contourLine(ctx,pts,width,opacity){
    if(opacity<.01)return
    const sides=[[],[]]
    for(let i=0;i<pts.length;i++){
      const [x,y]=pts[i],a=pts[Math.max(i-1,0)],b=pts[Math.min(i+1,pts.length-1)]
      const dx=b[0]-a[0],dy=b[1]-a[1]
      const w=width*Math.sin(i*Math.PI/(pts.length-1))/Math.max(.01,Math.hypot(dx,dy))*.5
      sides[0].push([x-dy*w,y+dx*w])
      sides[1].unshift([x+dy*w,y-dx*w])
    }
    ctx.beginPath()
    for(const list of sides){
      ctx.lineTo(...list[0])
      for(let i=1;i<list.length-1;i++){
        const [x,y]=list[i],[a,b]=list[i+1]
        ctx.quadraticCurveTo(x,y,(x+a)*.5,(y+b)*.5)
      }
      ctx.lineTo(...list.at(-1))
    }
    ctx.fillStyle=(this.ginger?'rgba(103,43,10,':'rgba(254,249,242,')+opacity+')'
    ctx.fill()
  }
  pawEdge(ctx,chain,weight){
    const centers=chain.map(a=>[...this.project(a),a[3],this.depth(a)])
    const samples=[]
    for(let i=1;i<centers.length;i++){
      const a=centers[i-1],b=centers[i]
      const n=Math.max(1,Math.ceil(Math.hypot(b[0]-a[0],b[1]-a[1])/2.5))
      for(let j=0;j<n;j++)samples.push(Mote.lerp(a,b,j/n))
    }
    samples.push(centers.at(-1))
    for(const sign of [-1,1]){
      let run=[]
      const finish=()=>{
        if(run.length>=4)this.contourLine(ctx,run,1.45,.39*weight)
        run=[]
      }
      for(let i=0;i<samples.length;i++){
        const [x,y,r,d]=samples[i]
        const a=samples[Math.max(0,i-2)],b=samples[Math.min(i+2,samples.length-1)]
        const k=sign*r/Math.max(.01,Math.hypot(b[0]-a[0],b[1]-a[1]))
        const u=x+k*(b[1]-a[1]),v=y-k*(b[0]-a[0])
        let depth=-Infinity
        for(const [cx,cy,r2,z] of this.backdrop){
          const h=r2-(u-cx)**2-(v-cy)**2
          if(h>0)depth=Math.max(depth,z+Math.sqrt(h))
        }
        if(Number.isFinite(depth)&&d+3>depth)run.push([u,v])
        else finish()
      }
      finish()
    }
  }
  accents(ctx,p,yaw){
    const head=yaw+(p.headYaw||0),front=Math.sin(yaw),side=Math.cos(yaw),f=Math.sin(head),s=Math.cos(head)
    const [x,y]=this.project(this.skull(-.6,0,-2))
    const arc=(x,y,w,h,a,b,alpha)=>this.contourLine(ctx,Array.from({length:13},(_,i)=>{
      const t=Mote.mix(a,b,i/12)
      return [x+w*Math.cos(t),y+h*Math.sin(t)]
    }),1.16,alpha)
    if(f>0){
      for(const side of [-1,1]){
        const a=side===1?0:Math.PI
        arc(x,y,20+3.8*f,20,a-.42*side,a+1.27*side,.27*Mote.smooth((f+.54*side*s-.3)*2))
      }
      arc(x,y,18,18,-2.08,-1.06,.25*Mote.smooth((f-.85)*7))
    }
    if(front<0){
      const points=(this.soft?this.softTail:p.tail).map(this.project)
      for(const sign of [-1,1]){
        const line=points.map(([x,y],i)=>{
          const a=points[Math.max(i-1,0)],b=points[Math.min(i+1,16)]
          const u=b[0]-a[0],v=b[1]-a[1]
          const k=sign*(5.48-.22*i)/Math.max(.2,Math.hypot(u,v))
          return [x-v*k,y+u*k]
        })
        this.contourLine(ctx,line,1.08,.27*Mote.smooth(-front*1.7))
      }
      const [u,v]=points[16]
      arc(u,v,2,2,Math.PI,Math.PI*2,.2*Mote.smooth(-front*1.7))
    }
    if(this.soft)return
    p.legs.forEach((l,i)=>{
      if(this.backdrop&&l.front&&(!p.hand||p.hand===l.side)){
        this.pawEdge(ctx,this.paths[i],Math.max(p.lift,p.swipe))
        return
      }
      const strength=Mote.smooth((-side*l.side-.1)*1.8)*(l.front?1:1-p.seated)*(1-(p.curl||0))
      if(!strength)return
      const chain=this.paths[i]
      const [a,b,c,d]=chain.map(this.project)
      const inner=(l.front?1:-1)*Math.sign(side)
      const k=(front*(l.front?1:-1)>.1?1:-1)*inner
      const edge=(A,B,r)=>{
        const dx=B[0]-A[0],dy=B[1]-A[1],w=k*r/Math.max(1,Math.hypot(dx,dy))
        return [(A[0]+B[0])*.5+w*dy,(A[1]+B[1])*.5-w*dx]
      }
      const pts=[edge(a,b,9.1),edge(b,c,7.5),edge(c,d,6.6),[d[0]+k*5.5,d[1]+2.4]]
      const other=p.legs[(i+2)%4]
      const overlap=Mote.smooth(1.2-Math.abs(l.pad[0]-other.pad[0])*.058)
      this.contourLine(ctx,pts,1.16,.28*strength*(1-.8*p.gallop)*Mote.smooth(Math.abs(front*(l.front?1:-1)-.1)*8)*Math.max(overlap*.8,Math.abs(front)))
    })
  }
  face(ctx,p,yaw,size){
    const front=Math.sin(yaw),side=Math.cos(yaw)
    const ink=this.ginger?'#291306':'#070707'
    for(const sign of [-1,1]){
      const visible=p.somersault||p.bank?this.depth(this.skull(-.926,sign*.439,0))-this.depth(p.head):
        .926*front-sign*.439*(side*Math.cos(p.bank||0)+.4*Math.sin(p.bank||0))
      if(visible<.07)continue
      const [x,y]=this.project(this.soft?this.skull(Mote.softEye[0]+1.45*Math.abs(side),-sign*Mote.softEye[1],Mote.softEye[2]):this.skull(-17.95,sign*8.8,-.55))
      const open=1-p.blink
      ctx.save()
      ctx.translate(x,this.soft||p.somersault||p.bank?y:y+Math.abs(side)*(3.45+10*p.pitch)+sign*side*front*(1+2.85*p.seated))
      ctx.rotate(side*p.pitch*.6-sign*.12*front*(1-(p.smile||0))-(p.bank||0)*front+(p.somersault||0)*side)
      const width=Math.max(.8,5.88*visible), height=5.37*open+.23
      ctx.globalAlpha=Mote.smooth((visible-.07)/.24)
      ctx.fillStyle=this.ginger?'#fff3c7':'#f7be35'
      if(p.fx==='stars'||p.fx==='dizzy'){
        ctx.beginPath()
        for(let i=0;i<=32;i++){
          const a=i*.38
          ctx.lineTo(width*i/32*Math.cos(a),5*i/32*Math.sin(a))
        }
        ctx.strokeStyle=ctx.fillStyle;ctx.lineWidth=.96;ctx.stroke();ctx.restore()
        continue
      }
      // The ring closes into a curved lid with the same end points.
      const lid=Mote.smooth((.48-open)/.45)
      if(lid<1){
        ctx.globalAlpha*=1-lid
        ctx.beginPath();ctx.ellipse(0,0,width,height,0,0,Math.PI*2);ctx.fill()
        ctx.beginPath()
        ctx.ellipse(.04,0,width*(size<=55?.52:.72),height*.77*Math.sqrt(open),0,0,Math.PI*2)
        ctx.fillStyle=ink;ctx.fill()
      }
      if(lid>0){
        ctx.globalAlpha=Mote.smooth((visible-.07)/.24)*lid
        const curve=1-2.8*(p.smile||0)
        ctx.beginPath()
        ctx.moveTo(-width*.88,-.62*curve)
        ctx.bezierCurveTo(-width*.74,1.88*curve,width*.74,1.88*curve,width*.88,-.62*curve)
        ctx.strokeStyle=this.ginger?'#46260e':'#ffca57'
        ctx.lineWidth=size<=55?2.05:1.55+.34*(p.smile||0)
        ctx.lineCap='round';ctx.stroke()
      }
      ctx.restore()
    }
    if(p.mouth>.02&&front>.12){
      const [u,v]=this.project(this.skull(-18.2,0,-8.8))
      ctx.save();ctx.translate(u+side*2.1,v+1.25+(this.soft?1.3:Math.abs(side)*(4+10*p.pitch)))
      ctx.rotate(side*.64)
      ctx.scale(.34+.66*front,p.mouth)
      ctx.beginPath()
      ctx.moveTo(-6.5,-3.1)
      ctx.bezierCurveTo(-6.5,-5.7,6.5,-5.7,6.5,-3.1)
      ctx.bezierCurveTo(6.1,8.9,-6.1,8.9,-6.5,-3.1)
      ctx.fillStyle='#aa2537';ctx.fill();ctx.clip()
      ctx.beginPath();ctx.ellipse(.1,4.2,4.1,2.34,0,0,Mote.tau)
      ctx.fillStyle='#f78189';ctx.fill()
      if(size>48){
        ctx.fillStyle='#fffcf5'
        for(const d of [-1,1]){
          ctx.beginPath();ctx.moveTo(d*2.25,-5.2);ctx.lineTo(d*3.2,-.76);ctx.lineTo(d*5.5,-5.1);ctx.fill()
        }
      }
      ctx.restore()
    }
    if(Math.abs(side)>.4&&!p.bank&&!p.somersault){
      const sign=side>0?-1:1
      const ear=(a,b)=>this.project(this.skull(a,sign*11.2,b+5))
      const k=p.ears[sign<0?0:1]
      this.contourLine(ctx,[ear(-8,12),ear(-5,13),ear(-2,23-3*k),ear(2+2*k,27-3*k),ear(5,22-3*k),ear(7,13),ear(10,12)],1.16,.28*Mote.smooth((Math.abs(side)-.63)/.35))
    }
  }
  stripes(ctx,p,yaw){
    ctx.save()
    const stripe='#bf611e'
    ctx.fillStyle=stripe
    const head=yaw+(p.headYaw||0),side=Math.cos(yaw),f=Math.sin(head)
    const point=(x,y,z)=>this.project(this.skull(x,y,z))
    const leaf=(a,b,c,w)=>{
      const dx=c[0]-a[0],dy=c[1]-a[1],r=w/Math.max(2,Math.hypot(dx,dy))
      ctx.beginPath();ctx.moveTo(...a)
      ctx.quadraticCurveTo(b[0]-dy*r,b[1]+dx*r,...c)
      ctx.quadraticCurveTo(b[0]+dy*r,b[1]-dx*r,...a)
      ctx.fill()
    }
    ctx.globalAlpha=Mote.smooth((f+.26)*2.6)
    for(const i of [-1,0,1]){
      const v=6*i
      leaf(point(-8,v,17),point(-17.6,v,11),point(-20,v,i?6:4),3.6)
    }
    const sign=-Math.sign(Math.cos(head))
    ctx.globalAlpha=Mote.smooth((Math.abs(Math.cos(head))-.19)*2.3)*Mote.smooth((f+.78)*3)
    for(const z of [-3,-7]){
      leaf(point(5,sign*23,z+2),point(-1,sign*23,z-1),point(-8,sign*20,z),2.85)
    }
    if(!p.bank){
      const near=-Math.sign(side)
      ctx.globalAlpha=Mote.smooth((Math.abs(side)-.28)*2.8)*Mote.smooth((p.hip[2]-18)/10)
      for(const k of [.4,.62,.83,1.02]){
        const [x,y,z]=Mote.lerp(p.shoulder,p.hip,k)
        if(z<23)continue
        const at=(a,b,c)=>this.project([x+a,y+near*b,z+c])
        const [a,b]=at(-1,0,18.5),[u,v]=at(3,17,8)
        ctx.beginPath();ctx.moveTo(a-2.3*side,b)
        ctx.quadraticCurveTo(u-1*side,v,...at(3,17,-4))
        ctx.quadraticCurveTo(u+4*side,v,a+2.6*side,b)
        ctx.fill()
      }
      for(const l of p.legs){
        if(l.side!==near||l.pad[2]>13||l.root[2]<29)continue
        const [a,b]=this.project(l.pad)
        const dir=Math.sign(side)*(l.front?1:-1)
        for(const v of [b-4,b-10]){
          leaf([a+dir*8,v],[a+dir*3,v+2.3],[a-dir*5,v-1],3)
        }
      }
      ctx.globalAlpha=Mote.smooth((.96-Math.sin(yaw))*3)*Mote.smooth((p.hip[2]-18)/10)
      ctx.strokeStyle=stripe
      for(const i of [4,7,10,13,16]){
        const [x,y]=this.project(p.tail[i]),[a,b]=this.project(p.tail[i-1])
        const w=5.6-i*.22,h=w/Math.max(.9,Math.hypot(x-a,y-b))
        ctx.beginPath();ctx.moveTo(x+(y-b)*h,y-(x-a)*h);ctx.lineTo(x-(y-b)*h,y+(x-a)*h)
        ctx.lineWidth=3.6;ctx.stroke()
      }
    }
    ctx.restore()
  }
  effect(ctx,p,size){
    const t=p.fxTime,[x,y]=this.project(p.head)
    ctx.save()
    ctx.lineCap='round';ctx.lineJoin='round'
    ctx.fillStyle='#f6ae28';ctx.strokeStyle='#fffefa';ctx.lineWidth=2.5
    const disc=(a,b,r)=>{
      ctx.beginPath();ctx.arc(a,b,r,0,Mote.tau);ctx.stroke();ctx.fill()
    }
    if(p.hit){
      ctx.strokeStyle='#181617';ctx.lineWidth=1.65
      const [cx,cy]=this.project(p.shoulder)
      for(const l of p.legs){
        if(!l.front||p.hand&&l.side!==p.hand)continue
        const [a,b]=this.project(l.pad)
        ctx.save();ctx.translate(a,b+1)
        ctx.rotate(Math.atan2((b-cy)*.42,a-cx))
        ctx.globalAlpha=p.hit
        for(const d of [-.65,0,.65]){
          ctx.rotate(d);ctx.beginPath();ctx.moveTo(13,0);ctx.lineTo(14+p.hit*(d?3:5),0);ctx.stroke();ctx.rotate(-d)
        }
        ctx.restore()
      }
    }
    if(p.fx==='loading'){
      const [u,v]=this.project(this.skull(-16,0,12))
      ctx.translate(u,v)
      ctx.fillStyle='white'
      for(let i=0;i<9;i++){
        ctx.rotate(Mote.tau/9)
        ctx.globalAlpha=.15+.85*Mote.cycle(i/9-t*4)
        ctx.beginPath();ctx.ellipse(0,-5.6,1.15,1.88,0,0,Mote.tau);ctx.fill()
      }
    }else if(p.fx==='sleep'){
      ctx.translate(x+22,y-22)
      ctx.font='bold italic 14px Arial'
      ctx.fillStyle='#393736'
      for(let i=0;i<3;i++){
        const q=Mote.cycle(t*2+i/3),u=12*q+2*Math.sin(6*q),v=-22*q
        ctx.globalAlpha=(p.lids??1)*.98*Mote.smooth(q*5)*Mote.smooth(4*(1-q))
        ctx.strokeText('Z',u,v);ctx.fillText('Z',u,v)
      }
    }else if(p.fx==='meow'){
      const side=this.project(this.skull(1,0,0))[0]-x
      const k=p.bubble||0
      ctx.translate(x-15*side,Math.max(-112,y-53)-6*k)
      ctx.scale(k,k)
      ctx.globalAlpha=Mote.smooth(k*2.1)
      ctx.fillStyle='#fff';ctx.strokeStyle='#080808'
      for(const i of [0,1]){
        ctx.beginPath()
        ctx.ellipse(side*(14-i*6),20+i*6,4.3-2*i,2.9-i,-.15+.4*side,0,Mote.tau)
        ctx.strokeStyle='#fff';ctx.lineWidth=4;ctx.stroke()
        ctx.fill();ctx.strokeStyle='#080808';ctx.lineWidth=1.28;ctx.stroke()
      }
      ctx.beginPath()
      ctx.moveTo(-28,-11)
      ctx.bezierCurveTo(-8,-17,39,-16.5,40,0)
      ctx.bezierCurveTo(41,14,13,15.7,-11,14.7)
      ctx.bezierCurveTo(-32,14.2,-41,9.7,-40,-1)
      ctx.bezierCurveTo(-39,-14,-21,-14,-9,-14.7)
      ctx.fill();ctx.lineWidth=2.25;ctx.stroke()
      // Hand-letter on a single baseline with individually tilted strokes.
      // Original yV rule: loud > 0.5 writes "MEOW!", quieter writes "MEOW" (no exclamation).
      const shout=(p.loud??1)>.5
      ctx.save()
      ctx.translate(shout?0:2.5,0)
      ctx.beginPath()
      ctx.moveTo(-28,6);ctx.lineTo(-29,-5);ctx.lineTo(-24,1);ctx.lineTo(-20,-6);ctx.lineTo(-18,5)
      ctx.moveTo(-8,-5);ctx.lineTo(-14,-5.5);ctx.lineTo(-15,4.2);ctx.lineTo(-8,5.3)
      ctx.moveTo(-14.6,-.4);ctx.lineTo(-10,-.1)
      ctx.moveTo(1,-4.8);ctx.bezierCurveTo(-6,-6.1,-7,5.4,0,5.6);ctx.bezierCurveTo(7,5.8,6,-4.1,1,-4.8)
      ctx.moveTo(9,-6);ctx.lineTo(11,5.5);ctx.lineTo(15.5,-2);ctx.lineTo(19,5);ctx.lineTo(23.7,-6)
      ctx.lineWidth=2.45;ctx.stroke()
      ctx.restore()
      if(shout){
        ctx.beginPath();ctx.moveTo(29,-6);ctx.lineTo(27,.75);ctx.lineWidth=2.45;ctx.stroke()
        ctx.fillStyle='#080808';ctx.beginPath();ctx.arc(26,5,1.45,0,Mote.tau);ctx.fill()
      }
    }else if(p.fx==='heart'){
      for(const sign of [-1,1]){
        ctx.strokeStyle='rgba(50,43,37,.36)';ctx.lineWidth=1.2
        for(let j=0;j<2;j++){
          const u=sign*(54+j*4+2*Math.sin(t*Mote.tau*12))
          ctx.beginPath();ctx.moveTo(u,-50);ctx.quadraticCurveTo(u+sign*4,-39,u,-29);ctx.stroke()
        }
      }
      ctx.strokeStyle='#fffefa';ctx.lineWidth=2.6
      for(let i=0;i<2;i++){
        const q=Mote.cycle(t*3+i*.5)
        ctx.save();ctx.translate(x+26+6*Math.sin(q*7),y-18-q*34)
        ctx.scale(.43+.44*q,.43+.44*q)
        ctx.globalAlpha=Mote.smooth(q*5)*Mote.smooth((1-q)*4)
        ctx.beginPath();ctx.moveTo(0,6)
        ctx.bezierCurveTo(-21,-7,-5,-14,0,-7);ctx.bezierCurveTo(5,-14,21,-7,0,6)
        ctx.stroke();ctx.fill();ctx.restore()
      }
    }else if(p.fx==='stars'){
      for(let i=0;i<4;i++){
        const a=Mote.tau*(t*3+i/4)
        ctx.save();ctx.translate(x+24*Math.cos(a),y-31+7*Math.sin(a));ctx.rotate(a)
        ctx.beginPath()
        for(let j=0;j<10;j++){
          const r=j%2?2.45:5.8
          ctx.lineTo(r*Math.cos(j*Math.PI/5),r*Math.sin(j*Math.PI/5))
        }
        ctx.closePath();ctx.stroke();ctx.fill();ctx.restore()
      }
    }
    ctx.restore()
  }
  draw(ctx,p,yaw,x,y,size=40,bones=false) {
    yaw+=p.twirl||0
    const C=Math.cos(yaw),S=Math.sin(yaw), angle=p.pitch
    const c=Math.cos(angle),s=Math.sin(angle)
    const bank=p.bank||0, cb=Math.cos(bank),sb=Math.sin(bank)
    const floor=(a,b,z)=>[a*C-b*S,-.92718*z-.37461*(a*S+b*C)]
    const rotation=p.somersault||0,cr=Math.cos(rotation),sr=Math.sin(rotation)
    const center=26*(p.tuck||0)
    const world=([a,b,z])=>{
      if(bank){
        const offset=z-18
        z=18+offset*cb+b*sb+5.5*(1-cb)
        b=b*cb-offset*sb
      }
      return rotation?[a*cr-(z-center)*sr,b,center+(z-center)*cr+a*sr]:[a,b,z]
    }
    this.project=bank||rotation?a=>floor(...world(a)):([a,b,z])=>floor(a,b,z)
    this.depth=point=>{
      const [a,b,z]=world(point)
      return .37461*z-.92718*(a*S+b*C)
    }
    this.occluders=Math.max(p.lift||0,p.swipe||0)>.015?[]:null
    const headYaw=p.headYaw||0, ch=Math.cos(headYaw),sh=Math.sin(headYaw)
    this.skull=(a,b,z,r)=>[p.head[0]+(a*c+z*s)*ch-b*sh,p.head[1]+(a*c+z*s)*sh+b*ch,p.head[2]-a*s+z*c,r]
    // Equal side-idle silhouette height at both scales. Never fit individual poses.
    const scale=size/99*(this.soft&&Mote.skinSoftStep?317/306:1)
    ctx.save();ctx.translate(x,y);ctx.scale(scale,scale)
    this.field.fill(12*this.s)
    if(this.soft&&Mote.skinSoftStep)Mote.skinSoftStep(this,p)
    else this.body(p)
    this.round()
    // A single diffused body shadow keeps the ground readable between contacts.
    const [u0,v0]=floor(p.shoulder[0],p.shoulder[1],0)
    const [u1,v1]=floor(p.hip[0],p.hip[1],0)
    const airborne=bank||rotation?0:Math.min(...p.legs.map(l=>Math.max(0,l.pad[2]-Mote.padHeight)))
    ctx.save()
    ctx.translate((u0+u1)/2,(v0+v1)/2)
    ctx.rotate(Math.atan2((v1-v0)*Math.sign(C),Math.abs(u1-u0))*Math.abs(C)*.48)
    ctx.scale(42+Math.abs(u1-u0)*.61,13+Math.abs(v1-v0)*.73)
    const pool=ctx.createRadialGradient(0,0,0,0,0,1)
    pool.addColorStop(0,'rgba(41,30,26,'+(.22*Math.exp(-airborne*.08))+')')
    pool.addColorStop(.46,'rgba(41,30,26,'+(.095*Math.exp(-airborne*.08))+')')
    pool.addColorStop(1,'rgba(41,30,26,0)')
    ctx.fillStyle=pool;ctx.fillRect(-1,-1,2,2);ctx.restore()
    if(!rotation&&!bank)for(const {pad} of p.legs){
      const [u,v]=floor(pad[0],pad[1],0)
      const alpha=(.15+.08*cb)*Math.exp(Math.min(0,Mote.padHeight-pad[2])*.11)
      ctx.save();ctx.translate(u,v);ctx.scale(1,.32)
      const g=ctx.createRadialGradient(0,0,0,0,0,19)
      g.addColorStop(0,'rgba(45,32,27,'+alpha+')');g.addColorStop(1,'rgba(45,32,27,0)')
      ctx.fillStyle=g;ctx.fillRect(-20,-20,40,40);ctx.restore()
    }
    this.contours(ctx)
    ctx.lineJoin='round';ctx.lineWidth=this.soft?4.4:6.45
    ctx.strokeStyle='#faf9f6';ctx.stroke()
    ctx.fillStyle=this.ginger?'#ed9036':'#070707';ctx.fill('evenodd')
    ctx.save()
    ctx.clip('evenodd')
    if(this.ginger)this.stripes(ctx,p,yaw)
    if(!bank&&!rotation)this.accents(ctx,p,yaw)
    this.face(ctx,p,yaw+headYaw,size)
    ctx.restore()
    if(p.fx||p.hit)this.effect(ctx,p,size)
    if(bones){
      const line=(pts,color)=>{
        ctx.beginPath();for(const a of pts)ctx.lineTo(...this.project(a))
        ctx.lineWidth=1.15;ctx.strokeStyle=color;ctx.stroke()
        ctx.fillStyle='white'
        for(const a of pts){ctx.beginPath();ctx.arc(...this.project(a),1.1,0,Math.PI*2);ctx.fill()}
      }
      line([this.skull(4,0,30),p.head,p.shoulder,p.spine,p.hip],'#ffd275')
      line(this.soft?this.softTail:p.tail,'#b599f9')
      this.paths.forEach((pts,i)=>line(pts,p.legs[i].side<0?'#6de0ff':'#ff7d9f'))
    }
    ctx.restore()
  }
}
