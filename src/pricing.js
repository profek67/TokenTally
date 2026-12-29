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
export function modelReport(rows,start,end){
  const groups=new Map()
  let total=0,dollars=0,credits=0,priced=0,credited=0
  for(const {date,model,input,cached,output,longContext} of rows){
    if(date<start||date>end||![input,cached,output].every(n=>Number.isSafeInteger(n)&&n>=0)||cached>input)continue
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
