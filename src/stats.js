export function totals(rows){
  const profiles=rows.filter(p=>!p.duplicate)
  const counted=profiles.filter(p=>p.tokens!=null)
  const total=counted.reduce((sum,p)=>sum+BigInt(p.tokens),0n)
  // Only plot days reported for every counted profile. Missing days aren't zero.
  const series=counted.map(p=>new Map((p.days||[]).filter(d=>/^\d{4}-\d\d-\d\d$/.test(d.startDate)&&Number.isSafeInteger(d.tokens)&&d.tokens>=0).map(d=>[d.startDate,d.tokens])))
  const days=series.length?[...series[0].keys()].filter(key=>series.every(s=>s.has(key))).sort().slice(-28)
    .map(date=>({date,tokens:series.reduce((n,s)=>n+s.get(date),0)})):[]
  return {total,days,counted:counted.length,missing:profiles.length-counted.length,stale:counted.filter(p=>p.error).length}
}
