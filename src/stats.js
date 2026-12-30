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
