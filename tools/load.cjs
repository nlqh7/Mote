const fs=require('node:fs')
module.exports=Function(['pose','ink','follow','softstep-data','softstep'].filter(k=>fs.existsSync('src/'+k+'.js')).map(k=>fs.readFileSync('src/'+k+'.js','utf8')).join('\n')+'\nreturn Mote')()
