import {test} from 'node:test'
import assert from 'node:assert/strict'
import {totals,summary,groupDays,csv} from '../src/stats.js'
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
