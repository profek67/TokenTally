import {createElement, CircleHelp, X, Plus, Info, Copy, Ellipsis, RefreshCw, Trash2, Eye, EyeOff, Monitor, Check, TriangleAlert, Clock3} from 'lucide'
import {totals} from './stats.js'

const $=s=>document.querySelector(s)
const icons={help:CircleHelp,close:X,plus:Plus,info:Info,copy:Copy,more:Ellipsis,refresh:RefreshCw,trash:Trash2,eye:Eye,hide:EyeOff,pc:Monitor,check:Check,warning:TriangleAlert,clock:Clock3}
function drawIcons(){
  for(const node of document.querySelectorAll('[data-i]')) {
    const icon=createElement(icons[node.dataset.i])
    icon.setAttribute('aria-hidden','true')
    node.replaceWith(icon)
  }
}
const num=n=>BigInt(n).toLocaleString('en-US')
const esc=s=>String(s).replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;')
const day=d=>new Date(d+'T00:00Z').toLocaleDateString('en-US',{month:'short',day:'numeric',timeZone:'UTC'})
const stamp=n=>new Date(n).toLocaleString('en-US',{month:'short',day:'numeric',hour:'numeric',minute:'2-digit'})
const main=$('#main'),dialog=$('dialog'),content=$('#content')
const host=window.chrome?.webview
let rows=[],counter=0,pending=null,toast,hidden=localStorage.getItem('private')==='on',fault=''
let auth=false
function notice(text){
  clearTimeout(toast)
  $('#status').textContent=text
  toast=setTimeout(()=>$('#status').textContent='',3000)
}
function modal(title,html){
  $('#dialogTitle').textContent=title
  content.innerHTML=html
  drawIcons()
  if(!dialog.open)dialog.showModal()
  dialog.scrollTop=0
}
function close(){
  if(auth&&pending){
    host.postMessage({action:'cancel',request:pending.request})
    content.innerHTML='<p>Canceling sign-in…</p>'
  }else dialog.close()
}
$('#close').onclick=close
dialog.oncancel=e=>{e.preventDefault();close()}
$('#help').onclick=()=>{
  modal('How TokenTally works',$('#about').innerHTML)
  $('#choose').onclick=()=>{close();send('locate')}
}
$('#privacy').onclick=()=>{
  hidden=!hidden
  localStorage.setItem('private',hidden?'on':'off')
  render()
}
function send(action,id){
  if(!host){fault='Open TokenTally.exe to connect to the Codex CLI.';render();return}
  if(pending)return
  pending={action,request:++counter,id}
  if(action==='add'){
    auth=true
    modal('Sign in with ChatGPT',`<progress aria-label="Waiting for sign-in"></progress>
      <p>Choose a different account or workspace in your browser. OpenAI will sign you in through Codex. Come back here when it finishes.</p>
      <p>This connection is separate from your usual Codex session.</p>
      <div class="actions"><button id="cancel">Cancel sign-in</button></div>`)
    $('#cancel').onclick=close
  }
  host.postMessage(pending)
  render()
}
host?.addEventListener('message',({data})=>{
  if(pending?.request!==data.request)return
  const {action}=pending
  if(action==='add'&&data.workspaces){
    modal('Choose a workspace',`<p>The profile you signed in to is already connected. Choose another workspace for this account.</p>
      <div class="choices">${data.workspaces.map((label,i)=>`<button data-workspace="${i}">${esc(label)}</button>`).join('')}</div>
      <div class="actions"><button id="cancel">Cancel</button></div>`)
    $('#cancel').onclick=close
    content.querySelectorAll('[data-workspace]').forEach(button=>button.onclick=()=>{
      host.postMessage({action:'workspace',request:data.request,id:button.dataset.workspace})
      content.innerHTML='<p role="status">Checking workspace usage…</p>'
    })
    content.querySelector('[data-workspace]')?.focus()
    return
  }
  pending=null
  if(auth){auth=false;dialog.close()}
  if(data.error){
    if(action==='list'||action==='refresh')fault=data.error
    else if(!data.error.includes('canceled')){
      modal(action==='add'?'Couldn’t add profile':'Couldn’t update profiles',`<p role="alert">${esc(data.error)}</p><div class="actions"><button id="ok">Close</button></div>`)
      $('#ok').onclick=close
    }
  }else{
    fault=''
    rows=data.result
    if(action==='remove')notice('Profile removed')
    if(action==='add'||action==='local')notice('Profile added')
  }
  if(action==='list'&&!data.error){send('refresh');return}
  render()
})

function chart(days,counted){
  if(!days.length)return `<div class="noDays"><i data-i="clock"></i><span>${pending?'Checking daily activity…':'No daily history available'}</span></div>`
  const peak=Math.max(...days.map(d=>d.tokens),1)
  return `<div class="graph">
    <div class="line caption"><strong>Daily tokens</strong><span>${day(days[0].date)} – ${day(days.at(-1).date)}</span></div>
    <div class="plot">${days.map(d=>{
      const label=d.profiles?num(d.tokens)+' tokens · '+d.profiles+'/'+counted+' profiles':'No data'
      const state=!d.profiles?'gap':d.profiles<counted?'partial':'full'
      return `<button class="bar ${state}" aria-label="${day(d.date)} · ${label}"><span style="height:${100*d.tokens/peak}%"></span></button>`
    }).join('')}<div id="tip" hidden></div></div>
    <div class="line dates"><span class="key full">All profiles</span>${days.some(d=>d.profiles&&d.profiles<counted)?'<span class="key partial">Partial</span>':''}${days.some(d=>!d.profiles)?'<span class="key gap">No data</span>':''}<span>${num(days.reduce((sum,d)=>sum+BigInt(d.tokens??0),0n))} reported tokens</span></div>
  </div>`
}
function name(p,i){
  return hidden||!p.email?(p.id==='pc'?'This PC':'Profile '+(i+1)):p.email
}
function account(p,i,total){
  const label=esc(name(p,i)), isPC=p.id==='pc'
  const plan=esc([isPC&&!hidden&&p.email?'This PC':null,p.plan?.replace(/(^|_)([a-z])/g,(_,sep,c)=>(sep?' ':'')+c.toUpperCase()),hidden?null:p.workspace].filter(Boolean).join(' · '))
  const detail=p.duplicate?'Already counted':p.error?(p.tokens==null?'Unavailable':'Saved count'):p.tokens==null?'Checking':'Synced'
  const percent=total>0n&&p.tokens!=null&&!p.duplicate?Number(BigInt(p.tokens)*1000n/total)/10:0
  return `<tr>
    <td><div class="who"><span class="avatar">${isPC?'<i data-i="pc"></i>':esc(name(p,i)[0].toUpperCase())}</span>
    <div><bdi>${label}</bdi><small>${plan}</small></div></div></td>
    <td><span class="state ${p.error||p.duplicate?'stale':''}">${detail}</span><small>${p.updated?stamp(p.updated):''}</small></td>
    <td class="share">${p.tokens==null||p.duplicate?'—':`<div><span><b style="width:${percent}%"></b></span>${percent}%</div>`}</td>
    <td class="amount">${p.tokens==null||p.duplicate?'—':num(p.tokens)}</td>
    <td><button class="icon" data-manage="${i}" aria-label="Manage ${label}" title="Manage profile"><i data-i="more"></i></button></td>
    </tr>${p.error?`<tr class="issue"><td colspan="5">${esc(p.error)}</td></tr>`:''}`
}
function manage(i){
  const p=rows[i]
  modal('Remove profile?',`<p>Remove <b>${esc(name(p,i))}</b> from this total?</p><p>${p.id==='pc'?'Your Codex account will stay signed in. You can include this PC again at any time.':'This also signs out of this separate TokenTally connection. Your other profiles stay connected.'}</p>
    <div class="actions"><button id="cancel">Cancel</button><button id="confirm"><i data-i="trash"></i>Remove profile</button></div>`)
  $('#cancel').onclick=close
  $('#confirm').onclick=()=>{close();send('remove',p.id)}
}
function render(){
  const {total,days,counted,missing,stale}=totals(rows)
  const disabled=pending?'disabled':''
  const display=counted?num(total):'—'
  const pc=rows.some(p=>p.id==='pc')
  const failed=missing||stale||fault
  const state=pending?({add:'Connecting profile',remove:'Removing profile'}[pending.action]||'Refreshing profiles'):failed?'Check profiles':counted?'Up to date':'No profiles'
  $('#privacy').innerHTML=`<i data-i="${hidden?'hide':'eye'}"></i>${hidden?'Show details':'Hide details'}`
  $('#privacy').title=hidden?'Show profile details':'Hide profile details'
  main.innerHTML=`<div class="line pagehead"><h1>Token overview</h1>
    <div class="line actions">${failed?`<button id="locate" ${disabled}>Locate Codex</button>`:''}${!pc?`<button id="local" ${disabled}><i data-i="pc"></i>Include this PC</button>`:''}
    <button id="refresh" ${disabled}><i data-i="refresh"></i>Refresh</button>
    <button id="add" class="primary" ${disabled}><i data-i="plus"></i>Add profile</button></div></div>
    ${fault?`<p class="warning" role="alert">${esc(fault)}</p>`:''}
    <section class="overview">
      <div class="summary">
        <h2>Lifetime tokens <button class="icon" id="info" aria-label="About lifetime tokens"><i data-i="info"></i></button></h2>
        <div class="figure"><strong id="total" class="${display.length>14?'long':''}">${display}</strong>
        ${counted?'<button id="copy" class="icon" title="Copy combined total" aria-label="Copy combined total"><i data-i="copy"></i></button>':''}</div>
        <p class="scope">${counted} profile${counted===1?'':'s'} counted${missing?' · '+missing+' unavailable':''}${stale?' · '+stale+' saved':''}</p>
        <span role="status" class="sync ${pending?'working':failed?'stale':''}"><i data-i="${pending?'refresh':failed?'warning':'check'}"></i>${state}</span>
      </div>
      ${counted?chart(days,counted):`<div class="art">${$('#stack').innerHTML}</div>`}
    </section>
    <div class="line sub"><h2>Profiles</h2><span>Auto-refresh every 10 minutes</span></div>
    ${rows.length?`<table><thead><tr><th>Account</th><th>Last sync</th><th class="share">Share</th><th>Lifetime tokens</th><th aria-label="Manage"></th></tr></thead>
    <tbody>${rows.map((p,i)=>account(p,i,total)).join('')}</tbody></table>`:'<p class="empty">Select Add profile to sign in through Codex, or include the account on this PC.</p>'}
    <p class="foot">OpenAI reports lifetime tokens for Work and Codex. Ordinary Chat messages are counted separately.</p>`
  $('#add').onclick=()=>send('add')
  if($('#locate'))$('#locate').onclick=()=>send('locate')
  $('#refresh').onclick=()=>send('refresh')
  if($('#local'))$('#local').onclick=()=>send('local')
  $('#info').onclick=$('#help').onclick
  if($('#copy'))$('#copy').onclick=async()=>{
    try{await navigator.clipboard.writeText(String(total));notice('Lifetime total copied')}
    catch{window.getSelection().selectAllChildren($('#total'));notice('Press Ctrl+C to copy')}
  }
  document.querySelectorAll('[data-manage]').forEach(b=>{
    b.disabled=!!pending
    b.onclick=()=>manage(+b.dataset.manage)
  })
  const tip=$('#tip')
  document.querySelectorAll('.bar').forEach(bar=>{
    bar.onmouseenter=bar.onfocus=()=>{
      tip.textContent=bar.getAttribute('aria-label')
      tip.hidden=false
      const center=bar.offsetLeft+bar.offsetWidth/2
      tip.style.left=Math.max(0,Math.min(center-tip.offsetWidth/2,bar.parentElement.clientWidth-tip.offsetWidth))+'px'
    }
    bar.onmouseleave=bar.onblur=()=>tip.hidden=true
    bar.onkeydown=e=>{if(e.key==='Escape')tip.hidden=true}
  })
  drawIcons()
}
send('list')
setInterval(()=>{if(!pending&&!dialog.open&&rows.length)send('refresh')},600000)
