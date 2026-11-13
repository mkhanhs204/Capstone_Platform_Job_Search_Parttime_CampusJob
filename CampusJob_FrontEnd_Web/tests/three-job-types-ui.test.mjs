
import {test} from 'node:test'
import assert from 'node:assert/strict'
import {existsSync,mkdtempSync,rmSync} from 'node:fs'
import {tmpdir} from 'node:os'
import {join,resolve} from 'node:path'
import {fileURLToPath} from 'node:url'
import {createServer} from 'vite'
import react from '@vitejs/plugin-react'
import puppeteer from 'puppeteer-core'
const chrome=process.env.CHROME_PATH||'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe'
test('real JobDetail submits correct identities for specific recurring and project work', {skip:process.env.CAMPUSJOB_JOB_TYPES_UI_TEST!=='1'||!existsSync(chrome),timeout:90000},async()=>{
 const cacheDir=mkdtempSync(join(tmpdir(),'campusjob-types-ui-')), entry='/__type_entry.js'
 const server=await createServer({root:fileURLToPath(new URL('..',import.meta.url)),configFile:false,envDir:false,cacheDir,server:{host:'127.0.0.1',port:0},plugins:[react(),{
  name:'type-fixture',enforce:'pre',resolveId(s){if(s===entry)return entry},load(id){if(id!==entry)return;return `
   import React from 'react';import {createRoot} from 'react-dom/client';import JobDetail from '/src/pages/JobDetail.tsx';
   import {update} from '/src/store.ts';import {apiClient} from '/src/api/client.ts';
   const kind=Number(new URLSearchParams(location.search).get('kind'));window.submissions=[];
   localStorage.setItem('cjs_access_token','fixture-token');update(s=>({...s,user:{id:'owner',role:'seeker',name:'Owner',email:'owner@example.test',phone:''}}));
   const job={id:10,title:'Fixture vacancy',description:'Description',requirements:'Requirements',jobType:kind,salaryType:kind===3?'PROJECT':'HOURLY',salaryPerHour:1000000,isRemote:true,deadline:'2099-12-31T00:00:00Z',remainingVacancies:1,vacancies:1,address:'Online',categoryName:'Test',categoryId:1,recruiter:{id:'rec',companyName:'Fixture recruiter'},shifts:kind===1?[{id:11,workDate:'2099-12-01',startTime:'08:00',endTime:'12:00',vacancies:1,remainingVacancies:1}]:[],recurringShifts:kind===2?[{id:22,jobId:10,shiftName:'Morning',daysOfWeek:'[1,3,5]',startDate:'2099-12-01',endDate:'2099-12-31',startTime:'08:00',endTime:'12:00',vacancies:1,availableVacancies:1}]:[]};
   if(new URLSearchParams(location.search).has('full')){job.remainingVacancies=0;job.shifts.forEach(s=>s.remainingVacancies=0);job.recurringShifts.forEach(s=>s.availableVacancies=0);}
   apiClient.defaults.adapter=async config=>{let data=null;if(config.url==='/jobs/10')data=job;else if(config.url?.includes('my-applications'))data={items:[],hasNextPage:false,totalCount:0};else if(config.url==='/applications'&&config.method==='post'){window.submissions.push(JSON.parse(config.data));data=101;}return {data,config,status:200,statusText:'OK',headers:{}};};
   createRoot(document.getElementById('root')).render(React.createElement(JobDetail,{id:10}));
  `},configureServer(vite){vite.middlewares.use(async(req,res,next)=>{if(req.url?.split('?')[0]!=='/__type_test')return next();res.setHeader('Content-Type','text/html');res.end(await vite.transformIndexHtml(req.url,'<div id="root"></div><script type="module" src="'+entry+'"></script>'));})}
 }]})
 let browser
 try{await server.listen();browser=await puppeteer.launch({executablePath:chrome,headless:true});
  for(const kind of [1,2,3]){
   const page=await browser.newPage();const errors=[];page.on('pageerror',e=>errors.push(String(e)));
   await page.goto('http://127.0.0.1:'+server.httpServer.address().port+'/__type_test?kind='+kind);
   try { await page.waitForFunction(()=>Array.from(document.querySelectorAll('button')).some(b=>b.textContent.includes('Ứng tuyển ngay')&&!b.disabled),{timeout:10000}); } catch(e){throw new Error('kind '+kind+' '+JSON.stringify(errors)+' '+(await page.evaluate(()=>document.body.innerText)).slice(0,1800));}
   await page.evaluate(()=>Array.from(document.querySelectorAll('button')).find(b=>b.textContent.includes('Ứng tuyển ngay')).click());
   await page.waitForFunction(()=>Array.from(document.querySelectorAll('button')).some(b=>b.textContent.includes('Gửi đơn ứng tuyển')&&!b.disabled));
   await page.evaluate(()=>Array.from(document.querySelectorAll('button')).find(b=>b.textContent.includes('Gửi đơn ứng tuyển')).click());
   await page.waitForFunction(()=>window.submissions.length===1);
   const body=await page.evaluate(()=>window.submissions[0]);assert.equal(body.jobId,10);
   assert.equal(body.jobTimeSlotId,kind===1?11:null);assert.equal(body.jobRecurringShiftId,kind===2?22:null);
   assert.deepEqual(errors,[]);
   await page.goto('http://127.0.0.1:'+server.httpServer.address().port+'/__type_test?kind='+kind+'&full=1');
   await page.waitForFunction(()=>document.querySelector('h1')?.textContent.includes('Fixture vacancy'));
   assert.equal(await page.evaluate(()=>Array.from(document.querySelectorAll('button')).some(b=>b.textContent.includes('Ứng tuyển ngay')&&!b.disabled)),false);
   assert.equal(await page.evaluate(()=>window.submissions.length),0);
   await page.close();
  }
 }finally{await browser?.close();await server.close();if(resolve(cacheDir).startsWith(resolve(tmpdir())+ '\\')&&cacheDir.includes('campusjob-types-ui-'))rmSync(cacheDir,{recursive:true,force:true});}
})
