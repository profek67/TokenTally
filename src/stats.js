export function totals(rows){
  const profiles=rows.filter(p=>!p.duplicate)
  const counted=profiles.filter(p=>p.tokens!=null)
  const total=counted.reduce((sum,p)=>sum+BigInt(p.tokens),0n)
  const byDate=new Map()
  for(const p of counted){
    const seen=new Set()
    for(const {startDate:date,tokens} of p.days||[]){
      if(!/^\d{4}-\d\d-\d\d$/.test(date)||!Number.isFinite(Date.parse(date))||seen.has(date)||!Number.isSafeInteger(tokens)||tokens<0)continue
      seen.add(date)
      const d=byDate.get(date)||{date,tokens:0,profiles:0}
      d.tokens+=tokens
      d.profiles++
      byDate.set(date,d)
    }
  }
  const last=[...byDate.keys()].sort().at(-1)
  const days=last?Array.from({length:28},(_,i)=>{
    const date=new Date(Date.parse(last)-(27-i)*86400000).toISOString().slice(0,10)
    return byDate.get(date)||{date,tokens:null,profiles:0}
  }):[]
  return {total,days,counted:counted.length,missing:profiles.length-counted.length,stale:counted.filter(p=>p.error).length}
}
