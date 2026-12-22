import assert from 'node:assert/strict'
import {chromium} from 'playwright-core'

const browser=await chromium.launch({channel:'chrome'})
try {
  const page=await browser.newPage({viewport:{width:1184,height:780}})
  const errors=[]
  page.on('pageerror',e=>errors.push(e.message))
  await page.route('https://tokentally.invalid/',r=>r.fulfill({path:'build/TokenTally.html',contentType:'text/html'}))
  await page.addInitScript(()=>{
    const counts=[5,3,0,3,8,2,12,6,8,14,12,7,5,11,17,14,8,13,10,7,3,6,11,14,8,15,12,18]
    const row=(id,plan,tokens,factor)=>({id,email:id+'@example.com',plan,tokens,updated:Date.now(),workspace:'Personal',
      days:counts.map((count,i)=>({startDate:'2026-11-'+String(i+1).padStart(2,'0'),tokens:count*factor}))})
    let rows=[row('pc','Plus','1000000000',301950),row('alex','Pro','572616790',190130),row('jane','Plus','127004222',2600)]
    rows[2].days=rows[2].days.slice(-1)
    rows[0].email='sam@example.com'
    let listener
    window.chrome.webview={
      addEventListener(t,fn){listener=fn},
      postMessage({action,request,id}){
        if(action==='add')return setTimeout(()=>listener({data:{request,workspaces:['Design & Research','Studio']}}),20)
        if(action==='workspace'&&id==='1')rows.push({...row('mel','Team','123',1),email:'sam@example.com',workspace:'Studio'})
        if(action==='remove')rows=rows.filter(p=>p.id!==id)
        if(action==='refresh'&&window.offline) rows[0].error='Could not connect.'
        setTimeout(()=>listener({data:{request,result:rows}}),action==='add'?200:20)
      }
    }
  })
  page.setDefaultTimeout(4000)
  await page.goto('https://tokentally.invalid/')
  const ready=()=>page.waitForSelector('#refresh:enabled')
  await ready()
  assert.equal(await page.innerText('#total'),'1,699,621,012')
  await page.evaluate(()=>document.fonts.ready)
  await page.screenshot({path:'build/dashboard.png'})
  assert.equal(await page.locator('.bar.partial').count(),27)
  assert.equal(await page.locator('.bar.full').count(),1)
  await page.locator('.bar').first().hover()
  assert.match(await page.innerText('#tip'),/2\/3 profiles/)
  await page.locator('.bar').last().hover()
  assert.match(await page.innerText('#tip'),/Nov 28/)
  await page.click('#privacy')
  assert.doesNotMatch(await page.innerHTML('main'),/@example/)
  await page.click('#add')
  await page.waitForSelector('dialog[open]')
  await page.click('[data-workspace="1"]')
  await ready()
  assert.equal(await page.innerText('#total'),'1,699,621,135')
  await page.locator('[data-manage]').last().click()
  await page.click('#confirm')
  await ready()
  assert.equal(await page.innerText('#total'),'1,699,621,012')
  await page.evaluate(()=>window.offline=true)
  await page.click('#refresh')
  await ready()
  assert.equal(await page.innerText('#locate'),'Locate Codex')
  await page.click('#help')
  await page.click('#choose')
  await ready()
  assert.match(await page.innerText('.scope'),/1 saved/)
  assert.equal(await page.innerText('#total'),'1,699,621,012')
  await page.click('#privacy')
  await page.setViewportSize({width:762,height:525})
  await page.screenshot({path:'build/small.png',fullPage:true})
  assert.ok(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth))
  assert.deepEqual(errors,[])
  console.log('PASS dashboard, daily chart, privacy, adding, removing, stale count and small window')
} finally {await browser.close()}
