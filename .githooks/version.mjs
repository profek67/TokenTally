import {execFileSync} from 'node:child_process'
import {readFileSync,writeFileSync} from 'node:fs'
import assert from 'node:assert/strict'

const git=(...args)=>execFileSync('git',args,{encoding:'utf8'})
const files=['package.json','package-lock.json','native/App.cs','native/CodexClient.cs','native/app.manifest']
assert(!git('diff','--name-only','--',...files),'Stage or stash remaining version-file edits first.')
const previous=JSON.parse(git('show','HEAD:package.json')).version
const current=JSON.parse(git('show',':package.json')).version
const next=current===previous ? previous.replace(/\d+$/,n=>String(Number(n)+1)) : current
assert(/^\d+\.\d+\.\d+$/.test(next) && next.localeCompare(previous,'en',{numeric:true})>0,'Expected a newer numeric version.')
const changes=files.map(file=>{
  const text=readFileSync(file,'utf8')
  const pattern=file==='package.json'? /("version":\s*")([\d.]+)"/ :
    file==='package-lock.json'? /("version":\s*")([\d.]+)"/g :
    file==='native/App.cs'? /(AssemblyVersion\(")([\d.]+)\.0"/ :
    file==='native/app.manifest'? /(assemblyIdentity name="TokenTally" version=")([\d.]+)\.0"/ :
    /(title = "TokenTally", version = ")([\d.]+)"/
  let count=0
  const updated=text.replace(pattern,(match,prefix,value)=>{
    if(count===(file==='package-lock.json'?2:1))return match
    assert([previous,next].includes(value),'Unexpected version in '+file)
    count++
    return match.replace(value,next)
  })
  assert.equal(count,file==='package-lock.json'?2:1,file)
  return updated
})
files.forEach((file,i)=>writeFileSync(file,changes[i]))
git('add','--',...files)
console.log('TokenTally v'+next)
