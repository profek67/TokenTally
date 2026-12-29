import {build} from 'esbuild'
import {readFileSync, writeFileSync, mkdirSync} from 'node:fs'
import {chromium} from 'playwright-core'
const read = path => readFileSync(path,'utf8')
const base64 = data => Buffer.from(data).toString('base64')
const bundle = async name => (await build({entryPoints:['src/'+name+'.js'],bundle:true,minify:true,write:false,target:'chrome110',format:'iife',legalComments:'none'})).outputFiles[0]
const mark = read('src/mark.svg')
const font = base64(readFileSync('node_modules/@fontsource-variable/dm-sans/files/dm-sans-latin-wght-normal.woff2'))
const licenses = ['@fontsource-variable/dm-sans','lucide'].map(dep => dep+'\n'+read('node_modules/'+dep+'/LICENSE')).join('\n\n')
const parts = {
  MARKSVG:mark, MARK64:base64(mark), STACKSVG:read('src/stack.svg'),
  '/*CSS*/':(read('src/style.css')+'\n'+read('src/wrapped.css')).replace('FONT64',font),
  NOTICES:licenses.replaceAll('&','&amp;').replaceAll('<','&lt;'),
  '/*JS*/':(await bundle('app')).text.replace(/<\/script/gi,'<\\/script')
}
let html=read('src/index.html')
for (const [tag,value] of Object.entries(parts)) html=html.replace(tag,()=>value)
mkdirSync('build',{recursive:true})
writeFileSync('build/TokenTally.html',html)
const browser=await chromium.launch({channel:'chrome'})
try{
  const page=await browser.newPage({viewport:{width:256,height:256}})
  await page.setContent('<style>body{margin:0;background:#171823;border-radius:55px;width:256px;height:256px;display:grid;place-items:center}html{background:transparent}svg{width:172px;height:172px}</style>'+mark)
  const png=await page.screenshot({omitBackground:true})
  const header=Buffer.from([0,0,1,0,1,0,0,0,0,0,1,0,32,0,0,0,0,0,22,0,0,0])
  header.writeUInt32LE(png.length,14)
  writeFileSync('build/app.ico',Buffer.concat([header,png]))
} finally {await browser.close()}
