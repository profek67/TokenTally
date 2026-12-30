export function profileDays(p){
  const days=new Map()
  for(const {startDate:date,tokens} of p.days||[]){
    if(!/^\d{4}-\d\d-\d\d$/.test(date)||!Number.isFinite(Date.parse(date))||days.has(date)||!Number.isSafeInteger(tokens)||tokens<0)continue
    days.set(date,tokens)
  }
  return days
}

export function totals(rows,range=28){
  const profiles=rows.filter(p=>!p.duplicate)
  const counted=profiles.filter(p=>p.tokens!=null)
  const total=counted.reduce((sum,p)=>sum+BigInt(p.tokens),0n)
  const byDate=new Map()
  for(const p of counted){
    for(const [date,tokens] of profileDays(p)){
      const d=byDate.get(date)||{date,tokens:0,profiles:0}
      d.tokens+=tokens
      d.profiles++
      byDate.set(date,d)
    }
  }
  const dates=[...byDate.keys()].sort()
  const last=dates.at(-1)
  const length=range || (last?(Date.parse(last)-Date.parse(dates[0]))/86400000+1:0)
  const days=last?Array.from({length},(_,i)=>{
    const date=new Date(Date.parse(last)-(length-1-i)*86400000).toISOString().slice(0,10)
    return byDate.get(date)||{date,tokens:null,profiles:0}
  }):[]
  return {total,days,counted:counted.length,missing:profiles.length-counted.length,stale:counted.filter(p=>p.error).length}
}


export function trend(rows,range){
  if(!range)return null
  const {days,counted,missing}=totals(rows,range*2)
  if(missing||!days.length)return null
  let previous=0,current=0,pairs=0
  for(let i=0;i<range;i++){
    const before=days[i],after=days[i+range]
    if(before.profiles!==counted||after.profiles!==counted)continue
    previous+=before.tokens
    current+=after.tokens
    pairs++
  }
  return previous?{percent:Number(((current-previous)*100/previous).toFixed(1)),days:pairs}:null
}

// Pair the same weekdays for the same profiles. A missing report is never a zero.
export function weekComparison(rows,last){
  if(!last)return null
  const end=Date.parse(last)
  const monday=end-((new Date(end).getUTCDay()+6)%7)*86400000
  const profiles=rows.filter(p=>!p.duplicate&&p.tokens!=null).map(profileDays)
  const iso=ms=>new Date(ms).toISOString().slice(0,10)
  const start=iso(monday),previousStart=iso(monday-7*86400000)
  let current=0,previous=0,pairs=0,possible=0
  for(let ms=monday;ms<=end;ms+=86400000){
    const now=iso(ms),then=iso(ms-7*86400000)
    for(const days of profiles){
      possible++
      if(!days.has(now)||!days.has(then))continue
      current+=days.get(now)
      previous+=days.get(then)
      pairs++
    }
  }
  return {start,previousStart,end:last,previousEnd:iso(end-7*86400000),current,previous,pairs,possible,
    percent:previous?Math.round((current-previous)*1000/previous)/10:null}
}

export function quotas(p,now=Date.now()){
  return !p.error&&p.updated>=now-900000&&p.limits||[]
}

export function activity(profiles,buckets,sessions,now=Date.now()){
  const day=new Date(now).toISOString().slice(0,10)
  const counted=profiles.filter(p=>!p.duplicate&&p.tokens!=null)
  const ids=new Set(counted.map(p=>p.id))
  const today=buckets?.reduce((n,b)=>b.date===day&&ids.has(b.profile)?n+b.input+b.output:n,0)
  const latest=sessions.filter(s=>ids.has(s.profile)).sort((a,b)=>b.lastActive-a.lastActive)[0]
  const windows=counted.flatMap(p=>quotas(p,now)).filter(w=>w.resetsAt*1000>now)
  const limit=windows.sort((a,b)=>b.usedPercent-a.usedPercent||a.resetsAt-b.resetsAt)[0]
  return {today,latest,limit}
}

export function summary(days){
  let sum=0,active=0,peak=null,run=0,streak=0,reported=0
  for(const d of days){
    if(d.tokens!=null){
      sum+=d.tokens
      reported++
      if(!peak||d.tokens>peak.tokens)peak=d
    }
    if(d.tokens>0){active++;run++}else run=0
    streak=Math.max(streak,run)
  }
  return {sum,active,peak,streak,reported,avg:reported?Math.round(sum/reported):null}
}
export function groupDays(days,unit,count){
  if(unit==='Day')return days
  const groups=new Map()
  for(const d of days){
    const date=new Date(d.date)
    date.setUTCDate(unit==='Week'?date.getUTCDate()-(date.getUTCDay()+6)%7:1)
    const key=date.toISOString().slice(0,10)
    const g=groups.get(key)||{date:d.date,end:d.date,tokens:null,profiles:count,missing:false}
    g.end=d.date
    if(d.tokens!=null)g.tokens+=d.tokens
    if(d.profiles<count)g.missing=true
    groups.set(key,g)
  }
  return [...groups.values()]
}
export function csv(days,count){
  return ['Date,Reported tokens,Reporting profiles,Counted profiles',...days.map(d=>[d.date,d.tokens??'',d.profiles,count].join(','))].join('\r\n')
}
