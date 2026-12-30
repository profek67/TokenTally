import {costReport,modelReport} from '../src/pricing.js'
import {test} from 'node:test'
import assert from 'node:assert/strict'
import {totals,summary,groupDays,csv,trend,activity,weekComparison} from '../src/stats.js'
test('no profiles vs actual zero',()=>{
  assert.equal(totals([]).counted,0)
  assert.equal(totals([{tokens:'0'}]).counted,1)
})
test('large totals, duplicates, missing profiles and cached counts',()=>{
  const result=totals([{tokens:'9007199254740993'}, {tokens:'33',duplicate:true},{tokens:null,error:'No data'},{tokens:'20',error:'Offline'}])
  assert.deepEqual(result,{total:9007199254741013n,days:[],missing:1,counted:2,stale:1})
})
test('chart combines all reported days, independent of lifetime total',()=>{
  const d=(day,tokens)=>({startDate:'2026-11-'+day,tokens})
  const result=totals([{tokens:'8100',days:[d(20,3),d(21,6)]},{tokens:'900',days:[d(22,1),d(21,7)]}])
  assert.equal(result.days.length,28)
  assert.equal(result.days.at(-4).tokens,null)
  assert.deepEqual(result.days.slice(-3).map(d=>[d.tokens,d.profiles]),[[3,1],[13,2],[1,1]])
  assert.equal(result.total,9000n)
})


test('trend pairs fully covered days ending at the last report',()=>{
  const row=values=>({tokens:'1000',days:values.map((tokens,i)=>({startDate:'2026-11-'+(20+i),tokens}))})
  const rows=[row([1,50,2,null,2,3,0,15]),row([2,60,1,null,3,null,0,15])]
  assert.deepEqual(trend([...rows,{duplicate:true,tokens:'9'}],4),{percent:-16.7,days:2})
  assert.deepEqual(trend([row([3,4])],1),{percent:33.3,days:1})
  assert.equal(trend(rows,0),null)
  assert.equal(trend([...rows,{tokens:null}],4),null)
  assert.equal(trend([row([0,4])],1),null)
  assert.equal(trend([row([1])],1),null)
  assert.equal(trend([],7),null)
})

test('weekly, monthly, gaps, streaks, and reported-only averages',()=>{
  const days=totals([{tokens:'1000',days:[['2026-11-29',4],['2026-11-30',6],['2026-12-02',0]].map(([startDate,tokens])=>({startDate,tokens}))}],0).days
  assert.equal(days.length,4)
  assert.deepEqual(groupDays(days,'Week',1).map(d=>d.tokens),[4,6])
  assert.deepEqual(groupDays(days,'Month',1).map(d=>d.tokens),[10,0])
  const s=summary(days)
  assert.equal(s.streak,2)
  assert.equal(s.avg,3)
  assert.equal(s.active,2)
  assert.equal(s.peak.tokens,6)
  assert.match(csv(days,1),/2026-12-01,,0,1/)
})


test('OpenAI Standard rates split cached input, long requests and unsupported models',()=>{
  const row={date:'2026-12-01',model:'gpt-6.3-astra',input:200000,cached:100000,output:10000}
  const result=modelReport([row,{...row,longContext:true,input:300000},{...row,model:'no-price'},{...row,date:'2026-11-30'},{...row,cached:200001}],'2026-12-01','2026-12-02')
  assert.equal(result.total,730000)
  assert.equal(result.priced,520000)
  assert.ok(Math.abs(result.dollars-5.12)<1e-8)
  assert.equal(result.credits,82)
  assert.equal(result.items.length,3)
})

test('pricing matches profile, workspace and reported dates without filling gaps',()=>{
  const day=(n,tokens)=>({startDate:'2026-12-0'+n,tokens})
  const account=(id,...days)=>({id,tokens:'99999999',days})
  const a=account('pc',day(1,50),day(1,999),day(3,800000))
  const b={...account('work',day(1,600000),day(3,200000)),error:'Offline'}
  const profiles=[a,b,{...a,id:'copy',duplicate:true},{id:'offline',tokens:null},account('empty')]
  const event=(profile,n,input,model='gpt-6.3-astra')=>({profile,date:day(n).startDate,input,cached:0,output:0,model})
  const rows=[event('pc',1,100),event('work',1,500000),event('pc',2,100000),event('pc',3,700000),
    event('pc',3,10000,'unknown'),event('copy',3,1000),event('offline',3,12),event('removed',3,12),event('pc',4,999)]
  const {days}=totals(profiles,0)
  const r=costReport(rows,profiles,days)
  assert.equal(r.reported,summary(days).sum)
  assert.equal(r.priced,1200000)
  assert.equal(r.missing,400050)
  assert.equal(r.conflicts,50)
  assert.equal(r.unmatched.priced,100100)
  assert.equal(r.excess,50)
  assert.equal(r.localOnly,100000)
  assert.equal(r.shortfall,390000)
  assert.equal(r.daily.filter(d=>d.delta==null).length,1)
  assert.equal(r.recorded.priced,1300100)
  assert.equal(r.recorded.total,r.total+r.unmatched.total)
  assert.equal(r.dollars,9.6)
  assert.deepEqual(r.byProfile.map(p=>[p.reported,p.priced,p.missing]),[[800050,700000,100050],[800000,500000,300000],[null,0,0]])
  assert.equal(costReport(rows,[b],days).dollars,4)
  assert.equal(costReport(rows,profiles,days.slice(-1)).dollars,5.6)
  assert.equal(costReport([],profiles,days).missing,r.reported)
  assert.equal(costReport(rows,profiles,[]).priced,0)
})

test('projections use daily rates, then the same profile weighted average, without pricing excess tokens',()=>{
  const days=[1,2,3].map(n=>({date:'2026-12-0'+n}))
  const profile=id=>({id,tokens:'3000000',days:days.map(d=>({startDate:d.date,tokens:1000000}))})
  const rows=[
    {profile:'pc',date:days[0].date,model:'gpt-6.3-astra',input:500000,cached:0,output:0},
    {profile:'pc',date:days[1].date,model:'gpt-6.2-sol',input:1500000,cached:0,output:0},
    {profile:'other',date:days[2].date,model:'unknown',input:100000,cached:0,output:0}
  ]
  const r=costReport(rows,[profile('pc'),profile('other')],days)
  assert.equal(r.dollars,4)
  assert.equal(r.gapCost,4+2+3.5)
  assert.equal(r.periodTokens,1000000)
  assert.equal(r.projected,13.5)
  assert.equal(r.unestimated,3000000)
  assert.equal(r.byProfile[1].projected,null)
  assert.equal(costReport(rows,[profile('pc')],days.slice(1,2)).projected,2)
  assert.equal(costReport(rows,[profile('pc')],days.slice(2)).projected,null)
  assert.equal(costReport([],[profile('pc')],days).projected,null)
})

test('weekly comparison pairs the same profiles on corresponding weekdays, including zero',()=>{
  const row=(...days)=>({tokens:'999',days:days.map(([startDate,tokens])=>({startDate,tokens}))})
  const a=row(['2026-12-28',10],['2027-01-04',12],['2027-01-05',200])
  const b=row(['2026-12-29',0],['2027-01-05',3])
  const result=weekComparison([a,b,{...b,duplicate:true}],'2027-01-05')
  assert.deepEqual([result.pairs,result.possible,result.previous,result.current,result.percent],[2,4,10,15,50])
  assert.equal(weekComparison([b],'2027-01-05').percent,null)
  assert.equal(weekComparison([a],'2027-01-13').pairs,0)
})

test('live usage is UTC, filtered and ignores expired limits and duplicate profiles',()=>{
  const now=Date.parse('2026-12-30T00:01:00Z')
  const limit={resetsAt:now/1000+120,usedPercent:12}
  const a={id:'first',updated:now,tokens:'22',limits:[limit,{resetsAt:now/1000,usedPercent:99}]}
  assert.equal(activity([{...a,updated:now-901000}],[],[],now).limit,undefined)
  const b={id:'second',tokens:'33',duplicate:true}
  const buckets=[{profile:'first',date:'2026-12-30',input:4,output:3,cached:2},{profile:'first',date:'2026-12-29',input:6,output:1},{profile:'second',date:'2026-12-30',input:10,output:2}]
  const sessions=[{profile:'first',lastActive:now-20},{profile:'second',lastActive:now}]
  assert.deepEqual(activity([a,b],buckets,sessions,now),{today:7,latest:sessions[0],limit})
  assert.equal(activity([{...a,error:'offline'}],buckets,sessions,now).limit,undefined)
})
