import {createElement, Copy, Download, ShieldCheck, ChevronLeft, ChevronRight} from 'lucide'
import {summary} from './stats.js'

const palettes = [
  ['Aurora','#100f26','#a289ff','#6ef1d6','#f7f6ff'],
  ['Sunset','#231020','#ff7198','#ffce70','#fff5ed'],
  ['Tide','#061f32','#439aff','#89f8fc','#edfaff'],
  ['Paper','#f4f0e6','#4734bf','#dc5036','#20172b']
]
const styles = ['Peaks','Orbit','Ripple','Stack','Bloom','Ribbon']
const periods = [['Lifetime',0],['7 days',7],['28 days',28],['Month',0,7],['Year',0,4],['All reported',0]]
let color=0, style=0, period=0, calendar=''
const fmt = n => n == null ? '—' : n.toLocaleString('en-US')
const date = value => new Date(value+'T00:00:00Z').toLocaleDateString('en-US',{month:'short',day:'numeric',year:'numeric',timeZone:'UTC'})
const calendarLabel=key=>key.length===4?key:new Date(key+'-01T00:00:00Z').toLocaleDateString('en-US',{month:'long',year:'numeric',timeZone:'UTC'})

function comparison(days,selected,counted,length,key){
  if(!length&&!key)return ''
  const prior=new Map()
  let label='prior '+length+' days'
  if(key){
    const [year,month]=key.split('-').map(Number)
    const previous=month?new Date(Date.UTC(year,month-2,1)).toISOString().slice(0,7):String(year-1)
    label=calendarLabel(previous)
    for(const d of days)if(d.date.startsWith(previous))prior.set(d.date.slice(key.length),d)
  }
  let current=0,before=0,pairs=0
  selected.forEach((d,i)=>{
    const other=key?prior.get(d.date.slice(key.length)):days[days.length-length*2+i]
    if(d.tokens==null||other?.tokens==null||d.profiles!==counted||other.profiles!==counted)return
    current+=d.tokens
    before+=other.tokens
    pairs++
  })
  if(!pairs)return ''
  const change=before?((current-before)*100/before).toLocaleString('en-US',{maximumFractionDigits:1,signDisplay:'exceptZero'})+'%':current?'+'+fmt(current)+' tokens':'No change'
  return change+' vs '+label+' · '+pairs+' matched day'+(pairs===1?'':'s')
}

// Fold long histories into at most 56 peaks so the print and thumbnail stay legible.
function peaks(ctx,days,max,[,bg,a,b]){
  const line=new Path2D()
  const size=Math.ceil(days.length/56)
  const width=866/Math.ceil(days.length/size)
  line.moveTo(-433,0)
  let previous=0
  for(let i=0;i<days.length;i+=size){
    const x=-433+(i/size+.5)*width
    const y=-280*Math.max(...days.slice(i,i+size).map(d=>d.tokens))/max
    line.bezierCurveTo(x-width*.5,previous,x-width*.42,y,x,y)
    previous=y
  }
  line.bezierCurveTo(433-width*.15,previous,433,-12,433,0)
  const ink=ctx.createLinearGradient(0,-205,0,160)
  ink.addColorStop(0,b)
  ink.addColorStop(1,a)
  ctx.strokeStyle=ink
  ctx.fillStyle=bg
  ctx.lineWidth=3
  for(let i=0;i<=32;i++){
    ctx.save()
    ctx.translate(80-i*5,44+i*5)
    ctx.scale(1,1-.8*(i/32)**2)
    ctx.fill(line)
    ctx.stroke(line)
    ctx.restore()
  }
}

function artwork(ctx, style, palette, data) {
  ctx.save()
  if(style===0){
    peaks(ctx,data.days,data.peak.tokens,palette)
    ctx.restore()
    return
  }
  const [,,a,b]=palette
  const ink=ctx.createLinearGradient(-200,-130,197,143)
  ink.addColorStop(0,a)
  ink.addColorStop(.55,b)
  ink.addColorStop(1,a)
  ctx.strokeStyle=ink
  ctx.lineWidth=2.7
  for(let i=0;i<78;i++){
    const t=i/77
    ctx.save()
    ctx.beginPath()
    if(style===1){
      const angle=t*Math.PI*2
      ctx.translate(Math.cos(angle)*307,Math.sin(angle)*110)
      ctx.rotate(.53*Math.cos(angle)+.36*Math.sin(2*angle))
      ctx.ellipse(0,0,188,101+26*Math.cos(angle),0,0,Math.PI*2)
    }else if(style===2){
      ctx.moveTo(-620, -140+t*280)
      ctx.bezierCurveTo(-190,450-t*570,31,-570+t*625,284,-28+t*130)
      ctx.bezierCurveTo(476,330-t*308,549,-300,677,-90+t*330)
    }else if(style===3){
      ctx.translate(0,268*t-134)
      ctx.scale(1,.41)
      ctx.rotate((t-.5)*1.54)
      ctx.roundRect(-325,-325,650,650,98)
    }else if(style===4){
      ctx.scale(1,.48)
      ctx.rotate(t*Math.PI*2)
      ctx.ellipse(190,0,297,86+62*Math.sin(t*Math.PI*10),.35,0,Math.PI*2)
    }else{
      const y=250*(t-.5)
      ctx.moveTo(-560,y-44)
      ctx.bezierCurveTo(-220,360-y,-380,-450+y,0,-y)
      ctx.bezierCurveTo(380,450-y,220,-360+y,560,44+y)
    }
    ctx.stroke()
    ctx.restore()
  }
  ctx.restore()
}

function paint(canvas,data,palette,style) {
  const {total,peak,active,streak,range,coverage,scope,heading}=data
  const [,bg,a,b,fg]=palettes[palette]
  const ctx=canvas.getContext('2d')
  ctx.fillStyle=bg
  ctx.fillRect(0,0,1080,1350)
  const type=(text,x,y,size,weight=600,width=936,align='left',color=fg)=>{
    ctx.fillStyle=color
    ctx.font=weight+' '+size+'px DM, sans-serif'
    ctx.textAlign=align
    ctx.letterSpacing=(-size*.032)+'px'
    const measured=ctx.measureText(text).width
    if(measured>width){
      size=Math.floor(size*width/measured)
      ctx.font=weight+' '+size+'px DM, sans-serif'
      ctx.letterSpacing=(-size*.032)+'px'
    }
    ctx.fillText(text,x,y,width)
  }
  const muted=fg+'bd'
  ctx.save()
  ctx.translate(72,47)
  ctx.scale(1.3,1.3)
  ctx.fillStyle=a
  ctx.fill(new Path2D('m2 26 16 8a5 5 0 0 0 4 0l16-8v5l-16 8a5 5 0 0 1-4 0L2 31Z'))
  ctx.fillStyle=fg
  ctx.fill(new Path2D('m2 17 16 8a5 5 0 0 0 4 0l16-8v5l-16 8a5 5 0 0 1-4 0L2 22Z'))
  ctx.fillStyle=b
  ctx.fill(new Path2D('M3 11q-2-1 0-2l15-8a5 5 0 0 1 4 0l15 8q2 1 0 2l-15 8a5 5 0 0 1-4 0Z'))
  ctx.restore()
  type('TokenTally',143,94,45,760)
  type(data.title,1008,94,40,560,470,'right',muted)
  type(heading,72,222,46,530)
  if(data.change)type(data.change,1008,220,32,600,555,'right',palette===3?a:b)
  type(fmt(total),64,376,155,740,950)
  type(scope,72,450,38,490,936,'left',muted)
  ctx.save()
  ctx.translate(540,729)
  ctx.scale(1,style===3 ? .75 : .89)
  artwork(ctx,style,palettes[palette],data)
  ctx.restore()
  type(range||'No daily history available',72,1033,37,540,550)
  type(coverage,1008,1033,32,510,370,'right',muted)
  ctx.fillStyle=fg+'45'
  ctx.fillRect(72,1069,936,2)
  const stats=[[peak?'Peak · '+date(peak.date):'Peak daily tokens',peak?.tokens],['Active days',active],['Best streak',streak]]
  stats.forEach(([label,n],i)=>{
    const x=[72,506,773][i]
    type(fmt(n)+(i===2&&n!=null?(n===1?' day':' days'):''),x,1155,60,700,i?235:390)
    type(label,x,1206,35,490,i?230:395,'left',muted)
  })
  type('github.com/profek67/TokenTally',72,1300,30,510,936,'left',muted)
}

export function wrapped({total,counted,days=[],save}) {
  const view=document.createElement('section')
  view.className='wrapped'
  view.innerHTML=`<canvas width="1080" height="1350" role="img"></canvas>
    <div class="wr-tools">
      <h2>Customize your card</h2>
      <fieldset><legend>Recap period</legend><div class="wr-period segments"></div>
        <div class="wr-calendar" hidden><button aria-label="Previous period"></button><b aria-live="polite"></b><button aria-label="Next period"></button></div>
        <small class="wr-compare" hidden></small>
      </fieldset>
      <fieldset><legend>Color palette</legend><div class="wr-colors"></div></fieldset>
      <fieldset><legend>Artwork</legend><div class="wr-art"></div></fieldset>
      <p class="wr-note">Your card and summary hide names, emails and workspaces.</p>
      <div class="wr-actions"><button class="primary wr-save">Save PNG</button><button class="wr-copy">Copy summary</button></div>
      <p class="wr-status" role="status">1080 × 1350 px</p>
      <textarea hidden readonly rows="5" aria-label="Usage summary"></textarea>
    </div>`
  const find=s=>view.querySelector(s)
  const canvas=find('canvas')
  const icon=source=>{
    const svg=createElement(source)
    svg.setAttribute('aria-hidden','true')
    return svg
  }
  const button=find('.wr-save')
  button.prepend(icon(Download))
  find('.wr-note').prepend(icon(ShieldCheck))
  const copy=find('.wr-copy'), status=find('.wr-status'), fallback=find('textarea')
  copy.prepend(icon(Copy))
  copy.onclick=async()=>{
    const text=canvas.getAttribute('aria-label')
    try{
      await navigator.clipboard.writeText(text)
      fallback.hidden=true
      status.textContent='Summary copied'
    }catch{
      fallback.value=text
      fallback.hidden=false
      fallback.focus()
      fallback.select()
      status.textContent='Press Ctrl+C to copy the selected summary.'
    }
  }
  const chooser=find('.wr-calendar'), info=find('.wr-compare')
  const [back,next]=chooser.querySelectorAll('button')
  back.append(icon(ChevronLeft))
  next.append(icon(ChevronRight))
  if(!days.length||days.length<periods[period][1])period=0
  const render=()=>{
    const [label,length,size]=periods[period]
    const keys=size?[...new Set(days.filter(d=>d.tokens!=null).map(d=>d.date.slice(0,size)))]:[]
    if(!keys.includes(calendar))calendar=keys.at(-1)||''
    chooser.hidden=!calendar
    if(calendar){
      const index=keys.indexOf(calendar)
      chooser.querySelector('b').textContent=calendarLabel(calendar)
      back.disabled=index===0
      next.disabled=index===keys.length-1
      back.onclick=()=>{calendar=keys[index-1];render()}
      next.onclick=()=>{calendar=keys[index+1];render()}
    }
    const selected=calendar?days.filter(d=>d.date.startsWith(calendar)):days.slice(-length)
    const {sum,reported,peak,active,streak}=summary(selected)
    const change=comparison(days,selected,counted,length,calendar)
    info.hidden=!calendar&&!length
    info.textContent=change||'No matching days with complete records in the previous period.'
    const range=reported?date(selected[0].date)+(selected.length>1?' – '+date(selected.at(-1).date):''):''
    const [year,month]=calendar.split('-').map(Number)
    const expected=calendar?(month?new Date(Date.UTC(year,month,0)).getUTCDate():(Date.UTC(year+1,0,1)-Date.UTC(year,0,1))/86400000):selected.length
    const partial=reported<expected||selected.some(d=>d.profiles<counted)
    const scope=counted?'Work and Codex across '+fmt(counted)+' profile'+(counted===1?'':'s'):'No profiles counted'
    const heading=period?'Reported tokens':'Lifetime tokens'
    const value=counted?(period?sum:total):null
    const coverage=reported?fmt(reported)+' reported day'+(reported===1?'':'s')+(partial?' · Partial':''):''
    const title=period?'Wrapped · '+(calendar?calendarLabel(calendar):label):'Wrapped'
    const data={days:selected,total:value,peak,active:reported?active:null,streak:reported?streak:null,range,scope,heading,coverage,title,change}
    const art=!peak?.tokens&&style===0?1:style
    const text=['TokenTally '+title,counted?fmt(value)+' '+heading.toLowerCase()+' · '+scope+'.':scope+'.',
      range,coverage,change,peak?'Peak · '+date(peak.date)+' · '+fmt(peak.tokens)+' tokens':'',
      reported?'Active days · '+fmt(active):'',reported?'Best streak · '+fmt(streak)+' day'+(streak===1?'':'s'):''
    ].filter(Boolean).join('\n')
    canvas.setAttribute('aria-label',text)
    paint(canvas,data,color,art)
    fallback.hidden=true
    status.textContent=counted?'1080 × 1350 px':'Connect a profile to share your usage.'
    view.querySelectorAll('.wr-period button').forEach((b,i)=>b.setAttribute('aria-pressed',i===period))
    view.querySelectorAll('.wr-colors button').forEach((b,i)=>b.setAttribute('aria-pressed',i===color))
    view.querySelectorAll('.wr-art button').forEach((b,i)=>{
      b.disabled=!i&&!peak?.tokens
      b.setAttribute('aria-pressed',i===art)
      const ctx=b.firstElementChild.getContext('2d')
      const [,bg]=palettes[color]
      ctx.fillStyle=bg
      ctx.fillRect(0,0,240,136)
      ctx.save()
      ctx.translate(120,68)
      ctx.scale(.19,.18)
      if(!b.disabled)artwork(ctx,i,palettes[color],data)
      ctx.restore()
    })
  }
  periods.forEach(([label,length],i)=>{
    const option=document.createElement('button')
    option.textContent=label
    option.disabled=days.length<length||i!==0&&!days.length
    if(option.disabled)option.title=length?'Requires '+length+' days of history':'No daily history available'
    option.onclick=()=>{period=i;render()}
    find('.wr-period').append(option)
  })
  palettes.forEach(([name,,a,b],i)=>{
    const option=document.createElement('button')
    option.textContent=name
    const dot=document.createElement('span')
    dot.style.background=`linear-gradient(128deg,${a} 18%,${b} 80%)`
    option.prepend(dot)
    option.onclick=()=>{color=i;render()}
    find('.wr-colors').append(option)
  })
  styles.forEach((label,i)=>{
    const option=document.createElement('button')
    option.innerHTML=`<canvas width="240" height="136" aria-hidden="true"></canvas>${label}`
    if(!i)option.title='Artwork shaped by your daily token usage'
    option.onclick=()=>{style=i;render()}
    find('.wr-art').append(option)
  })
  const fonts=document.fonts.load('700 60px DM').catch(()=>{})
  copy.disabled=button.disabled=true
  fonts.then(()=>{render();copy.disabled=button.disabled=!counted})
  button.onclick=async()=>{
    button.disabled=true
    fallback.hidden=true
    status.textContent='1080 × 1350 px'
    try {
      await fonts
      await save(canvas.toDataURL('image/png').split(',')[1])
    }catch{
      status.textContent='Couldn’t save the image. Choose another location and retry.'
    }finally{button.disabled=false}
  }
  return view
}
