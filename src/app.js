import {createElement, UserRound,BriefcaseBusiness,LayoutDashboard,ChartNoAxesCombined,UsersRound,Trophy,Sparkles,Settings2,Eye,EyeOff,Plus,RefreshCw,Copy,Info,Ellipsis,ChevronDown,Check,X,Monitor,ArrowLeftRight,Download,Printer,Flame,CalendarDays,Mountain,Coins,Target,Trash2,TrendingUp,ArrowUpRight,Palette,Sun,Moon,MessageCircle,Clock3,TriangleAlert,Layers,Medal} from 'lucide'
import {totals,summary,groupDays,csv,trend,activity,weekComparison,quotas} from './stats.js'
import {costReport} from './pricing.js'
import {wrapped} from './wrapped.js'

const $=s=>document.querySelector(s), $$=s=>[...document.querySelectorAll(s)]
const icons={UserRound,BriefcaseBusiness,LayoutDashboard,ChartNoAxesCombined,UsersRound,Trophy,Sparkles,Settings2,Eye,EyeOff,Plus,RefreshCw,Copy,Info,Ellipsis,ChevronDown,Check,X,Monitor,ArrowLeftRight,Download,Printer,Flame,CalendarDays,Mountain,Coins,Target,Trash2,TrendingUp,ArrowUpRight,Palette,Sun,Moon,MessageCircle,Clock3,TriangleAlert,Layers,Medal,close:X}
const icon=i=>`<i data-i="${i}"></i>`
function draw(){
  for(const n of $$('[data-i]')){
    const svg=createElement(icons[n.dataset.i])
    svg.setAttribute('aria-hidden','true')
    n.replaceWith(svg)
  }
}
const esc=v=>String(v??'').replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;')
const num=n=>n==null?'—':n.toLocaleString('en-US')
const short=n=>n==null?'—':n.toLocaleString('en-US',{notation:'compact',maximumFractionDigits:1})
const dateLabels=[undefined,'numeric'].map(year=>new Intl.DateTimeFormat('en-US',{month:'short',day:'numeric',year,timeZone:'UTC'}))
const date=(d,year=false)=>d?dateLabels[year?1:0].format(Date.parse(d+'T00:00Z')):'—'
const span=days=>days.length?date(days[0].date,true)+' – '+date(days.at(-1).date,true):'No daily history'
const main=$('#main'),dialog=$('dialog'),content=$('#content'),host=window.chrome?.webview
const pages={Overview:'LayoutDashboard',Analytics:'ChartNoAxesCombined',Profiles:'UsersRound',Records:'Trophy',Wrapped:'Sparkles',Settings:'Settings2'}
const colors=['#b29afb','#65dabe','#86b6ff','#f0b968','#ff92af','#71cddd']
let page='Overview',rows=[],filter='',range=28,unit='Day',pending=null,counter=0,fault='',timer,sessions=[]
let previous='Overview',query='',order='default'
let hidden=localStorage.private==='on'
const prefs=JSON.parse(localStorage.getItem('settings4')||'{}')
if([7,28,90,0].includes(prefs.startRange))range=prefs.startRange
const refreshMinutes=()=>[0,5,10].includes(prefs.refreshMinutes)?prefs.refreshMinutes:10
let refreshTimer
function scheduleRefresh(){
  clearInterval(refreshTimer)
  const minutes=refreshMinutes()
  if(minutes)refreshTimer=setInterval(()=>{
    if(!pending&&(!dialog.open||$('#limitRows'))&&rows.length)send('refresh')
  },minutes*60000)
}
const key=p=>p.key||p.id
const profile=p=>prefs[key(p)]||{}
const label=(p,visible=!hidden)=>!visible||!p.email?(p.id==='pc'?'This PC':'Profile '+(rows.indexOf(p)+1)):profile(p).name||p.email
const color=p=>colors[profile(p).color??(rows.indexOf(p)%colors.length)]
const media=matchMedia('(prefers-color-scheme: light)')
function theme(){
  const mode=prefs.theme==='system'?(media.matches?'light':'dark'):prefs.theme||'dark'
  if(document.documentElement.dataset.theme===mode)return
  document.documentElement.dataset.theme=mode
  host?.postMessage({action:'theme',theme:mode})
}
media.onchange=theme
theme()
function save(){localStorage.setItem('settings4',JSON.stringify(prefs));theme();dialog.close();render()}
function notice(message){clearTimeout(timer);$('#status').textContent=message;timer=setTimeout(()=>$('#status').textContent='',3600)}
function modal(title,html){
  tip.hidden=true
  $('#dialogTitle').textContent=title
  content.innerHTML=html
  draw()
  if(!dialog.open)dialog.showModal()
  dialog.scrollTop=0
}
const button=(id,i,title,style='')=>`<button id="${id}" class="${style}">${i?icon(i):''}${title}</button>`
const tool=(id,i,title)=>`<button class="icon" id="${id}" aria-label="${title}" title="${title}">${icon(i)}</button>`
const cancel=()=>button('cancel',null,'Cancel')
function close(){
  if(pending?.action==='sessions'){
    pending.dismissed=true
    host.postMessage({action:'cancel',request:pending.request})
    dialog.close()
  }else if(pending&&['activate','add','sessionAdd','launchDesktop'].includes(pending.action)){
    pending.cancelRequested=true
    host.postMessage({action:'cancel',request:pending.request})
    content.innerHTML='<p>Canceling…</p>'
  }else dialog.close()
}
$('#close').onclick=close
dialog.oncancel=e=>{e.preventDefault();close()}
function send(action,id){
  if(!host){notice('Open TokenTally.exe to use this action.');return}
  if(pending){notice('Please wait for this update to finish.');return}
  pending={action,id,request:++counter}
  if(action==='sessions'){
    showNames=!hidden
    switcher(true)
  }else if(action==='launchDesktop'){
    modal('Opening Codex',`<div class="busy" role="status">${icon('RefreshCw')}<p>Preparing this account’s desktop window…</p></div>${cancel()}`)
  }else if(['add','activate','sessionAdd'].includes(action)){
    const message={add:'Sign in with ChatGPT and select your account or workspace in the browser. This profile is separate from your Codex CLI login.',activate:'Confirming your new Codex selection. Complete sign-in in your browser if requested.',sessionAdd:'Sign in through the browser to make another account available to the Codex CLI.'}
    modal(action==='add'?'Add profile':'Switch Codex',`<div class="busy" role="status">${icon('RefreshCw')}<p>${message[action]}</p></div>${cancel()}`)
  }
  host.postMessage(pending)
  if(action==='refresh'&&dialog.open&&$('#refreshLimits'))$('#refreshLimits').disabled=true
  if(!['savePng','saveCsv','print','launchCli','launchDesktop'].includes(action)&&page!=='Wrapped')render()
}
host?.addEventListener('message',({data})=>{
  if(chatRequest&&data.request===chatRequest.request){
    const {id}=chatRequest
    chatRequest=null
    if(data.error)return modal('Couldn’t open ChatGPT',`<p role="alert">${esc(data.error)}</p>${button('cancel',null,'Close')}`)
    localStorage.setItem('chatDesktop:'+id,'1')
    return notice('Check your account and workspace in ChatGPT.')
  }
  if(data.trayAction){
    if(data.trayAction==='scan')return pollLocal()
    if(dialog.open&&!$('#limitRows'))return
    if(data.trayAction==='refresh'){
      if(!pending)send('refresh')
      return
    }
    if(dialog.open)dialog.close()
    if(data.trayAction==='analytics')go('Analytics')
    if(data.trayAction==='settings'&&page!=='Settings')go('Settings')
    if(data.trayAction==='limits')liveDialog(null,true)
    return
  }
  if(modelRequest&&data.request===modelRequest){
    modelRequest=0
    if(scanScope!==profileScope(rows)){
      if(rows.length)scanModels()
      return
    }
    modelError=!!data.error||!Array.isArray(data.result)
    if(!modelError){
      localUsage=data.result
      live=Array.isArray(data.live)?data.live:[]
      scannedAt=Date.now()
    }
    refreshActivity()
    if(page==='Analytics'&&(manualScan||!$('#models')?.contains(document.activeElement)))showModels()
    tray()
    if(page==='Analytics'&&manualScan)notice(modelError?'Refresh failed':'Models and cost refreshed')
    return
  }
  if(!pending||pending.request!==data.request)return
  const {action,dismissed,cancelRequested}=pending
  if(action==='add'&&data.workspaces){
    pending.workspaces=data.workspaces
    workspacePicker(!hidden)
    return
  }
  pending=null
  if(dismissed){if(page!=='Wrapped')render();return}
  if(action==='launchDesktop'){
    if(data.error&&!cancelRequested){
      modal('Couldn’t open Codex',`<p role="alert">${esc(data.error)}</p>${button('cancel',null,'Close')}`)
    }else{
      dialog.close()
      if(!data.error)notice('Check the account in Codex before you start.')
    }
    return
  }
  if(['add','activate'].includes(action)||data.error&&['sessionAdd','sessions'].includes(action))dialog.close()
  if(data.error){
    if(['list','refresh'].includes(action))fault=data.error
    else if(!data.error.includes('canceled'))modal('Couldn’t finish',`<p role="alert">${esc(data.error)}</p>${button('choose','Monitor','Locate Codex')}`)
  }else if(['savePng','saveCsv','print','launchCli'].includes(action)){
    if(action!=='print')notice(action==='launchCli'?'Codex launched':'File saved')
    return
  }else if(['sessions','sessionAdd'].includes(action)){
    sessions=data.result
    switcher()
  }else{
    if(profileScope(rows)!==profileScope(data.result)){
      localUsage=null
      live=[]
      scannedAt=0
      modelError=false
    }
    rows=data.result
    fault=''
    if(action==='list'){send('refresh');tray();return}
    if(action==='activate'){filter='';notice('Codex selection updated. Restart open Codex sessions.')}
    if(action==='add'||action==='local'){filter='';notice('Profile connected')}
    if(action==='remove')notice('Profile removed')
    if(rows.length&&!modelRequest)scanModels()
    tray()
  }
  render()
  if(action==='refresh'&&dialog.open&&$('#refreshLimits'))refreshActivity()
})
function workspacePicker(reveal){
  modal('Choose a workspace',`<p>This profile is already connected. Choose another workspace for the same login.</p>
    <div class="choices">${pending.workspaces.map((w,i)=>`<button data-workspace="${i}">${reveal?esc(w):'Workspace '+(i+1)}</button>`).join('')}</div>
    <div class="actions">${hidden?`<button id="workspaceNames" aria-pressed="${reveal}">${icon(reveal?'EyeOff':'Eye')}${reveal?'Hide':'Show'} names</button>`:''}${cancel()}</div>`)
}
function tray(){
  const t=totals(rows,31),last=t.days.at(-1)
  const today=new Date().toISOString().slice(0,10)
  const month=today.slice(0,7)
  const alerts=[]
  for(const [period,value,stamp] of [['daily',last?.date===today?last.tokens:0,today],['monthly',summary(t.days.filter(d=>d.date.startsWith(month))).sum,month]]){
    if(prefs[period]>0&&value>=prefs[period]&&prefs[period+'Sent']!==stamp){
      alerts.push(`${short(value)} tokens reached your ${period} alert.`)
      prefs[period+'Sent']=stamp
    }
  }
  if(prefs.lowQuota){
    const sent=Object.fromEntries(Object.entries(prefs.quotaSent||{}).filter(([,reset])=>reset*1000>Date.now()))
    for(const p of rows){
      if(p.duplicate||p.tokens==null)continue
      for(const w of quotas(p)){
        const id=key(p)+'/'+w.windowDurationMins
        if(w.resetsAt*1000<=Date.now()||100-w.usedPercent>prefs.lowQuota||sent[id]===w.resetsAt)continue
        sent[id]=w.resetsAt
        if(!alerts.includes('Low Codex quota. Check Account limits.'))alerts.push('Low Codex quota. Check Account limits.')
      }
    }
    prefs.quotaSent=sent
  }
  if(alerts.length){localStorage.settings4=JSON.stringify(prefs);notice(alerts.join(' '))}
  const {today:local,latest,limit}=activity(rows,localUsage,live)
  const hideUsage=prefs.showTray===false
  const status=modelError?'Scan failed':!t.counted?'No profiles':'Scanning…'
  const saved=modelError?' (saved)':''
  host?.postMessage({action:'tray',hideUsage,closeToTray:!!prefs.closeToTray,
    alert:hideUsage&&alerts.length?'A usage alert is ready in TokenTally.':alerts.join(' '),
    ...hideUsage?{}:{
      total:t.counted?num(t.total):pending?'Checking…':'Unavailable',
      today:local==null?status:num(local)+saved,
      session:latest?num(latest.sessionTokens)+saved:localUsage&&!modelError?'No session':status,
      limits:limit?remaining(limit)+' left · '+duration(limit.resetsAt)+' to reset':'Unavailable'
    }})
}
let chatRequest=null
const chatUsed=id=>localStorage.getItem('chatDesktop:'+id)==='1'
function chatPicker(){
  const choices=rows.filter(p=>p.chatKey).map(p=>`<button data-chat-open="${esc(p.chatKey)}">
    ${who(p)}<span class="pickAction">${chatUsed(p.chatKey)?'Open':'Set up'} ${icon('ArrowUpRight')}</span></button>`).join('')
  modal('Switch ChatGPT',`<div class="picker">
    <p>Each profile opens in its own desktop app window. Sign in with the matching account the first time. If Codex opens, choose ChatGPT in the sidebar menu.</p>
    <div class="choices">${choices||'<small>Connect a profile or refresh your accounts to get started.</small>'}</div>
    <div class="actions">${button('chatAdd','Plus','Add profile','plain link')}</div>
  </div>`)
}
function openChat(id){
  if(!host)return notice('Open TokenTally.exe to use this action.')
  if(chatRequest)return
  dialog.close()
  chatRequest={action:'launchChat',id,request:++counter}
  host.postMessage(chatRequest)
}
let showNames=false
function workspaceName(i){
  const s=sessions[i]
  if(showNames)return s.label
  const kind=s.kind||'Workspace'
  const same=sessions.filter(w=>(w.kind||'Workspace')===kind)
  return same.length>1?kind+' '+(same.indexOf(s)+1):kind
}
function switcher(loading=false){
  const linked=rows.map((p,i)=>p.id==='pc'?'':`<button data-open="${i}" ${loading?'disabled':''}>
    ${who(p,showNames)}<span class="pickAction">Open Codex ${icon('ArrowUpRight')}</span></button>`).join('')
  const choices=sessions.map((s,i)=>`<button data-session="${i}" class="${s.active?'current':''}" ${s.disabled||s.active?'disabled':''}>
    <span class="avatar" style="--ink:${s.active?'var(--mint)':'var(--purple)'}">${icon(s.kind==='Personal'?'UserRound':s.kind==='Work'?'BriefcaseBusiness':'Layers')}</span>
    <span class="pickName">${esc(workspaceName(i))}</span>
    <span class="pickAction">${s.active?icon('Check')+' Current':s.disabled?'Unavailable':'Switch '+icon('ArrowLeftRight')}</span></button>`).join('')
  const skeleton='<div class="placeholder" aria-hidden="true"><i></i><b></b><span></span></div>'.repeat(2)
  modal('Switch Codex',`<div class="picker">
    <div class="pickHeader"><h3>Default workspace</h3>${hidden?`<button class="plain link" id="reveal" ${loading?'disabled':''}>${icon(showNames?'EyeOff':'Eye')}${showNames?'Hide names':'Show names'}</button>`:''}</div>
    <p role="status">${loading?icon('RefreshCw')+' Finding your workspaces…':'New Codex windows will use this workspace.'}</p>
    <div class="choices workspaces" aria-busy="${loading}">${loading?skeleton:choices||'<small>No workspaces available.</small>'}</div>
    ${!loading&&sessions.some(s=>s.canAdd)?button('sessionAdd','Plus','Add a Codex login','plain link'):''}
    ${linked?`<div class="separate"><h3>Linked accounts</h3><p>Open a Codex window without changing your default.</p><div class="choices">${linked}</div></div>`:''}
  </div>`)
}
function confirmSwitch(i){
  modal('Switch default workspace?',`<p>New Codex sessions will use <b>${esc(workspaceName(i))}</b>. Restart any open sessions to use it there too.</p>
  <p>The <b>This PC</b> count will follow this workspace. Other linked profiles stay connected.</p>
  <div class="actions"><button id="backPicker">Back</button><button class="primary" data-activate="${i}">Switch workspace</button></div>`)
}
function filterModal(){
  modal('View usage',`<p>This only filters TokenTally. To change the active Codex account, open Profiles.</p><div class="choices">
  <button data-filter="-1">${icon('Layers')}All profiles ${!filter?icon('Check'):''}</button>
  ${rows.map((p,i)=>`<button data-filter="${i}" ${p.duplicate?'disabled':''}>${who(p)}${filter===key(p)?icon('Check'):''}</button>`).join('')}</div>`)
}
function settings(view){
  const toggle=(k,name,help,on)=>`<label class="prefToggle"><span>${name}<small>${help}</small></span>
    <input type="checkbox" role="switch" name="${k}" ${on?'checked':''}></label>`
  const choices=(k,name,values,selected)=>`<div class="themes" role="radiogroup" aria-label="${name}">
    ${values.map(([v,text])=>`<label><input type="radio" name="${k}" value="${v}" ${v===selected?'checked':''}>${text}</label>`).join('')}</div>`
  view.innerHTML=`<form id="prefs">
    <section><h2>${icon('Palette')}Appearance</h2>
      ${choices('theme','Appearance',[['dark',icon('Moon')+'Dark'],['light',icon('Sun')+'Light'],['system',icon('Monitor')+'System']],prefs.theme||'dark')}
      ${toggle('glow','Pointer highlight','Add a soft light to panels as the pointer moves.',prefs.glow!==false)}
      <h3>Chart range at launch</h3>
      ${choices('startRange','Chart range at launch',[[7,'7 days'],[28,'28 days'],[90,'90 days'],[0,'All']],prefs.startRange??28)}
    </section>
    <section><h2>${icon('Monitor')}Windows tray</h2>
      ${toggle('showTray','Show usage in the tray','Include token counts and remaining quota.',prefs.showTray!==false)}
      ${toggle('closeToTray','Keep running when closed','Use Quit in the tray to exit and install updates.',prefs.closeToTray)}
      <h3>Account refresh</h3>
      ${choices('refreshMinutes','Account refresh',[[5,'5 min'],[10,'10 min'],[0,'Manual']],refreshMinutes())}
      <small>Accounts also refresh at launch. Limits expire after 15 minutes without a refresh.</small>
    </section>
    <section><h2>${icon('Target')}Usage alerts</h2>
      <div class="fields">${['daily','monthly'].map(k=>`<label>${k==='daily'?'Daily':'Monthly'} tokens<input type="number" min="1" max="9007199254740991" name="${k}" value="${prefs[k]||''}" placeholder="Off"><small id="${k}Hint"></small></label>`).join('')}</div>
      <h3>Alert when quota falls to</h3>
      ${choices('lowQuota','Low quota alert',[[0,'Off'],[5,'5%'],[10,'10%'],[20,'20%']],prefs.lowQuota||0)}
      <small>Once per account and limit window. Daily and monthly totals combine all profiles in UTC.</small>
    </section>
    <section><h2>${icon('Coins')}Custom estimate</h2>
      <label>USD per million tokens<input type="number" min="0.000001" max="1000000" step="any" name="rate" value="${prefs.rate||''}" placeholder="Off"><small id="rateHint"></small></label>
      <p>Your rate applies to reported usage in Analytics. Models &amp; cost uses OpenAI rates separately.</p>
    </section>
    <small>Changes save automatically. Clear a number to turn it off.</small></form>`
  const form=$('#prefs')
  form.oninput=preview
  form.onchange=({target})=>{
    if(!target.validity.valid)return
    const k=target.name
    prefs[k]=target.type==='checkbox'?target.checked:k==='theme'?target.value:Number(target.value)
    if(k==='daily'||k==='monthly')delete prefs[k+'Sent']
    if(k==='glow')clearLight()
    if(k==='refreshMinutes')scheduleRefresh()
    localStorage.settings4=JSON.stringify(prefs)
    theme()
    tray()
  }
  form.onsubmit=e=>{e.preventDefault();go(previous)}
  preview()
}
function preview(){
  const form=$('#prefs')
  const today=new Date().toISOString().slice(0,10)
  const days=totals(rows,31).days.filter(d=>d.date.startsWith(today.slice(0,7)))
  for(const k of ['daily','monthly']){
    const input=form.elements[k]
    const result=summary(k==='daily'?days.filter(d=>d.date===today):days)
    const used=result.reported?short(result.sum):'No report'
    $('#'+k+'Hint').textContent=!input.validity.valid?'Enter a positive whole number':used+(input.value?' / '+short(+input.value):'')+(k==='daily'?' today':' this month')
  }
  const rate=form.elements.rate
  $('#rateHint').textContent=!rate.validity.valid?'Enter a rate from 0.000001 to 1,000,000':rate.value?'10M tokens ≈ '+(10*rate.value).toLocaleString('en-US',{style:'currency',currency:'USD',maximumFractionDigits:5}):'Enter a rate to preview the cost of 10M tokens.'
}
function manage(i){
  const p=rows[i],value=profile(p)
  modal('Manage profile',`<form id="edit"><p>${esc(label(p))}</p>
    <label>Nickname<input name="nickname" maxlength="35" placeholder="Use original name" value="${esc(hidden?'':value.name)}"></label>
    <h3>Profile color</h3><div class="swatches">${colors.map((c,j)=>`<input type="radio" name="color" aria-label="${['Lilac','Mint','Blue','Gold','Rose','Aqua'][j]}" style="--ink:${c}" value="${j}" ${color(p)===c?'checked':''}>`).join('')}</div>
    ${p.id!=='pc'?`<p><button type="button" data-cli="${i}">${icon('Monitor')}Open Codex in terminal</button></p>`:''}
    <div class="actions"><button class="danger" type="button" data-remove="${i}">Remove</button>${cancel()}${button('save',null,'Save','primary')}</div></form>`)
  $('#edit').onsubmit=e=>{
    e.preventDefault()
    const f=new FormData(e.currentTarget)
    prefs[key(p)]={name:f.get('nickname').trim()||(hidden?value.name:''),color:Number(f.get('color'))}
    save()
  }
}
function remove(i){
  const p=rows[i]
  modal('Remove profile?',`<p>Remove ${esc(label(p))} and its saved count from the dashboard? ${p.id==='pc'?'Your Codex CLI stays signed in.':'This signs out of this TokenTally connection.'}</p>
  ${p.chatKey?'<p>Removing this profile leaves ChatGPT data on this PC. Sign out in ChatGPT first if you want to end the session.</p>':''}
  <div class="actions">${cancel()}<button class="danger" data-confirm="${i}">Remove profile</button></div>`)
}

function who(p,visible=!hidden){
  const name=label(p,visible)
  const info=[p.id==='pc'&&name!=='This PC'?'This PC':'',p.plan?.replaceAll('_',' '),visible?p.workspace:''].filter(Boolean)
  return `<span class="who"><span class="avatar" style="--ink:${color(p)}">${p.id==='pc'?icon('Monitor'):esc(name[0]?.toUpperCase())}</span><span><bdi>${esc(name)}</bdi><small>${esc(info.join(' · '))}</small></span></span>`
}
function spark(p){
  const history=totals([p]).days
  const peak=Math.max(1,...history.map(d=>d.tokens))
  return `<div class="spark" style="--ink:${color(p)}" aria-label="Recent daily activity">${history.map(d=>`<b style="height:${d.tokens?Math.max(10,Math.round(100*d.tokens/peak)):5}%"></b>`).join('')}</div>`
}
function table(list,total){
  const recent=page==='Overview'
  return `<table><thead><tr><th>Account</th><th>Quota left · resets in</th><th>Last sync</th>${recent?'<th class="recent">Last 28 days</th>':''}<th class="share">Share</th><th>Lifetime tokens</th><th aria-label="Options"></th></tr></thead>
    <tbody>${list.map(p=>{
    const i=rows.indexOf(p),count=p.tokens!=null&&!p.duplicate,percent=count&&total?Number((BigInt(p.tokens)*1000n+total/2n)/total)/10:0
    const state=p.duplicate?'Already counted':p.error?count?'Saved count':'Unavailable':count?'Synced':'Checking'
    return `<tr><td><button data-filter="${i}" class="plain" ${p.duplicate?'disabled':''}>${who(p)}</button>
      <div class="launch">
        ${p.chatKey?`<button data-chat="${esc(p.chatKey)}" class="plain link" aria-label="Open ChatGPT for ${esc(label(p))}">ChatGPT ${icon('ArrowUpRight')}</button>`:''}
        ${p.id!=='pc'?`<button data-open="${i}" class="plain link" ${pending?'disabled':''}>Open Codex ${icon('ArrowUpRight')}</button>`:''}
      </div></td>
      <td>${p.duplicate?'—':`<button class="rowLimits" data-limits="${i}" aria-haspopup="dialog" title="View limits and usage for ${esc(label(p))}">${quotaSummary(p)}</button>`}</td>
      <td><span class="state ${p.error||p.duplicate?'warn':''}">${state}</span>${p.updated?`<small>${new Date(p.updated).toLocaleString('en-US',{month:'short',day:'numeric',hour:'numeric',minute:'2-digit'})}</small>`:''}</td>
      ${recent?`<td class="recent">${spark(p)}</td>`:''}<td class="share">${!count||!total?'—':`<div><span><b style="width:${percent}%;background:${color(p)}"></b></span>${percent}%</div>`}</td>
      <td class="amount">${count?num(BigInt(p.tokens)):'—'}</td><td><button class="icon" data-manage="${i}" aria-label="Manage ${esc(label(p))}" ${pending?'disabled':''}>${icon('Ellipsis')}</button></td></tr>
      ${p.error?`<tr class="issue"><td colspan="${recent?7:6}">${esc(p.error)}</td></tr>`:''}`
    }).join('')}</tbody></table>`
}
function options(values,selected,attr){
  return `<div class="segments">${values.map(v=>`<button data-${attr}="${v}" aria-pressed="${v===selected}">${typeof v==='number'?v?v+'D':'All':v}</button>`).join('')}</div>`
}
const ranges=()=>options([7,28,90,0],range,'range')
function chart(t,detailed){
  if(!t.days.length)return `<div class="blank">${pending?'Checking daily activity…':'No daily history available'}</div>`
  const plotted=groupDays(t.days,detailed?unit:'Day',t.counted)
  const peak=Math.max(1,...plotted.map(d=>d.tokens))
  const bar=d=>{
    const gap=d.tokens==null,partial=d.missing||d.profiles<t.counted
    const description=[date(d.date),d.end&&d.date!==d.end?'– '+date(d.end):'',gap?' · No data':' · '+num(d.tokens)+' tokens · '+(d.end?partial?'Partial':'All profiles':d.profiles+'/'+t.counted+' profiles')].join('')
    return `<button aria-label="${description}" class="bar ${gap?'gap':partial?'partial':'full'}" data-tip data-start="${d.date}" data-end="${d.end||d.date}"><span style="height:${100*d.tokens/peak}%;min-height:${gap||d.tokens?3:0}px"></span></button>`
  }
  const partial=plotted.some(d=>d.tokens!=null&&(d.profiles<t.counted||d.missing))
  return `<div class="chart"><div class="yaxis"><span>${short(peak)}</span><span>${short(Math.round(peak/2))}</span><span>0</span></div>
    <div class="plot">${plotted.map(bar).join('')}</div></div>
    <div class="ticks">${[...new Set([0,.25,.5,.75,1].map(x=>Math.round(x*(plotted.length-1))))].map(i=>`<span>${date(plotted[i].date)}</span>`).join('')}</div>
    <div class="legend"><span class="full">All profiles</span>${partial?'<span class="partial">Partial</span>':''}${plotted.some(d=>d.tokens==null)?'<span class="gap">No data</span>':''}</div>`
}
function heatmap(t){
  if(!t.days.length)return ''
  const days=totals(current(),364).days
  const months=days.map((d,i)=>d.date.endsWith('-01')&&i<days.length-14?`<span style="left:${i/days.length*100}%">${date(d.date).split(' ')[0]}</span>`:'').join('')
  const peak=Math.max(1,...days.map(d=>d.tokens))
  const offset=(new Date(days[0].date).getUTCDay()+6)%7
  return `<section><div class="line"><h2>Activity calendar</h2><small>${span(days)}</small></div>
    <div class="months">${months}</div><div class="heat"><div class="week"><small>Mon</small><small>Wed</small><small>Fri</small><small>Sun</small></div>
    <div class="cells">${'<span></span>'.repeat(offset)}${days.map(d=>{
      const level=d.tokens==null?-1:d.tokens?Math.ceil(Math.sqrt(d.tokens/peak)*4):0
      return `<button class="level${level}" data-tip data-start="${d.date}" aria-label="${date(d.date,true)} · ${level<0?'No data':num(d.tokens)+' tokens · '+d.profiles+'/'+t.counted+' profiles'}"></button>`
    }).join('')}</div></div>
    <div class="scale">No data <i class="level-1"></i> Less ${[0,1,2,3,4].map(i=>`<i class="level${i}"></i>`).join('')} More</div></section>`
}
const metric=(i,label,value,sub)=>`<div class="metric"><span>${icon(i)}${label}</span><strong>${value}</strong><small>${sub}</small></div>`
function change(list){
  const delta=trend(list,range)
  if(!delta)return ''
  return `<small class="trend"><b>${delta.percent>0?'+':''}${delta.percent}%</b> vs previous ${range} days · ${delta.days} matched ${delta.days===1?'day':'days'}</small>`
}
const periodStats=s=>`<div>${short(s.reported?s.sum:null)}<small>Reported tokens</small></div><div>${s.reported?s.active+' / '+s.reported:'—'}<small>Active days</small></div><div>${short(s.avg)}<small>Daily average</small></div>`
function overview(t,s,list){
  const state=pending?'Refreshing…':fault||t.missing||t.stale?'Check profiles':t.counted?'Up to date':'No profiles'
  const value=t.counted?num(t.total):'—'
  return `<section class="overview">
  <div class="summary">
    <div class="inline"><h2>Lifetime tokens</h2>${tool('info','Info','About token counts')}</div>
    <div class="figure"><strong id="total" style="--size:${Math.min(14,146/value.length)}cqw">${value}</strong>${t.counted?tool('copy','Copy','Copy total'):''}</div>
    <p class="scope">${t.counted} profile${t.counted===1?'':'s'} counted${t.missing?' · '+t.missing+' unavailable':''}${t.stale?' · '+t.stale+' saved':''}</p>
    <div class="minis">${periodStats(s)}</div>
    <div class="line"><span class="sync ${pending?'working':fault||t.missing||t.stale?'warn':''}">${icon(pending?'RefreshCw':fault||t.missing||t.stale?'TriangleAlert':'Check')}${state}</span><button id="modelLink" class="plain link">Models & cost ${icon('ArrowUpRight')}</button></div>
  </div>
  ${t.counted?`<div class="graph"><div class="line"><h2>Daily activity</h2>${ranges()}</div><div id="activityPlot">${chart(t,false)}${change(list)}</div></div>`:`<div class="art">${$('#stack').innerHTML}</div>`}
  </section>
  ${t.counted?'<section id="live" aria-label="Live usage on this PC"></section>':''}
  <section class="accounts"><div class="line sub"><h2>${filter?'Selected profile':'Profiles'}</h2><button class="plain link" data-page="Profiles">Manage profiles ${icon('ArrowUpRight')}</button></div>
  ${list.length?table(list,t.total):'<p>Choose Add profile to connect your first account.</p>'}</section>`
}
const profileScope=list=>JSON.stringify(list.map(p=>[p.id,key(p),p.duplicate,p.tokens!=null]))
let localUsage=null,live=[],scanScope='',modelRequest=0,modelError=false,scannedAt=0,manualScan=false
function scanModels(manual=false){
  if(!host||modelRequest)return
  scanScope=profileScope(rows)
  modelRequest=++counter
  modelError=false
  manualScan=manual
  host.postMessage({action:'models',request:modelRequest})
  if(manual)showModels()
}
const names=id=>esc(id.replace(/^gpt-/,'GPT-').replace(/-(astra|sol|luna|terra|codex)\b/,(_,m)=>' '+m[0].toUpperCase()+m.slice(1)))
function pollLocal(){
  if(rows.length&&Date.now()-scannedAt>=20000&&!pending)scanModels()
  refreshActivity()
}
const remaining=w=>Math.max(0,100-w.usedPercent)+'%'
function quotaSummary(p,full=false){
  return quotas(p).map(w=>{
    const name=windowName(w.windowDurationMins)
    if(w.resetsAt*1000<=Date.now())return `<span class="quota">${name}<small>${full?'Refresh to check reset':'Refresh due'}</small></span>`
    return `<span class="quota ${w.usedPercent>=90?'warn':''}" title="Resets ${new Date(w.resetsAt*1000).toLocaleString()}">
      <span>${name}</span><progress max="100" value="${100-w.usedPercent}" aria-label="${name} remaining quota"></progress>
      <b>${remaining(w)}${full?' left':''}</b><small>${full?'Resets in ':''}${duration(w.resetsAt)}</small></span>`
  }).join('')||`<small>${full?'Codex didn’t return a current limit.':'Unavailable'}</small>`
}
const windowName=m=>m%1440===0?m/1440+'d':m%60===0?m/60+'h':m+'m'
function duration(epoch){
  const minutes=Math.max(1,Math.ceil((epoch*1000-Date.now())/60000))
  return minutes>=1440?Math.floor(minutes/1440)+'d '+Math.floor(minutes%1440/60)+'h':minutes>=60?Math.floor(minutes/60)+'h '+minutes%60+'m':minutes+'m'
}
const time=n=>new Date(n).toLocaleTimeString('en-US',{hour:'numeric',minute:'2-digit'})
function refreshActivity(){
  for(const cell of $$('[data-limits]'))cell.innerHTML=quotaSummary(rows[+cell.dataset.limits])
  const box=$('#live')
  if(box){
    const {today,latest,limit}=activity(current(),localUsage,live)
    const status=modelError?'Scan failed':scannedAt?'Updated '+time(scannedAt):'Scanning…'
    if(!box.childElementCount)box.innerHTML=`<div><h2>On this PC</h2><small></small></div><div><small>Today · UTC</small><strong></strong></div><div><small>Latest session</small><strong></strong><small class="sessionModel"></small></div>
      <button class="plain" id="viewLive"><span><small>Account limits</small><b></b></span>${icon('ArrowUpRight')}</button>`
    box.querySelector('small').textContent=status
    box.classList.toggle('ready',!!scannedAt&&!modelError)
    const values=box.querySelectorAll('strong')
    values[0].textContent=num(today)
    values[1].textContent=num(latest?.sessionTokens)
    box.querySelector('.sessionModel').innerHTML=latest?names(latest.model)+' · '+dateText(latest.lastActive):''
    box.querySelector('b').textContent=limit?remaining(limit)+' left · '+duration(limit.resetsAt):'View profiles'
    box.querySelector('#viewLive').title=limit?label(rows.find(p=>p.limits?.includes(limit)))+' · '+windowName(limit.windowDurationMins)+' window · Resets in '+duration(limit.resetsAt):'View account limits and recent sessions'
  }
  if(dialog.open&&$('#limitRows')){
    const panel=$('#limitRows')
    panel.innerHTML=limitRows(panel.dataset.profile)
    $('#refreshLimits').disabled=!!pending
    $('#limitStatus').textContent=pending?'Refreshing…':fault
  }
  draw()
}
function dateText(ms){
  const stamp=new Date(ms).toISOString().slice(0,10)
  return stamp===new Date().toISOString().slice(0,10)?time(ms):date(stamp)
}
function limitRows(profileKey){
  const list=profileKey?rows.filter(p=>key(p)===profileKey):page==='Profiles'||$('#limitRows').hasAttribute('data-all')?rows:current()
  return list.filter(p=>!p.duplicate).map(p=>{
    const {latest,today}=activity([p],localUsage,live)
    return `<div class="limitRow">${who(p)}<div>${quotaSummary(p,true)}</div>
      <small>${today!=null&&p.tokens!=null?num(today)+' tokens today · ':''}${latest?`${num(latest.sessionTokens)} in the latest session · ${names(latest.model)} · ${new Date(latest.lastActive).toLocaleString()}`:modelError?'Local scan failed':localUsage?'No local session recorded':'Checking local sessions…'}</small></div>`
  }).join('')||'<p>This profile is no longer available.</p>'
}
function liveDialog(p,all=false){
  modal('Account limits & live usage',`<p>Each bar shows the allowance left for that window.</p>
    <div id="limitRows" data-profile="${p?esc(key(p)):''}" ${all?'data-all':''}></div>
    <small>${refreshMinutes()?'Codex limits refresh every '+refreshMinutes()+' minutes.':'Automatic account refresh is off.'} Local usage updates every 30 seconds. Days start at midnight UTC.</small>
    <div class="actions"><small id="limitStatus" role="status"></small><button id="refreshLimits" ${pending?'disabled':''}>${icon('RefreshCw')}Refresh accounts</button></div>`)
  refreshActivity()
}
const dollarsText=n=>n>0&&n<.01?'&lt;$0.01':n.toLocaleString('en-US',{style:'currency',currency:'USD'})
function inspectCosts(mode='All'){
  const list=current(),{days}=totals(list,range)
  const {daily,recorded}=costReport(localUsage||[],list,days)
  const selection=daily.filter(d=>mode==='All'||(mode==='Conflicts'?d.delta>0:d.delta==null||d.delta<0||d.local.total>d.local.priced))
  const modelRows=items=>items.map(m=>`<div class="inspectModel"><b>${names(m.id)}</b><span>${num(m.total)} tokens</span><b>${m.api?dollarsText(m.cost):'No rate'}</b><small>${num(m.input)} uncached · ${num(m.cached)} cached · ${num(m.output)} output</small></div>`).join('')
  modal('Cost inspector',`<div class="inspector">
    <div class="line"><strong>${filter?esc(label(list[0])):'All profiles'}</strong><small>${span(days)}</small></div>
    <p>Compare each profile’s reported total with sessions on this PC. A positive difference means more local tokens. Expand a row to see models and API prices.</p>
    ${recorded.total?`<details class="modelBreak"><summary>All recorded models · ${num(recorded.priced)} of ${num(recorded.total)} tokens priced</summary>${modelRows(recorded.items)}</details>`:''}
    <div class="line">${options(['All','Conflicts','Gaps'],mode,'inspect-mode')}<small>${selection.length===1?'1 entry':num(selection.length)+' entries'}</small></div>
    <div class="inspectGrid"><span>Profile / date</span><span>Reported</span><span>This PC</span><span>Difference</span><span>Local USD</span></div>
    ${selection.map(({p,date:stamp,reported,local,delta})=>`<details><summary class="inspectGrid">
      <span><b>${date(stamp,true)}</b><small>${esc(label(p))}${!hidden&&p.workspace?' · '+esc(p.workspace):''}</small></span>
      <span>${num(reported)}</span><span>${num(local.total)}</span><span class="${delta>0?'warn':''}">${delta>0?'+':''}${num(delta)}</span>
      <b>${local.priced?dollarsText(local.dollars):'—'}</b></summary>
      <small>${delta==null?'No daily report. Excluded from the projection.':delta>0?'Local count exceeds the daily report. Only the reported count is projected.':!local.total?'No local requests on this date.':num(local.priced)+' tokens with a published API rate.'}</small>${modelRows(local.items)}</details>`).join('')||'<p>No entries match this filter.</p>'}
    </div>`)
}
function weekly(t){
  const w=weekComparison(current(),t.days.at(-1)?.date)
  if(!w)return ''
  const diff=w.current-w.previous
  const line=(a,b,n)=>`<div class="weekLine"><span>${date(a)} – ${date(b)}</span><i><b style="width:${n*100/Math.max(w.previous,w.current,1)}%"></b></i><strong>${num(n)}</strong></div>`
  return `<section class="weeks"><div class="line"><h2>Week over week</h2><b>${!w.pairs?'':w.percent==null?(diff?'+'+num(diff)+' tokens':'No change'):(diff>0?'+':'')+w.percent+'%'}</b></div>
    ${w.pairs?line(w.start,w.end,w.current)+line(w.previousStart,w.previousEnd,w.previous):'<p>No matching reports for the previous week.</p>'}
    <small>Week through ${date(w.end,true)} · ${w.pairs} of ${w.possible} daily reports matched by profile and weekday</small></section>`
}
function showModels(){
  const box=$('#models')
  if(!box)return
  const list=current(),{days}=totals(list,range)
  const {items,total,dollars,credits,priced,credited,byProfile,reported,missing,conflicts,unmatched,recorded,daily,excess,shortfall,localOnly,
    projected,gapCost,periodTokens,unestimated}=costReport(localUsage||[],list,days)
  const expanded=box.querySelector('details')?.open
  const refresh=`${icon('RefreshCw')}${modelRequest?'Refreshing…':'Refresh'}`
  const busy=modelRequest?'disabled class="working"':''
  const updated=scannedAt?'Updated '+new Date(scannedAt).toLocaleTimeString():''
  const title=`<div class="line"><h2>Models & cost</h2><div class="actions"><small>${updated}</small><button id="rescan" data-rescan aria-label="Refresh models and cost" ${busy}>${refresh}</button></div></div>
    <p>${filter?esc(label(list[0])):'All profiles'} · ${span(days)}</p>`
  const decimal=n=>n.toLocaleString('en-US',{maximumFractionDigits:3})
  const percent=priced===reported?'100':Math.min(99.9,Math.round(1000*priced/reported)/10)
  const reasons=[['Reported tokens on days with higher local counts',conflicts],['No matching local record',shortfall],['No published API rate',total-priced]]
  const estimate=projected!=null?dollarsText(projected):'—'
  $('#costLabel').textContent=unestimated&&projected!=null?'Partial projection':'Projected API cost'
  $('#localCost').innerHTML=!localUsage&&modelRequest?'…':estimate
  $('#priceLink').textContent=localUsage&&reported?percent+'% matched':'Models & cost'
  box.innerHTML=title+(modelError?'<p role="alert" class="warn">Refresh failed. '+(localUsage?'Showing the last successful reading.':'Try again.')+'</p>':'')
  if(!localUsage||!days.length){
    if(!days.length||modelRequest)box.insertAdjacentHTML('beforeend',`<p role="status">${days.length?'Matching local sessions to profiles…':'No reported dates to price.'}</p>`)
    return draw()
  }
  box.insertAdjacentHTML('beforeend',`
    <div class="modelTotals">
      ${metric('Coins',unestimated?'Partial projection':'Projected API cost',estimate,num(reported-unestimated)+' tokens covered')}
      ${metric('Check','Matched cost',priced?dollarsText(dollars):'—',num(priced)+' priced tokens')}
      ${metric('TrendingUp','Estimated gap',missing>unestimated?dollarsText(gapCost):'—',num(missing-unestimated)+' tokens estimated')}
    </div>
    <div class="milestone coverage"><div class="line"><b>${num(reported)} reported tokens</b><small>${reported?percent+'% matched · ':''}${num(missing)} without a direct price</small></div>
    <progress value="${priced}" max="${reported||1}" aria-label="Share of reported tokens priced"></progress></div>
    ${unestimated?`<p class="warn">${num(unestimated)} tokens are excluded. Their profiles have no priced sample for this period.</p>`:''}
    ${byProfile.length>1?`<table class="accountCosts" aria-label="API cost by profile"><thead><tr><th>Profile</th><th>Reported</th><th>Priced</th><th>Unmatched</th><th>Projected USD</th></tr></thead>
    <tbody>${byProfile.map(r=>`<tr><td>${who(r.p)}</td><td>${num(r.reported)}</td><td>${r.reported==null?'—':num(r.priced)}</td><td>${r.reported==null?'—':num(r.missing)}</td><td>${r.projected==null?'—':dollarsText(r.projected)}</td></tr>`).join('')}</tbody></table>`:''}
    <div class="gapInfo">
      <div class="line"><h3>Cost inspector</h3><button id="inspect">Review daily counts ${icon('ArrowUpRight')}</button></div>
      ${excess?`<p>Local sessions exceed the daily reports by <b>${num(excess)} tokens</b> on conflicting dates. The projection excludes those extra tokens.</p>`:''}
      ${reasons.filter(([,n])=>n).map(([reason,n])=>`<div class="line"><span>${reason}</span><b>${num(n)}</b></div>`).join('')}
      ${localOnly?`<p>${num(localOnly)} local tokens had no corresponding daily report.</p>`:''}
      <p>${missing>unestimated?'Unmatched usage uses the profile’s daily rate. ':''}${periodTokens?num(periodTokens)+' tokens use its average for the period. ':''}${recorded.priced?'Local requests with known rates would cost '+dollarsText(recorded.dollars)+' at API prices. This separate figure overlaps the projection.':''}</p>
    </div>
    ${total?`<h3>Matched models</h3>
    <table><thead><tr><th>Model</th><th>Uncached input</th><th>Cached input</th><th>Output</th><th>Est. USD</th></tr></thead><tbody>
    ${items.map((m,i)=>`<tr><td><i style="background:${colors[i%colors.length]}"></i>${names(m.id)}</td>${[m.input,m.cached,m.output].map(n=>`<td title="${num(n)}">${short(n)}</td>`).join('')}<td>${m.api?dollarsText(m.cost):'—'}</td></tr>`).join('')}</tbody></table>
    `:'<p>No local model records matched the reported counts.</p>'}
    <p>Projections assume similar models and cache use. Actual charges may differ. ${credited?decimal(credits)+' Standard credits for '+num(credited)+' matched tokens.':''}</p>
    <div class="modelFooter"><button data-rescan aria-label="Refresh models and cost" ${busy}>${refresh}</button>
    <details ${expanded?'open':''}><summary>OpenAI rates & calculation</summary>
    ${unmatched.total?`<p class="unmatched"><b>All local requests · ${num(priced+unmatched.priced)} priced tokens · ${priced+unmatched.priced?dollarsText(dollars+unmatched.dollars):'—'}</b></p>
    <small>This separate comparison includes local requests on days with conflicting or absent reports. Do not add it to the projection.</small>`:''}
    <p>The projection adds matched costs and estimated gaps. For conflicting counts, only the reported token count is multiplied by the local rate. A profile’s average is its local API cost divided by its priced tokens on reported dates.</p>
    <p>Standard rates per million tokens, checked Dec 30, 2026. Multiply uncached input, cached input and output by their respective prices, then add the results. Long rates apply above 272,000 input tokens where published.</p>
    ${recorded.items.map(m=>`<div class="rateLine"><b>${names(m.id)}</b><small>USD · ${m.api?m.api.map(n=>'$'+n).join(' / '):'Unavailable'}</small><small>Credits · ${m.credit?m.credit.join(' / '):'Unavailable'}</small></div>`).join('')}
    <small>OpenAI API pricing · developers.openai.com/api/docs/pricing</small><small>ChatGPT Plus, Pro and Business · help.openai.com/en/articles/12642688</small>
    </details></div>`)
  draw()
}
function analytics(t,s){
  const price=prefs.rate&&s.reported?(s.sum/1e6*prefs.rate).toLocaleString('en-US',{style:'currency',currency:'USD',maximumFractionDigits:2}):'—'
  return `<section class="analysis"><div class="line"><h2>Reported usage</h2>${ranges()}</div>
  <div class="metrics">${metric('Layers','Tokens',short(s.reported?s.sum:null),s.reported+' reported days')}
    ${metric('CalendarDays','Daily average',short(s.avg),'Per reported day')}
    ${metric('TrendingUp','30-day forecast',short(s.reported>=3?s.avg*30:null),s.reported>=3?'Daily average × 30':'Needs 3 reported days')}
    <div class="metric"><span>${icon('Coins')}<span id="costLabel">Projected API cost</span></span><strong id="localCost">—</strong><small><button class="plain link" id="modelLink"><span id="priceLink">Models & cost</span> ${icon('ArrowUpRight')}</button></small></div></div>
    <div class="line"><small>${span(t.days)}</small>${options(['Day','Week','Month'],unit,'unit')}</div><div id="activityPlot">${chart(t,true)}${change(current())}</div>
    <div class="line"><small>Forecast includes partial days and skips missing days.</small><button class="plain link" id="rate">${prefs.rate?'Custom estimate · '+price:'Set a custom rate'}</button></div></section>
    <section id="models"></section>
    ${weekly(t)}
    ${heatmap(t)}
    <section><h2>Profile comparison</h2><small>Reported tokens in this period</small>${comparison(t)}</section>`
}
function comparison(t){
  if(!t.days.length)return '<p>No daily data.</p>'
  const items=current().filter(p=>!p.duplicate&&p.tokens!=null).map(p=>({p,...summary((p.days||[]).filter(d=>d.startDate>=t.days[0].date&&d.startDate<=t.days.at(-1).date))})).sort((a,b)=>b.sum-a.sum)
  const max=Math.max(1,...items.map(x=>x.sum))
  return items.map(({p,sum,reported})=>`<div class="compare">${who(p)}<span><b style="width:${sum/max*100}%;background:${color(p)}"></b></span><strong>${reported?num(sum):'—'}</strong></div>`).join('')
}
function breakdown(start,end=start){
  const days=totals(current(),0).days.filter(d=>d.date>=start&&d.date<=end)
  const s=summary(days)
  if(page==='Records'){
    const panel=document.querySelector('[data-day-detail="'+start+'"]')
    const trigger=document.querySelector('[data-start="'+start+'"]')
    if(!panel)return
    const opening=panel.hidden
    $$('.dayDetail').forEach(item=>item.hidden=true)
    $$('[data-start]').forEach(item=>item.setAttribute('aria-expanded','false'))
    if(!opening)return
    panel.innerHTML=s.reported?'<strong>'+num(s.sum)+' reported tokens</strong><small>'+s.reported+' of '+days.length+' days reported. A dash means no reading.</small>'+comparison({days}):'<small>No profiles reported usage for this date.</small>'
    panel.hidden=false
    trigger?.setAttribute('aria-expanded','true')
    return
  }
  const models=page==='Analytics'?costReport(localUsage||[],current(),days).items:[]
  const local=models.length?`<h3>Matched models</h3>${models.map(m=>`<div class="rateLine"><b>${names(m.id)}</b>${num(m.total)} tokens</div>`).join('')}`:''
  modal(start===end?date(start,true):span(days),(s.reported?`<h3>${num(s.sum)} reported tokens</h3><p>${s.reported} of ${days.length} days reported. A dash means no reading.</p>${comparison({days})}`:'<p>No profiles reported usage for this date.</p>')+local)
}
function records(t,s){
  const top=t.days.filter(d=>d.tokens>0).sort((a,b)=>b.tokens-a.tokens).slice(0,5)
  const target=[1000,1e4,1e5,1e6,1e7,1e8,1e9,1e10,1e11,1e12,1e13].find(n=>BigInt(n)>t.total)
  const recent=t.days.findLastIndex(d=>!d.tokens)
  const run=t.days.length-recent-1
  const goals=[['Layers','First million',t.total>=1000000n,'1M lifetime tokens'],['Flame','On a roll',s.streak>=7,'7 consecutive active days'],['CalendarDays','Regular',s.active>=30,'30 active days'],['Mountain','Big day',s.peak?.tokens>=1e7,'10M tokens in a day'],['Medal','Nine digits',t.total>=100000000n,'100M lifetime tokens'],['Trophy','Billion club',t.total>=1000000000n,'1B lifetime tokens'],['Flame','Unbroken',s.streak>=30,'30 consecutive active days'],['TrendingUp','Peak performance',s.peak?.tokens>=1e8,'100M tokens in a day'],['Layers','Ten billion',t.total>=10000000000n,'10B lifetime tokens']]
  return `<section class="bests"><div class="line"><h2>Personal bests</h2><small>${span(t.days)}</small></div>
  <div class="metrics">${metric('Mountain','Peak day',short(s.peak?.tokens),date(s.peak?.date,true))}${metric('Flame','Longest streak',s.streak+' days','Current streak · '+run+' days')}${metric('CalendarDays','Active days',s.active,'Across saved history')}${metric('Trophy','Next milestone',target?short(target):'Complete',target?short(BigInt(target)-t.total)+' to go':'All goals reached')}</div>
  ${target&&t.counted?`<div class="milestone"><div class="line"><b>${num(t.total)} lifetime tokens</b><span>${(Number(t.total*1000n/BigInt(target))/10).toFixed(1)}% of ${short(target)}</span></div><progress value="${t.total}" max="${target}" aria-label="Lifetime milestone"></progress></div>`:''}</section>
  ${top.length?`<section class="ranking"><div class="line"><h2>Top days</h2><small>Highest reported days · choose one for the profile breakdown</small></div>${top.map((d,i)=>`<button data-start="${d.date}" aria-controls="day-detail-${i}" aria-expanded="false" aria-label="${date(d.date,true)}, ${num(d.tokens)} reported tokens, ${d.profiles} of ${t.counted} profiles"><span class="dayRank">${i+1}</span><span class="dayDate">${date(d.date,true)}</span><i class="dayBar"><b style="width:${100*d.tokens/top[0].tokens}%"></b></i><small class="dayCoverage">${d.profiles}/${t.counted} profiles</small><strong class="dayTokens">${num(d.tokens)}</strong>${icon('ArrowUpRight')}</button><div class="dayDetail" id="day-detail-${i}" data-day-detail="${d.date}" hidden></div>`).join('')}</section>`:''}
  <section class="achievements"><div class="line"><h2>Achievements</h2><small>${goals.filter(g=>g[2]).length} of ${goals.length} earned</small></div><div class="badges">${goals.map(([i,title,won,description])=>`<div class="${won?'won':''}">${icon(i)}<div><b>${title}</b><small>${description} · ${won?'Earned':'Locked'}</small></div></div>`).join('')}</div></section>`
}

function profileResults(){
  const matches=rows.filter(p=>[label(p),p.plan,hidden?'':p.workspace].join(' ').toLowerCase().includes(query.trim().toLowerCase()))
  if(order==='name')matches.sort((a,b)=>label(a).localeCompare(label(b)))
  if(order==='usage')matches.sort((a,b)=>Number(BigInt(b.duplicate?-1:b.tokens??-1)-BigInt(a.duplicate?-1:a.tokens??-1)))
  if(order==='issues')matches.sort((a,b)=>Number(!!b.error)-Number(!!a.error))
  if(order==='limit'){
    const used=p=>activity([p],null,[]).limit?.usedPercent??-1
    matches.sort((a,b)=>used(b)-used(a))
  }
  return matches.length?table(matches,totals(rows).total):'<p>No matching profiles.</p>'
}
function current(){return filter?rows.filter(p=>key(p)===filter&&!p.duplicate):rows}
function render(){
  if(filter&&!current().length)filter=''
  const list=current(),scope=filter?label(list[0]):'All profiles'
  const t=totals(list,page==='Records'||page==='Wrapped'?0:range)
  const s=summary(t.days)
  const nav=$('nav')
  if(!nav.childElementCount)nav.innerHTML=Object.entries(pages).map(([name,i])=>`<button data-page="${name}" ${name==='Settings'?'id="settings" aria-keyshortcuts="Control+," title="Settings (Ctrl+,)"':''}>${icon(i)}<span>${name}</span></button>`).join('')
  if(nav.querySelector('[aria-current]')?.dataset.page!==page){
    nav.querySelector('[aria-current]')?.removeAttribute('aria-current')
    nav.querySelector(`[data-page="${page}"]`).setAttribute('aria-current','page')
  }
  $('.tools').innerHTML=`<button id="chats" aria-label="Switch ChatGPT" title="Switch ChatGPT (Ctrl+Shift+G)" aria-keyshortcuts="Control+Shift+G" aria-haspopup="dialog">${icon('MessageCircle')}<span>ChatGPT</span></button>`+tool('privacy',hidden?'EyeOff':'Eye',hidden?'Show details':'Hide details')
  if(page==='Settings'&&$('#prefs')){
    draw()
    return preview()
  }
  const all=totals(rows)
  const heading=page==='Profiles'?'Profiles':page==='Records'?'Records & milestones':page==='Wrapped'?'TokenTally Wrapped':page
  const ctrls=page==='Settings'?'<button class="primary" form="prefs" id="done">Done</button>':page==='Analytics'?button('csv','Download','CSV')+button('print','Printer','Print / PDF'):
    page==='Profiles'?button('sessions','ArrowLeftRight','Switch Codex')+button('add','Plus','Add profile','primary'):
    page==='Overview'?button('sessions','ArrowLeftRight','Switch Codex')+button('refresh','RefreshCw','Refresh')+button('add','Plus','Add profile','primary'):''
  main.innerHTML=`<div class="line pagehead"><div class="title"><h1>${heading}</h1>
    ${['Profiles','Settings'].includes(page)?'':`<button id="filter" title="Filter this dashboard">${icon(filter?'UsersRound':'Layers')}<span>${esc(scope)}</span>${icon('ChevronDown')}</button>`}</div><div class="actions">${ctrls}</div></div>
    ${fault?`<p role="alert" class="warning">${esc(fault)}</p>`:''}
    ${all.missing||all.stale||fault?`<div class="warning line"><span>${all.stale?all.stale+' saved count'+(all.stale===1?'':'s')+' included. ':''}${all.missing?all.missing+' unavailable profile'+(all.missing===1?'':'s')+' excluded.':''}</span>${rows.some(p=>p.error?.includes('locate'))?button('locate','Monitor','Locate Codex'):''}</div>`:''}
    <div id="view"></div>
    <footer><span>Work and Codex tokens · Chat messages excluded</span><button class="plain" id="about">${icon('Info')} How it works</button></footer>`
  const view=$('#view')
  if(page==='Settings')settings(view)
  else if(page==='Wrapped')view.append(wrapped({total:t.total,counted:t.counted,days:t.days,save:base64=>send('savePng',base64)}))
  else if(page==='Overview'){view.innerHTML=overview(t,s,list);refreshActivity()}
  else if(page==='Analytics'){
    view.innerHTML=analytics(t,s)
    pollLocal()
    showModels()
  }
  else if(page==='Records')view.innerHTML=records(t,s)
  else {
    view.innerHTML=`<section class="profilePage"><div class="line"><h2>${all.counted} counted · ${all.counted?num(all.total):'—'} tokens</h2>${button('refresh','RefreshCw','Refresh')}</div>
    <p>Choose a name to filter usage. Use ChatGPT for chats or Open Codex for a separate desktop session.</p>
    ${all.counted?'<button id="profileLimits">Account limits &amp; live usage</button>':''}
    ${rows.length?`<div class="directory"><input id="search" type="search" value="${esc(query)}" aria-label="Search profiles" placeholder="Search profiles"><div class="segments" id="order" role="group" aria-label="Sort profiles">${Object.entries({default:'Default',usage:'Most tokens',limit:'Least left',name:'Name A–Z',issues:'Errors first'}).map(([value,text])=>`<button data-order="${value}" aria-pressed="${value===order}">${text}</button>`).join('')}</div></div><div id="results">${profileResults()}</div>`:'<p>No profiles connected.</p>'}
    ${rows.some(p=>p.id==='pc')?'':button('local','Monitor','Include this PC')}</section>`
    if(rows.length){
      $('#order').onclick=e=>{
        const sort=e.target.closest('[data-order]')
        if(!sort)return
        order=sort.dataset.order
        for(const option of document.querySelectorAll('[data-order]'))option.setAttribute('aria-pressed',option===sort)
        $('#search').oninput()
      }
      $('#search').oninput=()=>{
        query=$('#search').value
        $('#results').innerHTML=profileResults()
        draw()
      }
    }
  }
  if(page==='Analytics'&&!s.reported)$('#csv').disabled=true
  if($('#sessions')){
    $('#sessions').title='Switch Codex (Ctrl+Shift+S)'
    $('#sessions').setAttribute('aria-keyshortcuts','Control+Shift+S')
  }
  if(pending)for(const el of $$('#refresh,#add,#local,#sessions,#locate,#csv,#print'))el.disabled=true
  draw()
  bindChartKeys('.plot,.cells')
}
function bindChartKeys(selector){
  tip.hidden=true
  for(const container of $$(selector)){
    const items=[...container.querySelectorAll('[data-tip]')]
    items.forEach((item,i)=>item.tabIndex=i===items.length-1?0:-1)
    container.onkeydown=e=>{
      const step=container.classList.contains('cells')?7:1
      const delta={ArrowRight:step,ArrowLeft:-step,ArrowUp:-1,ArrowDown:1,Home:-items.length,End:items.length}[e.key]
      if(!delta)return
      e.preventDefault()
      const next=items[Math.min(items.length-1,Math.max(0,items.indexOf(e.target)+delta))]
      e.target.tabIndex=-1;next.tabIndex=0;next.focus()
    }
  }
}
function go(name){
  if(page==='Settings'){
    if(!$('#prefs').reportValidity())return
    document.activeElement.blur()
  }else if(name==='Settings')previous=page
  $('#status').textContent='';page=name;render();window.scrollTo(0,0);main.focus({preventScroll:true})
}
function copy(){
  const total=$('#total')
  navigator.clipboard.writeText(total.textContent.replaceAll(',','')).then(()=>notice('Total copied'),()=>{
    window.getSelection().selectAllChildren(total);notice('Press Ctrl+C to copy')
  })
}
document.addEventListener('click',e=>{
  const b=e.target.closest('button')
  if(!b||b.disabled||b.id==='close')return
  const d=b.dataset,id=b.id
  if(id==='chats')return chatPicker()
  if(id==='chatAdd')return send('add')
  if(d.chatOpen)return openChat(d.chatOpen)
  if(d.chat){
    const p=rows.find(p=>p.chatKey===d.chat)
    if(!p)return notice('Refresh your profiles and try again.')
    if(chatUsed(d.chat))return openChat(d.chat)
    return modal('Open ChatGPT',`<div class="picker">${who(p)}</div>
      <p>Sign in with this account in the desktop app and check the workspace. If Codex opens, choose ChatGPT in the sidebar menu.</p>
      <p>Your existing Codex sessions stay open. Browser sign-ins stay in the browser.</p>
      <div class="actions">${cancel()}<button class="primary" data-chat-open="${esc(d.chat)}">Open ChatGPT ${icon('ArrowUpRight')}</button></div>`)
  }
  if(id==='inspect')return inspectCosts()
  if(d.inspectMode){
    inspectCosts(d.inspectMode)
    dialog.querySelector('[data-inspect-mode][aria-pressed=true]').focus()
    return
  }
  if(id==='workspaceNames'){
    workspacePicker(b.getAttribute('aria-pressed')!=='true')
    $('#workspaceNames').focus()
    return
  }
  if(id==='profileLimits'||id==='viewLive')return liveDialog()
  if(d.limits!=null)return liveDialog(rows[+d.limits])
  if(id==='refreshLimits')return send('refresh')
  if(b.hasAttribute('data-rescan'))return scanModels(true)
  if(id==='modelLink'){if(page!=='Analytics')go('Analytics');$('#models').scrollIntoView();return}
  if(d.start)return breakdown(d.start,d.end)
  if(d.page)return d.page===page?undefined:go(d.page)
  if(d.range||d.unit){
    if(b.getAttribute('aria-pressed')==='true')return
    if(d.range)range=Number(d.range)
    else unit=d.unit
    // Only Analytics range changes affect the other panels (costs, models and comparisons).
    if(page==='Analytics'&&d.range){
      render()
      $('[data-range][aria-pressed=true]').focus({preventScroll:true})
      return
    }
    const list=current(),t=totals(list,range)
    if(page==='Overview')$('.overview .minis').innerHTML=periodStats(summary(t.days))
    for(const option of b.parentElement.children)option.setAttribute('aria-pressed',option===b)
    $('#activityPlot').innerHTML=chart(t,page==='Analytics')+change(list)
    return bindChartKeys('.plot')
  }
  if(d.filter!=null){filter=d.filter==='-1'?'':key(rows[+d.filter]);dialog.close();return go(page==='Profiles'?'Overview':page)}
  if(d.cli!=null||d.open!=null){
    if(pending)return notice('Wait for the current sync to finish.')
    const i=Number(d.cli??d.open)
    const name=esc(label(rows[i],b.closest('.picker')?showNames:!hidden))
    if(d.open!=null)return modal('Open Codex?',`<p><b>${name}</b> will open in its own desktop window with separate history and settings. Your default workspace stays the same.</p><p>Check the account in Codex before you start.</p><div class="actions">${cancel()}<button class="primary" data-desktop="${i}">Open Codex</button></div>`)
    modal('Open Codex in a terminal?',`<p>Choose a folder to open Codex as ${name}. Your default workspace stays the same.</p><div class="actions">${cancel()}<button class="primary" data-launch="${i}">Choose folder</button></div>`)
    return
  }
  if(d.desktop!=null)return send('launchDesktop',rows[+d.desktop].id)
  if(d.launch!=null){dialog.close();return send('launchCli',rows[+d.launch].id)}
  if(d.manage!=null)return manage(+d.manage)
  if(d.remove!=null)return remove(+d.remove)
  if(d.confirm!=null){close();return send('remove',rows[+d.confirm].id)}
  if(id==='reveal'){showNames=!showNames;switcher();$('#reveal').focus();return}
  if(id==='backPicker')return switcher()
  if(d.session!=null)return confirmSwitch(+d.session)
  if(d.activate!=null)return send('activate',sessions[+d.activate].id)
  if(d.workspace!=null){
    host.postMessage({action:'workspace',request:pending.request,id:d.workspace})
    content.innerHTML='<p>Checking workspace usage…</p>'
    return
  }
  if(id==='cancel'){e.preventDefault();return close()}
  if(id==='privacy'){query='';hidden=!hidden;localStorage.private=hidden?'on':'off';return render()}
  if(id==='copy')return copy()
  if(id==='filter')return filterModal()
  if(id==='rate'){go('Settings');return $('#prefs [name=rate]').focus()}
  if(['about','info'].includes(id)){e.preventDefault();return modal('How TokenTally works',$('#aboutTemplate').innerHTML)}
  if(id==='choose'){dialog.close();return send('locate')}
  if(id==='csv'){
    const t=totals(current(),range)
    return send('saveCsv',btoa(csv(t.days,t.counted)))
  }
  if(['add','local','refresh','sessions','sessionAdd','print','locate'].includes(id))send(id)
})
const tip=document.createElement('div')
tip.id='tip'
tip.hidden=true
document.body.append(tip)
function hover(e){
  const b=e.target.closest('[data-tip]')
  if(!b){tip.hidden=true;return}
  tip.textContent=b.getAttribute('aria-label')
  tip.hidden=false
  const box=b.getBoundingClientRect()
  const width=tip.offsetWidth
  const x=Math.max(8,Math.min(box.x+box.width/2-width/2,innerWidth-width-18))
  const y=Math.max(6,box.y-tip.offsetHeight-6)
  tip.style.transform=`translate(${x}px,${y}px)`
}
for(const evt of ['pointerover','focusin'])document.addEventListener(evt,hover)
for(const evt of ['scroll','pointerleave','focusout'])document.addEventListener(evt,()=>tip.hidden=true)
document.addEventListener('keydown',e=>{
  if(dialog.open)return
  if(e.ctrlKey&&e.shiftKey&&e.code==='KeyG'){
    e.preventDefault()
    if(!e.repeat)chatPicker()
  }
  if(e.ctrlKey&&e.shiftKey&&e.code==='KeyS'){
    e.preventDefault()
    if(!e.repeat&&!pending)send('sessions')
  }
  if(e.ctrlKey&&e.key===','){
    e.preventDefault()
    if(!e.repeat&&page!=='Settings')go('Settings')
  }
  if(e.key==='Escape'){
    tip.hidden=true
    if(page==='Settings'&&!e.repeat){
      for(const input of $$('#prefs input:invalid'))input.value=prefs[input.name]||''
      go(previous)
    }
  }
})
const motion=matchMedia('(hover:hover) and (prefers-reduced-motion:no-preference) and (forced-colors:none)')
let frame=0,lit
function clearLight(){
  cancelAnimationFrame(frame)
  lit?.classList.remove('lit')
  lit=null
}
document.addEventListener('pointermove',e=>{
  if(prefs.glow===false||!motion.matches||e.pointerType==='touch')return
  const target=e.target.closest('.plot,.cells')?null:e.target.closest('section,dialog')
  if(target!==lit)clearLight()
  if(!target)return
  lit=target
  cancelAnimationFrame(frame)
  frame=requestAnimationFrame(()=>{
    const rect=target.getBoundingClientRect()
    target.style.setProperty('--mx',e.clientX-rect.left+'px')
    target.style.setProperty('--my',e.clientY-rect.top+target.scrollTop+'px')
    target.classList.add('lit')
  })
})
document.addEventListener('pointerleave',clearLight)
window.addEventListener('blur',clearLight)
document.addEventListener('scroll',clearLight,true)
motion.addEventListener('change',clearLight)
send('list')
tray()
setInterval(pollLocal,30000)
scheduleRefresh()
