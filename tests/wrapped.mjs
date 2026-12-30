import {build} from 'esbuild'
import {chromium} from 'playwright-core'
import assert from 'node:assert/strict'

const js=await build({entryPoints:['src/wrapped.js'],bundle:true,format:'iife',globalName:'card',write:false})
const browser=await chromium.launch({channel:'chrome'})
try {
  const page=await browser.newPage()
  await page.addScriptTag({content:js.outputFiles[0].text})
  await page.evaluate(()=>{
    const days=Array.from({length:30},(_,i)=>({date:'2026-11-'+String(i+1).padStart(2,'0'),tokens:i===24?null:i+1,profiles:i===24?0:2}))
    const values={total:9007199254740993n,days,counted:2,save:base64=>window.png=base64}
    document.body.append(card.wrapped(values))
  })
  assert.match(await page.getByRole('img').getAttribute('aria-label'),/9,007,199,254,740,993/)
  await page.evaluate(()=>Object.defineProperty(navigator,'clipboard',{value:{writeText:text=>window.copied=text}}))
  const copy=page.getByRole('button',{name:'Copy summary'})
  await copy.click()
  const summary=await page.evaluate(()=>window.copied)
  assert.equal(summary,'TokenTally Wrapped\n9,007,199,254,740,993 lifetime tokens · Work and Codex across 2 profiles.\nNov 1, 2026 – Nov 30, 2026\n29 reported days · Partial\nPeak · Nov 30, 2026 · 30 tokens\nActive days · 29\nBest streak · 24 days')
  await page.evaluate(()=>{navigator.clipboard.writeText=()=>Promise.reject(new Error('Clipboard denied'))})
  await copy.click()
  assert.equal(await page.getByLabel('Usage summary').evaluate(el=>el.value.slice(el.selectionStart,el.selectionEnd)),summary)
  for(const [period,sum] of [['All reported',440],['28 days',437],['7 days',164]]){
    await page.getByRole('button',{name:period}).click()
    assert.ok(await page.locator('textarea').isHidden())
    const text=await page.getByRole('img').getAttribute('aria-label')
    assert.ok(text.includes(sum+' reported tokens'))
    assert.ok(!text.includes('lifetime'))
  }
  assert.match(await page.getByRole('img').getAttribute('aria-label'),/6 reported days · Partial[\s\S]*Best streak · 5 days/)
  let previous
  for(const [palette,art] of [['Aurora','Peaks'],['Tide','Stack'],['Sunset','Ripple'],['Paper','Orbit']]){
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
  await page.evaluate(()=>document.body.replaceChildren(card.wrapped({counted:1,total:0n,days:[{tokens:0,date:'2026-12-01',profiles:1}]})))
  assert.equal(await page.getByRole('button',{name:'Lifetime'}).getAttribute('aria-pressed'),'true')
  assert.ok(await page.getByRole('button',{name:'Peaks'}).isDisabled())
  assert.ok(await page.getByRole('button',{name:'7 days'}).isDisabled())
  await page.evaluate(()=>document.body.replaceChildren(card.wrapped({counted:0,total:0n})))
  assert.ok(await page.getByRole('button',{name:'Save PNG'}).isDisabled())
  assert.ok(await copy.isDisabled())
  assert.equal(await page.getByRole('button',{name:'Paper'}).getAttribute('aria-pressed'),'true')
  console.log('PASS Wrapped palettes, artwork, exact numbers, clipboard, fallback, PNG dimensions and empty state')
} finally {await browser.close()}
