import assert from 'node:assert/strict'
import {spawn} from 'node:child_process'
import {setTimeout as delay} from 'node:timers/promises'
import {chromium} from 'playwright-core'
import {createServer} from 'node:net'
import {readFile} from 'node:fs/promises'
import {once} from 'node:events'
import {resolve} from 'node:path'

async function open(check) {
  const server = createServer().listen(0, '127.0.0.1')
  await once(server, 'listening')
  const port = server.address().port
  server.close()
  const processHandle = spawn(resolve('Smoke.exe'), [], {windowsHide:true,
    env:{...process.env, WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:'--remote-debugging-port=' + port}})
  let browser
  try {
    const address = 'http://127.0.0.1:' + port
    for (let i = 0; i < 350; i++) {
      if (processHandle.exitCode !== null) throw Error(await readFile('TestProfile/error.txt','utf8'))
      const targets = await fetch(address + '/json/list').then(r=>r.json()).catch(()=>[])
      if (targets.some(t=>t.url === 'https://tokentally.invalid/')) break
      await delay(100)
    }
    browser = await chromium.connectOverCDP(address, {timeout:5000})
    const page = browser.contexts()[0].pages()[0]
    page.setDefaultTimeout(5000)
    await page.waitForSelector('#main h1')
    await check(page)
  } finally {
    await browser?.close()
    processHandle.kill()
  }
}
await open(async page=>{
  await page.waitForSelector('#refresh:enabled',{timeout:60000})
  const mask=page.locator('#privacy')
  if(await mask.getAttribute('title')==='Hide details') await mask.click()
  assert.equal(await page.locator('bdi').first().innerText(),'This PC')
  const total=await page.innerText('#total')
  const errors=await page.locator('.issue,.warning').allInnerTexts()
  console.log('Windows reported',total,errors)
  assert.match(total,/^[0-9,]+$/)
  assert.equal(errors.length,0)
  assert.equal(await page.innerText('.sync'),'Up to date')
  await page.screenshot({path:'../build/windows.png'})
  await page.click('#viewLive')
  await page.waitForSelector('#limitRows')
  const windows=await page.locator('#limitRows progress').count()
  assert.equal(await page.locator('.accounts .rowLimits progress').count(),windows)
  console.log('Reported quota windows',windows)
  await page.click('#close')
  await page.click('#modelLink')
  await page.waitForSelector('#rescan:enabled',{timeout:60000})
  const modelWarnings=await page.locator('#models .warn').allInnerTexts()
  assert.ok(modelWarnings.every(text=>/no priced sample for this period/i.test(text)),modelWarnings.join(' | '))
  console.log('Local model report',await page.locator('#models .modelTotals').allInnerTexts())
  await page.click('nav [data-page="Overview"]')
  assert.equal(await page.innerText('#total'),total)
  await page.click('#info')
  assert.match(await page.innerText('#content'),/Work and Codex/)
  await page.keyboard.press('Escape')
  await page.click('[data-manage]')
  await page.click('#cancel')
  await page.click('nav [data-page="Records"]')
  assert.equal(await page.evaluate(()=>window.scrollY),0)
  await page.evaluate(()=>window.scrollTo(0,document.body.scrollHeight))
  assert.equal((await page.locator('body>header').boundingBox()).y,0)
  await page.click('nav [data-page="Profiles"]')
  await page.click('#sessions')
  await page.waitForSelector('dialog [data-session]',{timeout:45000})
  const kinds=await page.locator('dialog .pickName').allTextContents()
  assert.ok(kinds.length && kinds.every(k=>/^(Personal|Work|Workspace)( [0-9]+)?$/.test(k)))
  console.log('CLI workspace choices',kinds)
  await page.keyboard.press('Escape')
  await page.click('nav [data-page="Overview"]')
  assert.equal(await page.innerText('#total'),total)
  console.log('PASS Windows dashboard, live sync, privacy, help, cancel removal')
})
