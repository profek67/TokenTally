import {test} from 'node:test'
import assert from 'node:assert/strict'
import {totals} from '../src/stats.js'
test('no profiles vs actual zero',()=>{
  assert.equal(totals([]).counted,0)
  assert.equal(totals([{tokens:'0'}]).counted,1)
})
test('large totals, duplicates, missing profiles and cached counts',()=>{
  const result=totals([{tokens:'9007199254740993'}, {tokens:'33',duplicate:true},{tokens:null,error:'No data'},{tokens:'20',error:'Offline'}])
  assert.deepEqual(result,{total:9007199254741013n,days:[],missing:1,counted:2,stale:1})
})
test('chart combines only common days, independent of lifetime total',()=>{
  const d=(day,tokens)=>({startDate:'2026-11-'+day,tokens})
  const result=totals([{tokens:'8100',days:[d(20,3),d(21,6)]},{tokens:'900',days:[d(22,1),d(21,7)]}])
  assert.deepEqual(result.days,[{date:'2026-11-21',tokens:13}])
  assert.equal(result.total,9000n)
})
