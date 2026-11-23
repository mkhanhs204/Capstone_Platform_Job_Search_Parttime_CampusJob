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
test('saved UI distinguishes loading, failed refresh, true empty, and salary units', {skip:process.env.CAMPUSJOB_SAVED_UI_TEST!=='1'||!existsSync(chrome),timeout:90000},async()=>{
 const cacheDir=mkdtempSync(join(tmpdir(),'campusjob-saved-ui-')),entry='/__saved_entry.js'
 const server=await createServer({root:fileURLToPath(new URL('..',import.meta.url)),configFile:false,envDir:false,cacheDir,server:{host:'127.0.0.1',port:0},plugins:[react(),{
 name:'saved-fixture',enforce:'pre',resolveId(s){if(s===entry)return entry},load(id){if(id!==entry)return;return `
  import React from 'react';import {createRoot} from 'react-dom/client';import Applications from '/src/pages/seeker/Applications.tsx';import {update} from '/src/store.ts';import {apiClient} from '/src/api/client.ts';import {AxiosError} from 'axios';
  localStorage.setItem('cjs_access_token','fixture');update(s=>({...s,user:{id:'owner',role:'seeker',name:'Owner',email:'owner@test.local'}}));
  const mode=new URLSearchParams(location.search).get('mode');window.savedFixture={fail:mode==='fail'||mode==='cached',slow:mode==='slow',pending:[],empty:false};
  const job=(id,type,salary)=>({jobId:id,title:'Saved fixture '+id,companyName:'Company',address:'Online',salaryPerHour:salary,salaryType:type,jobType:type==='PROJECT'?3:1,urgent:false,jobStatus:'OPEN',isExpired:false,savedAtUtc:'2026-11-15T00:00:00Z'});
  if(mode==='cached')update(s=>({...s,saved:[1],savedItems:[job(1,'HOURLY',35000)]}));
  apiClient.defaults.adapter=async config=>{let data={items:[],pageNumber:1,pageSize:10,totalCount:0,totalPages:0,hasNextPage:false,hasPreviousPage:false};
   if(config.url.includes('saved-jobs')){if(window.savedFixture.slow)await new Promise(r=>window.savedFixture.pending.push(r));if(window.savedFixture.fail)throw new AxiosError('controlled',undefined,config,undefined,{config,status:500,data:{message:'Không thể tải danh sách đã lưu.'},headers:{}});
    data={items:window.savedFixture.empty?[]:[job(1,'HOURLY',35000),job(2,'PROJECT',3000000),job(3,'MONTHLY',5000000)],hasNextPage:false};}
   return {data,config,status:200,statusText:'OK',headers:{}}};
  createRoot(document.getElementById('root')).render(React.createElement(Applications,{initialTab:'saved'}));
 `},configureServer(v){v.middlewares.use(async(req,res,next)=>{if(req.url?.split('?')[0]!=='/__saved_test')return next();res.setHeader('Content-Type','text/html');res.end(await v.transformIndexHtml(req.url,'<div id="root"></div><script type="module" src="'+entry+'"></script>'));})}
 }]});let browser
 try{await server.listen();browser=await puppeteer.launch({executablePath:chrome,headless:true});const page=await browser.newPage(),errors=[];page.on('pageerror',e=>errors.push(String(e)));const url='http://127.0.0.1:'+server.httpServer.address().port+'/__saved_test';
  await page.goto(url+'?mode=slow');await page.waitForFunction(()=>window.savedFixture?.pending.length>0);assert.match(await page.$eval('body',b=>b.innerText),/Đang tải danh sách việc làm đã lưu/);assert.doesNotMatch(await page.$eval('body',b=>b.innerText),/Chưa có tin nào được lưu/);
  await page.evaluate(()=>{window.savedFixture.slow=false;window.savedFixture.empty=true;window.savedFixture.pending.splice(0).forEach(r=>r())});await page.waitForFunction(()=>document.body.innerText.includes('Chưa có tin nào được lưu'));
  await page.goto(url+'?mode=fail');await page.waitForSelector('[role="alert"]');assert.doesNotMatch(await page.$eval('body',b=>b.innerText),/Chưa có tin nào được lưu/);await page.evaluate(()=>{window.savedFixture.fail=false;window.savedFixture.empty=true;[...document.querySelectorAll('[role="alert"] button')].find(b=>b.textContent.includes('Thử lại')).click()});await page.waitForFunction(()=>document.body.innerText.includes('Chưa có tin nào được lưu'));
  await page.goto(url+'?mode=cached');await page.waitForSelector('[role="alert"]');assert.match(await page.$eval('body',b=>b.innerText),/Saved fixture 1/);assert.match(await page.$eval('body',b=>b.innerText),/dữ liệu đã tải trước đó/);
  await page.evaluate(()=>{window.savedFixture.fail=false;document.querySelector('[role="alert"] button').click()});await page.waitForFunction(()=>document.querySelectorAll('ul[aria-label="Danh sách việc làm đã lưu"] > li').length===3);
  await page.select('select[aria-label="Đơn vị lương"]','HOURLY');await page.type('input[aria-label="Mức lương tối thiểu"]','35000');assert.equal(await page.$$eval('ul[aria-label="Danh sách việc làm đã lưu"] > li',items=>items.length),1);assert.doesNotMatch(await page.$eval('ul[aria-label="Danh sách việc làm đã lưu"]',b=>b.innerText),/Saved fixture 2/);
  await page.select('select[aria-label="Đơn vị lương"]','PROJECT');assert.equal(await page.$eval('input[aria-label="Mức lương tối thiểu"]',b=>b.value),'');assert.match(await page.$eval('ul[aria-label="Danh sách việc làm đã lưu"]',b=>b.innerText),/đ\/dự án/);await page.select('select[aria-label="Đơn vị lương"]','all');assert.equal(await page.$eval('input[aria-label="Mức lương tối thiểu"]',b=>b.disabled),true);assert.deepEqual(errors,[]);
 }finally{await browser?.close();await server.close();if(resolve(cacheDir).startsWith(resolve(tmpdir())+'\\')&&cacheDir.includes('campusjob-saved-ui-'))rmSync(cacheDir,{recursive:true,force:true});}
})
