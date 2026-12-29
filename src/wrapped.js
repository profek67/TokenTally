import {createElement, Copy, Download, ShieldCheck, Check} from 'lucide'

const palettes = [
  ['Aurora','#100f26','#a289ff','#6ef1d6','#f7f6ff'],
  ['Sunset','#231020','#ff7198','#ffce70','#fff5ed'],
  ['Tide','#061f32','#439aff','#89f8fc','#edfaff'],
  ['Paper','#f4f0e6','#4734bf','#dc5036','#20172b']
]
const styles = ['Orbit','Ripple','Stack']
let color=0, style=0
const fmt = n => n == null ? '—' : n.toLocaleString('en-US')

function artwork(ctx, style, a, b) {
  ctx.save()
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
    if(style===0){
      const angle=t*Math.PI*2
      ctx.translate(Math.cos(angle)*307,Math.sin(angle)*110)
      ctx.rotate(.53*Math.cos(angle)+.36*Math.sin(2*angle))
      ctx.ellipse(0,0,188,101+26*Math.cos(angle),0,0,Math.PI*2)
    }else if(style===1){
      ctx.moveTo(-620, -140+t*280)
      ctx.bezierCurveTo(-190,450-t*570,31,-570+t*625,284,-28+t*130)
      ctx.bezierCurveTo(476,330-t*308,549,-300,677,-90+t*330)
    }else{
      ctx.translate(0,268*t-134)
      ctx.scale(1,.41)
      ctx.rotate((t-.5)*1.54)
      ctx.roundRect(-325,-325,650,650,98)
    }
    ctx.stroke()
    ctx.restore()
  }
  ctx.restore()
}

function paint(canvas,data,palette,style) {
  const {total,peak,active,streak,counted,range}=data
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
  type('Wrapped',1008,94,40,560,330,'right',muted)
  type('Lifetime tokens',72,222,46,530)
  type(counted?fmt(total):'—',64,376,155,740,950)
  type('Work and Codex across '+fmt(counted)+' profile'+(counted===1?'':'s'),72,450,38,490,936,'left',muted)
  ctx.save()
  ctx.translate(540,729)
  ctx.scale(1,style===2 ? .75 : .89)
  artwork(ctx,style,a,b)
  ctx.restore()
  type(range||'No daily history available',72,1033,37,540,936)
  ctx.fillStyle=fg+'45'
  ctx.fillRect(72,1069,936,2)
  const stats=[['Peak daily tokens',peak],['Active days',active],['Best streak',streak]]
  stats.forEach(([label,n],i)=>{
    const x=[72,506,773][i]
    type(fmt(n)+(i===2&&n!=null?(n===1?' day':' days'):''),x,1155,60,700,i?235:390)
    type(label,x,1206,35,490,330,'left',muted)
  })
  type('github.com/profek67/TokenTally',72,1300,30,510,936,'left',muted)
}

export function wrapped({total,peak,active,streak,counted,range,save}) {
  const view=document.createElement('section')
  view.className='wrapped'
  view.innerHTML=`<canvas width="1080" height="1350" role="img"></canvas>
    <div class="wr-tools">
      <h2>Customize your card</h2>
      <fieldset><legend>Color palette</legend><div class="wr-colors"></div></fieldset>
      <fieldset><legend>Artwork</legend><div class="wr-art"></div></fieldset>
      <p class="wr-note">The card and summary omit names, emails and workspace details.</p>
      <div class="wr-actions"><button class="primary wr-save">Save PNG</button><button class="wr-copy">Copy summary</button></div>
      <p class="wr-status" role="status">1080 × 1350 px</p>
      <textarea hidden readonly rows="5" aria-label="Usage summary"></textarea>
    </div>`
  const find=s=>view.querySelector(s)
  const canvas=find('canvas')
  const summary=[
    'TokenTally Wrapped',
    counted?`${fmt(total)} lifetime Work and Codex tokens across ${fmt(counted)} profile${counted===1?'':'s'}.`:'No profiles counted.',
    active==null?'':range,
    peak==null?'':`Peak daily tokens · ${fmt(peak)}`,
    active==null?'':`Active days · ${fmt(active)}`,
    streak==null?'':`Best streak · ${fmt(streak)} day${streak===1?'':'s'}`
  ].filter(Boolean).join('\n')
  canvas.setAttribute('aria-label',summary)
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
  copy.disabled=!counted
  copy.onclick=async()=>{
    try{
      await navigator.clipboard.writeText(summary)
      fallback.hidden=true
      status.textContent='Summary copied'
    }catch{
      fallback.value=summary
      fallback.hidden=false
      fallback.focus()
      fallback.select()
      status.textContent='Press Ctrl+C to copy the selected summary.'
    }
  }
  const render=()=>{
    paint(canvas,{total,peak,active,streak,counted,range},color,style)
    view.querySelectorAll('.wr-colors button').forEach((b,i)=>b.setAttribute('aria-pressed',i===color))
    view.querySelectorAll('.wr-art button').forEach((b,i)=>{
      b.setAttribute('aria-pressed',i===style)
      const ctx=b.firstElementChild.getContext('2d')
      const [,bg,a,c]=palettes[color]
      ctx.fillStyle=bg
      ctx.fillRect(0,0,240,136)
      ctx.save()
      ctx.translate(120,68)
      ctx.scale(.19,.18)
      artwork(ctx,i,a,c)
      ctx.restore()
    })
  }
  palettes.forEach(([name,,a,b],i)=>{
    const option=document.createElement('button')
    option.textContent=name
    const dot=document.createElement('span')
    dot.style.background=`linear-gradient(128deg,${a} 18%,${b} 80%)`
    option.prepend(dot)
    option.append(icon(Check))
    option.onclick=()=>{color=i;render()}
    find('.wr-colors').append(option)
  })
  styles.forEach((label,i)=>{
    const option=document.createElement('button')
    option.innerHTML=`<canvas width="240" height="136" aria-hidden="true"></canvas>${label}`
    option.onclick=()=>{style=i;render()}
    find('.wr-art').append(option)
  })
  const fonts=document.fonts.load('700 60px DM').catch(()=>{})
  fonts.then(render)
  button.disabled=!counted
  if(!counted)status.textContent='Connect a profile to share your usage.'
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
