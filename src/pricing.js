import {profileDays} from './stats.js'

// OpenAI Standard rates checked 2026-12-30. Each triple is uncached input, cached input, output per million.
// https://developers.openai.com/api/docs/pricing.md
// https://help.openai.com/en/articles/12642688-chatgpt-rate-card-for-plus-pro-and-business
const astra=[[8,.4,40],[16,.8,60],[200,10,1000]]
const sol=[[2,.1,10],[4,.2,15],[50,2.5,250]]
const rates={
  'gpt-6.3-astra':astra,'gpt-6.2-astra':astra,
  'gpt-6.2-sol':sol,'gpt-6.1-sol':sol,
  'gpt-6.1-terra':[[1,.05,5],[2,.1,7.5],[25,1.25,125]],
  'gpt-6-astra':[[10,1,50],[20,2,75],[250,25,1250]],
  'gpt-6-sol':[[2,.2,10],[4,.4,15],[50,5,250]],
  'gpt-6-luna':[[.1,.01,.5],[.2,.02,.75],[2.5,.25,12.5]],
  'gpt-5.6-sol':[[5,.5,30],[10,1,45],[125,12.5,750]],
  'gpt-5.6-terra':[[2,.2,12],[4,.4,18],[50,5,300]],
  'gpt-5.6-luna':[[.2,.02,1.2],[.4,.04,1.8],[5,.5,30]],
  'gpt-5.5':[[5,.5,30],[10,1,45]],
  'gpt-5.4':[[2.5,.25,15],[5,.5,22.5]],
  'gpt-5.4-mini':[[.75,.075,4.5]],
  'gpt-5.4-nano':[[.2,.02,1.25]],
  'gpt-5.2':[[1.75,.175,14],null,[43.75,4.375,350]],
  'gpt-5.3-codex':[null,null,[43.75,4.375,350]]
}
function valid({input,cached,output}){
  return [input,cached,output].every(n=>Number.isSafeInteger(n)&&n>=0)&&cached<=input
}

export function costReport(rows,profiles,days){
  const dates=new Set(days.map(d=>d.date))
  const accounts=new Map()
  for(const p of profiles){
    if(p.duplicate||p.tokens==null)continue
    const readings=new Map()
    for(const [date,tokens] of profileDays(p)){
      if(dates.has(date))readings.set(date,{tokens,local:0,rows:[]})
    }
    accounts.set(p.id,{p,readings})
  }
  const unmatched=[],recorded=[],daily=[]
  for(const row of rows){
    const account=accounts.get(row.profile)
    if(!account||!dates.has(row.date)||!valid(row))continue
    recorded.push(row)
    if(!account.readings.has(row.date))account.readings.set(row.date,{tokens:null,local:0,rows:[]})
    const d=account.readings.get(row.date)
    d.local+=row.input+row.output
    d.rows.push(row)
  }
  const matched=[],byProfile=[]
  let reported=0,conflicts=0,gapCost=0,unestimated=0,periodTokens=0,excess=0,shortfall=0,localOnly=0
  for(const {p,readings} of accounts.values()){
    let sum=null,priced=0,dollars=0,estimate=0,unsampled=0,sampleCost=0,sampleTokens=0
    let localTokens=0,localPriced=0,localCost=0
    for(const [date,d] of readings){
      const local=modelReport(d.rows)
      localTokens+=local.total
      localPriced+=local.priced
      localCost+=local.dollars
      const delta=d.tokens==null?null:d.local-d.tokens
      daily.push({p,date,reported:d.tokens,local,delta})
      if(delta==null){
        localOnly+=d.local
        unmatched.push(...d.rows)
        continue
      }
      sum+=d.tokens
      const conflict=delta>0
      if(conflict){
        excess+=delta
        conflicts+=d.tokens
        unmatched.push(...d.rows)
      }else{
        shortfall-=delta
        matched.push(...d.rows)
        priced+=local.priced
        dollars+=local.dollars
      }
      if(!d.tokens)continue
      // A conflicting day can inform a rate, never an extra token count.
      const gap=conflict?d.tokens:d.tokens-local.priced
      if(!local.priced){unsampled+=gap;continue}
      estimate+=gap*local.dollars/local.priced
      sampleTokens+=local.priced
      sampleCost+=local.dollars
    }
    if(sampleTokens){
      estimate+=unsampled*sampleCost/sampleTokens
      periodTokens+=unsampled
      gapCost+=estimate
    }else{
      unestimated+=unsampled
    }
    byProfile.push({p,reported:sum,priced,missing:sum-priced,dollars,localTokens,localPriced,localCost,
      projected:sampleTokens?dollars+estimate:null})
    reported+=sum
  }
  const report=modelReport(matched)
  return {...report,byProfile,reported,missing:reported-report.priced,conflicts,unmatched:modelReport(unmatched),
    daily:daily.sort((a,b)=>b.date.localeCompare(a.date)),recorded:modelReport(recorded),excess,shortfall,localOnly,
    gapCost,periodTokens,unestimated,projected:reported>unestimated?report.dollars+gapCost:null}
}

export function modelReport(rows,start,end){
  const groups=new Map()
  let total=0,dollars=0,credits=0,priced=0,credited=0
  for(const row of rows){
    const {date,model,input,cached,output,longContext}=row
    if(date<start||date>end||!valid(row))continue
    const key=model.replace(/-\d{4}-\d{2}-\d{2}$/,'')
    const [base,long,credit]=Object.hasOwn(rates,key)?rates[key]:[]
    const api=longContext&&long?long:base
    const id=model+(longContext&&long?' · Long':'')
    const item=groups.get(id)??{id,input:0,cached:0,output:0,total:0,api,credit,cost:0,credits:0}
    const tokens=input+output
    const price=r=>((input-cached)*r[0]+cached*r[1]+output*r[2])/1e6
    if(api){item.cost+=price(api);dollars+=price(api);priced+=tokens}
    if(credit){item.credits+=price(credit);credits+=price(credit);credited+=tokens}
    total+=tokens
    item.total+=tokens
    item.input+=input-cached
    item.cached+=cached
    item.output+=output
    groups.set(id,item)
  }
  return {items:[...groups.values()].sort((a,b)=>b.total-a.total),total,dollars,credits,priced,credited}
}
