import {modelReport} from '../src/pricing.js'
import {test} from 'node:test'
import assert from 'node:assert/strict'
import {totals,summary,groupDays,csv,trend} from '../src/stats.js'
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
