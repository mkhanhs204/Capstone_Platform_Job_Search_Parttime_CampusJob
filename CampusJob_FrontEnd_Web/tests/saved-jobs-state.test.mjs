import {beforeEach,test} from "node:test"
import assert from "node:assert/strict"
import {readFileSync,existsSync} from "node:fs"
import {registerHooks} from "node:module"
import ts from "typescript"
import axios from "axios"
const sourceRoot = new URL("../src/", import.meta.url).href
registerHooks({
  resolve(specifier, context, next) {
    if (context.parentURL?.startsWith(sourceRoot) && specifier.startsWith(".") && !/\.[a-z]+$/i.test(specifier)) {
      const candidate = new URL(specifier + ".ts", context.parentURL)
      if (existsSync(candidate)) return next(candidate.href, context)
      const index = new URL(specifier + "/index.ts", context.parentURL)
      if (existsSync(index)) return next(index.href, context)
    }
    return next(specifier, context)
  },
  load(url, context, next) {
    if (url.startsWith(sourceRoot) && new URL(url).pathname.endsWith(".ts")) {
      return {
        format: "module",
        shortCircuit: true,
        source: ts.transpileModule(
          readFileSync(new URL(url), "utf8").replaceAll("import.meta.env", "({ VITE_API_BASE_URL: '' })"),
          { compilerOptions: { target: ts.ScriptTarget.ES2022, module: ts.ModuleKind.ESNext } },
        ).outputText,
      }
    }
    return next(url, context)
  },
})



const values = new Map()
globalThis.localStorage = {getItem:key=>values.get(key)??null,setItem:(key,value)=>values.set(key,String(value)),removeItem:key=>values.delete(key)}
globalThis.window = Object.assign(new EventTarget(),{location:{hash:""}})
const {actions,update}=await import('../src/store.ts')
const {apiClient}=await import('../src/api/client.ts')
const {filterSavedJobs,formatSavedSalary,getSavedSalaryUnit}=await import('../src/utils/savedJobs.ts')
const snapshot=()=>{let result;update(s=>{result=s;return s});return result}
const user=id=>({id,role:'seeker',name:id,email:id+'@test.local',phone:'',school:'',major:'',year:''})
const job=(id,unit='HOURLY',salary=30000)=>({jobId:id,title:'Job '+id,companyName:'Company',address:'Ha Noi',salaryPerHour:salary,salaryType:unit,urgent:false,jobStatus:'OPEN',isExpired:false,savedAtUtc:'2026-11-15T00:00:00Z'})
const deferred=()=>{let resolve;const promise=new Promise(r=>resolve=r);return {promise,resolve}}
const response=(config,data)=>({config,data,status:200,statusText:'OK',headers:{}})
function adapter(handle){const run=async config=>response(config,await handle(config));apiClient.defaults.adapter=run;axios.defaults.adapter=run}
beforeEach(()=>{values.set('cjs_access_token','token-a');update(s=>({...s,user:null}));update(s=>({...s,user:user('a')}));adapter(()=>({items:[],hasNextPage:false}))})

test('saved initial state is not an authoritative empty snapshot; cached loading/error are transient',async()=>{
 assert.equal(snapshot().savedStatus,'idle')
 values.set('cjs-state-v1',JSON.stringify({...snapshot(),saved:[1],savedItems:[job(1)],savedStatus:'loading',savedError:'old failure'}))
 const copy=await import('../src/store.ts?hydrate=saved')
 let loaded;copy.update(s=>{loaded=s;return s})
 assert.equal(loaded.savedStatus,'idle');assert.equal(loaded.savedError,null);assert.deepEqual(loaded.saved,[1])
})
test('saved fetch exposes failures, preserves last snapshot, then distinguishes successful empty retry',async()=>{
 update(s=>({...s,saved:[1],savedItems:[job(1)],savedStatus:'ready'}))
 adapter(()=>{throw new Error('network failed')});await actions.fetchSavedJobs()
 assert.equal(snapshot().savedStatus,'error');assert.ok(snapshot().savedError);assert.deepEqual(snapshot().saved,[1])
 adapter(()=>({items:[],hasNextPage:false}));await actions.fetchSavedJobs()
 assert.equal(snapshot().savedStatus,'ready');assert.equal(snapshot().savedError,null);assert.deepEqual(snapshot().saved,[])
})
test('older saved success or failure cannot overwrite newer request data/loading/error',async()=>{
 for(const fail of [false,true]){
  const old=deferred(),started=deferred();let count=0
  adapter(async()=>{if(++count===1){started.resolve();await old.promise;if(fail)throw new Error('late failure');return {items:[job(1)],hasNextPage:false}}return {items:[job(2)],hasNextPage:false}})
  const first=actions.fetchSavedJobs();await started.promise;await actions.fetchSavedJobs();old.resolve();await first
  assert.deepEqual(snapshot().saved,[2]);assert.equal(snapshot().savedStatus,'ready');assert.equal(snapshot().savedError,null)
 }
})
test('GET taken before DELETE cannot resurrect the successfully removed job',async()=>{
 update(s=>({...s,saved:[1],savedItems:[job(1)],savedStatus:'ready'}))
 const old=deferred(),started=deferred();let gets=0,removed=false
 adapter(async config=>{if(config.method==='delete'){removed=true;return null}if(++gets===1){started.resolve();await old.promise;return {items:[job(1)],hasNextPage:false}}return {items:removed?[]:[job(1)],hasNextPage:false}})
 const first=actions.fetchSavedJobs();await started.promise;await actions.toggleSave(1,true);old.resolve();await first
 assert.deepEqual(snapshot().saved,[]);assert.deepEqual(snapshot().savedItems,[]);assert.ok(snapshot().removedSavedIds.includes(1));assert.equal(snapshot().savedStatus,'ready')
})
test('per-job writes are serialized while different jobs and failure rollback remain independent',async()=>{
 update(s=>({...s,saved:[1,2],savedItems:[job(1),job(2)],savedStatus:'ready'}))
 const gate=deferred(),started=deferred();const writes=[]
 adapter(async config=>{if(config.method==='delete'){writes.push(config.url);if(config.url.endsWith('/1')){started.resolve();await gate.promise;return null}throw new Error('second delete failed')}return {items:[job(2)],hasNextPage:false}})
 const first=actions.toggleSave(1,true);await started.promise;await actions.toggleSave(1,true);await actions.toggleSave(2,true);gate.resolve();await first
 assert.equal(writes.filter(p=>p.endsWith('/1')).length,1);assert.deepEqual(snapshot().saved,[2]);assert.deepEqual(snapshot().savedItems.map(j=>j.jobId),[2])
})
test('same-owner new login invalidates old reads; automatic token rotation does not lose the current response',async()=>{
 const old=deferred(),started=deferred();let gets=0
 adapter(async config=>{if(config.url.includes('saved-jobs')){if(++gets===1){started.resolve();await old.promise;return {items:[job(1)],hasNextPage:false}}return {items:[job(2)],hasNextPage:false}}return {items:[],availableGridSlots:[],weeklySchedule:[],specificBusyDates:[]}})
 const first=actions.fetchSavedJobs();await started.promise
 actions.setAuthSession({accessToken:'new-login',user:{id:'a',role:'JobSeeker',fullName:'a',email:'a@test.local'}})
 await actions.fetchSavedJobs();old.resolve();await first;assert.deepEqual(snapshot().saved,[2])
 adapter(()=>{values.set('cjs_access_token','refreshed-token');return {items:[job(3)],hasNextPage:false}})
 await actions.fetchSavedJobs();assert.deepEqual(snapshot().saved,[3]);assert.equal(snapshot().savedStatus,'ready')
})
test('saved pagination collects all pages atomically and rejects empty advancing pages',async()=>{
 adapter(config=>({items:[job(config.params.page)],page:config.params.page,hasNextPage:config.params.page===1}));await actions.fetchSavedJobs()
 assert.deepEqual(snapshot().saved,[1,2])
 adapter(()=>({items:[],hasNextPage:true}));await actions.fetchSavedJobs();assert.equal(snapshot().savedStatus,'error');assert.deepEqual(snapshot().saved,[1,2])
 adapter(config=>({items:[job(1)],page:config.params.page,hasNextPage:true}));await actions.fetchSavedJobs();assert.equal(snapshot().savedStatus,'error');assert.deepEqual(snapshot().saved,[1,2])
 adapter(()=>({items:[job(1)],totalCount:2,hasNextPage:false}));await actions.fetchSavedJobs();assert.equal(snapshot().savedStatus,'error');assert.deepEqual(snapshot().saved,[1,2])
})
test('salary units use declared enum metadata, never title/amount guesses',()=>{
 for(const [raw,expected] of [[0,'HOURLY'],['Hourly','HOURLY'],['1','SHIFT'],[2,'DAILY'],['Monthly','MONTHLY'],[4,'PROJECT'],[null,null],['',null],['OTHER',null]])assert.equal(getSavedSalaryUnit(raw),expected)
 assert.match(formatSavedSalary({...job(1,'HOURLY',35000),title:'Du an monthly CA'}),/giờ$/)
 assert.equal(formatSavedSalary(job(1,'PROJECT',null)),'Thỏa thuận');assert.match(formatSavedSalary(job(1,null,1000)),/chưa rõ đơn vị/)
})
test('salary filter compares only the selected unit and does not mutate or coerce negotiated amounts to zero',()=>{
 const jobs=[job(1,'HOURLY',35000),job(2,'PROJECT',3000000),job(3,'MONTHLY',5000000),job(4,'HOURLY',null)]
 const options={query:'',category:'all',salaryUnit:'HOURLY',minPay:35000,sort:'salary-desc'}
 assert.deepEqual(filterSavedJobs(jobs,options).map(j=>j.jobId),[1]);assert.equal(jobs.length,4)
 assert.deepEqual(filterSavedJobs(jobs,{...options,salaryUnit:'PROJECT',minPay:3000000}).map(j=>j.jobId),[2])
 const all=filterSavedJobs(jobs,{...options,salaryUnit:'all',minPay:35000})
 assert.deepEqual(all.map(j=>j.jobId),[1,3,2,4]);assert.deepEqual(filterSavedJobs(jobs,{...options,salaryUnit:'all',sort:'salary-asc'}).map(j=>j.jobId),[1,3,2,4])
})
