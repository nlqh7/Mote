// Independent of the controller. Bind SoftStep's rest geometry to Mote's live pose.
;(()=>{
  if(!Mote.softMesh)return
  const {bones,eye,n,mesh}=Mote.softMesh
  const {lerp,smooth}=Mote,rest=Mote.pose('idle',0)
  const bytes=Uint8Array.from(atob(mesh),c=>c.charCodeAt(0))
  const tri=new Uint16Array(bytes.buffer,14*n)
  const verts=new Float32Array(3*n),weights=new Float32Array(4*n),ids=new Uint8Array(4*n)
  const q=new Int16Array(bytes.buffer)
  for(let i=0;i<n;i++){
    for(let j=0;j<3;j++)verts[3*i+j]=q[7*i+j]/256
    let sum=0
    for(let j=0;j<4;j++){
      ids[4*i+j]=bytes[14*i+6+j]
      sum+=bytes[14*i+10+j]
    }
    for(let j=0;j<4;j++)weights[4*i+j]=bytes[14*i+10+j]/sum
    // Keep the toe volume together as the ankle folds. Blend out below the elbow.
    const z=verts[3*i+2],j=ids[4*i]
    if(z<18&&j>=6&&j<20){
      const center=j<12?-19:25
      const taper=smooth((18-z)/12)
      verts[3*i]+=(center-verts[3*i])*.18*taper
    }
  }
  const sub=(a,b)=>a.map((v,j)=>v-b[j])
  const plus=(a,b)=>a.map((v,j)=>v+b[j])
  const mul=(a,k)=>a.map(v=>v*k)
  const unit=a=>mul(a,1/Math.hypot(...a))
  const cross=([x,y,z],[u,v,w])=>[y*w-z*v,z*u-x*w,x*v-y*u]
  const dot=(a,b)=>a[0]*b[0]+a[1]*b[1]+a[2]*b[2]
  // Parallel transport keeps the tail cross-section from flipping at a vertical tangent.
  function basis(v,previous){
    const z=unit(v),guide=previous?previous[0]:[1,0,0]
    const y=unit(cross(z,Math.abs(dot(z,guide))>.995?[0,1,0]:guide))
    return [cross(y,z),y,z]
  }
  const home=[-26.8,0,61]
  const tip=[37.94,-5.49,99.5]
  const tail=bones.slice(20).concat([tip])
  const sample=(xs,u)=>{
    const k=u*(xs.length-1),i=Math.min(Math.floor(k),xs.length-2)
    return lerp(xs[i],xs[i+1],k-i)
  }
  // Bake the view transformation into two affine rows per joint before skinning.
  function bind(ink,p){
    const rows=ink.rows??=new Float32Array(27*8)
    function joint(i,d,rotate){
      const fn=x=>ink.project(plus(rotate?rotate(x):x,d))
      const a=fn([0,0,0]),b=fn([1,0,0]),c=fn([0,1,0]),e=fn([0,0,1])
      for(let j=0;j<2;j++){
        const k=8*i+4*j
        rows[k]=b[j]-a[j];rows[k+1]=c[j]-a[j];rows[k+2]=e[j]-a[j];rows[k+3]=a[j]
      }
    }
    const hip=sub(p.hip,rest.hip),shoulder=sub(p.shoulder,rest.shoulder)
    const head=sub(p.head,home),spine=sub(p.spine,rest.spine)
    joint(0,[0,0,0]);joint(1,hip);joint(2,spine);joint(3,shoulder)
    joint(4,lerp(shoulder,head,.43))
    joint(5,[0,0,0],a=>ink.skull(...sub(a,home)).slice(0,3))
    ink.paths=p.legs.map((leg,j)=>{
      const start=[9,12,6,16][j],end=start+(leg.front?2:3)
      const delta=sub(leg.pad,rest.legs[j].pad)
      const base=leg.front?shoulder:hip
      // The bind mesh has an offset hind stance. Ease both paws under the hips on landing.
      if(!leg.front){
        delta[1]+=(leg.side*9.5-bones[end][1])*.68
        delta[0]-=5.5
      }
      const path=[plus(bones[start],base)]
      for(let i=start;i<=end;i++){
        const w=leg.front?[.23,.79,1][i-start]:[.18,.48,.83,1][i-start]
        const d=lerp(base,delta,w)
        d[0]+=(leg.front?1:-1)*Math.sin(w*Math.PI)*leg.roll*3
        joint(i,d)
        if(i!==start)path.push(plus(bones[i],d))
      }
      return path
    })
    // Each tail section follows the new tangent, with the original cross section.
    let at=plus(tail[0],hip)
    const curve=[at]
    let oldFrame,newFrame
    for(let i=0;i<7;i++){
      const u=i/7,v=(i+1)/7
      const a=tail[i],b=tail[i+1],old=sub(b,a)
      const dir=sub(sample(p.tail,v),sample(p.tail,u))
      const idle=sub(sample(rest.tail,v),sample(rest.tail,u))
      const delta=plus(dir,mul(sub(old,idle),smooth((dir[2]+1)/9)))
      const next=plus(at,mul(delta,Math.hypot(...old)/Math.max(.1,Math.hypot(...delta))))
      const from=basis(old,oldFrame),to=basis(sub(next,at),newFrame)
      oldFrame=from;newFrame=to
      joint(20+i,at,x=>{
        const offset=sub(x,a)
        return plus(plus(mul(to[0],dot(offset,from[0])),mul(to[1],dot(offset,from[1]))),mul(to[2],dot(offset,from[2])))
      })
      curve.push(next);at=next
    }
    ink.softTail=p.tail.map((_,i)=>sample(curve,i/16))
    return rows
  }
  // Scan-convert the projected mesh to one antialiased coverage field. Internal
  // triangle edges disappear before the common contour and cream rim are drawn.
  function raster(ink,rows,p){
    const r=3,w=ink.w*r,h=ink.h*r,scale=ink.s*r
    const xy=ink.xy??=new Float32Array(n*2)
    const mask=ink.mask??=new Uint8Array(w*h)
    mask.fill(0)
    for(let i=0;i<n;i++){
      let x=verts[i*3],y=verts[i*3+1],z=verts[i*3+2]
      if(z>70&&x<0){
        const tip=smooth((z-70)/19)
        const ear=p.ears[y<0?0:1]*tip
        y+=Math.sign(y)*ear*3.1;x+=ear*2
        z-=ear*3+tip*(8*(p.tuck||0)+3.5*(p.curl||0))
      }
      let a=0,b=0
      for(let j=i*4;j<i*4+4;j++){
        const wt=weights[j]
        if(!wt)continue
        const k=ids[j]*8
        a+=wt*(rows[k]*x+rows[k+1]*y+rows[k+2]*z+rows[k+3])
        b+=wt*(rows[k+4]*x+rows[k+5]*y+rows[k+6]*z+rows[k+7])
      }
      xy[2*i]=ink.ox*r+1+a*scale;xy[2*i+1]=ink.oy*r+1+b*scale
    }
    for(let i=0;i<tri.length;i+=3){
      let a=tri[i]*2,b=tri[i+1]*2,c=tri[i+2]*2,tmp
      if(xy[a+1]>xy[b+1]){tmp=a;a=b;b=tmp}
      if(xy[b+1]>xy[c+1]){tmp=c;c=b;b=tmp}
      if(xy[a+1]>xy[b+1]){tmp=a;a=b;b=tmp}
      const x=xy[a],y=xy[a+1],u=xy[b],v=xy[b+1],X=xy[c],Y=xy[c+1]
      const first=Math.max(3,Math.ceil(y)),last=Math.min(Y,h-3)
      if(first>=last)continue
      const ab=(u-x)/(v-y),bc=(X-u)/(Y-v),ac=(X-x)/(Y-y)
      for(let line=first;line<last;line++){
        const l=x+(line-y)*ac,m=line<v?x+(line-y)*ab:u+(line-v)*bc
        const lo=Math.max(3,Math.ceil(Math.min(l,m))),hi=Math.min(w-3,Math.ceil(Math.max(l,m)))
        for(let t=lo;t<hi;t++)mask[line*w+t]=1
      }
    }
    for(let j=0;j<h;j+=3)for(let i=0;i<w;i+=3){
      const k=j*w+i
      const sum=mask[k]+mask[k+1]+mask[k+2]+mask[k+w]+mask[k+w+1]+mask[k+w+2]+mask[k+2*w]+mask[k+2*w+1]+mask[k+2*w+2]
      ink.field[(j*w/9+i/3)|0]=4.5-sum
    }
  }
  Mote.skinSoftStep=(ink,p)=>{
    raster(ink,bind(ink,p),p)
    // A narrow core supports the skin through extreme bends, including
    // inverted tail links and the wrist folding back over the forearm.
    ink.occluders=null
    // Support the nape through chin lifts and turns. The two ends stay in
    // their own joint spaces so the neck follows the shoulders and skull.
    const back=ink.skull(5,0,1,17.7)
    const neck=lerp(back.slice(0,3),p.spine,.43)
    const bow=smooth((p.pitch-.04)/.22)
    neck[2]+=2.7*bow
    ink.sweep([back,[...neck,13.1],[...p.spine,11]],5.6)
    ink.sweep([ink.skull(3.5,0,6,14.4),ink.skull(1,0,-3,19.6)],4.1)
    ink.sweep(ink.softTail.map((a,i)=>[...a,2.45-1.12*i/16]),2.2)
    for(const [i,l] of p.legs.entries()){
      const stretch=Math.hypot(...sub(l.pad,rest.legs[i].pad))
      if(stretch<5)continue
      const w=smooth((stretch-5)/16)
      const end=ink.paths[i].at(-1)
      const mid=lerp(l.root,end,.47)
      mid[2]-=(p.lift||0)*3
      ink.sweep([[...l.root,8*w],[...mid,6.3*w],[...end,5.4*w]],3.2)
    }
  }
  Mote.softEye=sub(eye,home)
})()
