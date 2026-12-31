const http=require('node:http'),fs=require('node:fs'),path=require('node:path'),os=require('node:os')
const dir=path.resolve(__dirname,'..')
const audit=process.argv.includes('--record')
const prefix='http://127.0.0.1:4968'
const routes=['index.html','src/pose.js','src/ink.js','src/follow.js','src/app.js','src/style.css']
routes.push(...routes.map(name=>'review/05.8/'+name),'src/softstep-data.js','src/softstep.js')
const mime={'.js':'text/javascript','.html':'text/html','.css':'text/css'}
if(audit)routes.push('tools/capture.js')
http.createServer((req,res)=>{
  const url=new URL(req.url,prefix)
  const name=url.pathname.slice(1)||'index.html'
  if(audit&&req.method==='POST'&&name==='capture'&&req.headers.origin===prefix){
    let bytes=0,parts=[]
    req.on('data',p=>{bytes+=p.length;if(bytes>48000000)req.destroy();else parts.push(p)})
    req.on('end',()=>{
      const temp=path.join(os.tmpdir(),'mote-review')
      fs.mkdirSync(temp,{recursive:true})
      fs.writeFileSync(path.join(temp,'browser.json'),Buffer.concat(parts))
      res.end('ok')
    })
    return
  }
  if(!routes.includes(name)){res.writeHead(404);return res.end()}
  let content=fs.readFileSync(path.join(dir,name))
  if(audit&&name==='index.html'&&url.searchParams.has('record'))
    content=content.toString().replace('</html>','<script src="tools/capture.js"></script></html>')
  res.writeHead(200,{'Content-Type':mime[path.extname(name)]+'; charset=utf-8','Cache-Control':'no-store'})
  res.end(content)
}).listen(4968,'127.0.0.1',()=>console.log(prefix))
