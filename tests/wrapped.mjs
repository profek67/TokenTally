import {build} from 'esbuild'
import {chromium} from 'playwright-core'
import assert from 'node:assert/strict'

const js=await build({entryPoints:['src/wrapped.js'],bundle:true,format:'iife',globalName:'card',write:false})
const browser=await chromium.launch({channel:'chrome'})
try {
  const page=await browser.newPage()
  await page.addScriptTag({content:js.outputFiles[0].text})
  await page.evaluate(()=>{
    const values={total:9007199254740993n,peak:123,active:22,streak:12,counted:2,range:'Nov 1 – Nov 28',save:base64=>window.png=base64}
    document.body.append(card.wrapped(values))
  })
  assert.match(await page.getByRole('img').getAttribute('aria-label'),/9,007,199,254,740,993/)
  let previous
  for(const [palette,art] of [['Aurora','Orbit'],['Tide','Stack'],['Sunset','Ripple'],['Paper','Orbit']]){
    await page.getByRole('button',{name:palette}).click()
    await page.getByRole('button',{name:art}).click()
    await page.getByRole('button',{name:'Save PNG'}).click()
    const png=Buffer.from(await page.evaluate(()=>window.png),'base64')
    assert.equal(png.toString('hex',0,8),'89504e470d0a1a0a')
    assert.equal(png.readUInt32BE(16),1080)
    assert.equal(png.readUInt32BE(20),1350)
    assert.ok(!previous?.equals(png))
    previous=png
  }
  await page.evaluate(()=>document.body.replaceChildren(card.wrapped({counted:0,total:0n})))
  assert.ok(await page.getByRole('button',{name:'Save PNG'}).isDisabled())
  console.log('PASS Wrapped palettes, artwork, exact numbers, PNG dimensions and empty state')
} finally {await browser.close()}
