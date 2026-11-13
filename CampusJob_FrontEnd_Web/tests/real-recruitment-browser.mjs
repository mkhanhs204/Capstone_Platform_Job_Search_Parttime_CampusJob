// Invoked by the opt-in MySQL HTTP suite; all job/application requests go to its real API host.
import assert from 'node:assert/strict'
import {mkdtempSync,rmSync} from 'node:fs'
import {tmpdir} from 'node:os'
import {join} from 'node:path'
import {fileURLToPath} from 'node:url'
import {createServer} from 'vite'
import react from '@vitejs/plugin-react'
import puppeteer from 'puppeteer-core'
const api=process.env.CAMPUSJOB_BROWSER_API, token=process.env.CAMPUSJOB_BROWSER_TOKEN, owner=process.env.CAMPUSJOB_BROWSER_OWNER, job=Number(process.env.CAMPUSJOB_BROWSER_JOB)
assert.ok(api&&token&&owner&&job,'Only run from the isolated HTTP test host')
const cacheDir=mkdtempSync(join(tmpdir(),'campusjob-real-ui-')), entry='/__real_entry.js'
const server=await createServer({root:fileURLToPath(new URL('..',import.meta.url)),configFile:false,envDir:false,logLevel:"silent",cacheDir,server:{host:'127.0.0.1',port:0,proxy:{'/api':{target:api,changeOrigin:true}}},plugins:[react(),{
 name:'real-job-fixture',enforce:'pre',resolveId(s){if(s===entry)return entry},load(id){if(id!==entry)return;return [
 'import React from "react";import {createRoot} from "react-dom/client";import JobDetail from "/src/pages/JobDetail.tsx";',
 'import {update} from "/src/store.ts";import {apiClient} from "/src/api/client.ts";',
 'localStorage.setItem("cjs_access_token",'+JSON.stringify(token)+');',
 'apiClient.defaults.baseURL="/api";',
 'update(s=>({...s,user:'+JSON.stringify({id:owner,role:'seeker',name:'Test owner',email:'owner@example.test',phone:''})+'}));',
 'createRoot(document.getElementById("root")).render(React.createElement(JobDetail,{id:'+job+'}));'
 ].join('\n')},configureServer(vite){vite.middlewares.use(async(req,res,next)=>{if(req.url!=='/__real_test')return next();res.setHeader('Content-Type','text/html');res.end(await vite.transformIndexHtml(req.url,'<div id="root"></div><script type="module" src="'+entry+'"></script>'));})}
}]})
let browser
try {
 await server.listen();browser=await puppeteer.launch({executablePath:process.env.CHROME_PATH||'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe',headless:true})
 const page=await browser.newPage();await page.goto('http://127.0.0.1:'+server.httpServer.address().port+'/__real_test')
 await page.waitForFunction(()=>Array.from(document.querySelectorAll('button')).some(b=>b.textContent.includes('Ứng tuyển ngay')&&!b.disabled),{timeout:20000})
 await page.evaluate(()=>Array.from(document.querySelectorAll('button')).find(b=>b.textContent.includes('Ứng tuyển ngay')).click())
 // The API host excludes the profile module. Explicitly acknowledge the existing no-CV error fallback if shown.
 await page.waitForFunction(()=>Array.from(document.querySelectorAll('label')).some(l=>l.textContent.includes('không kiểm tra được CV'))||Array.from(document.querySelectorAll('button')).some(b=>b.textContent.includes('Gửi đơn ứng tuyển')&&!b.disabled),{timeout:20000})
 await page.evaluate(()=>{const l=Array.from(document.querySelectorAll('label')).find(l=>l.textContent.includes('không kiểm tra được CV'));const c=l?.querySelector('input');if(c&&!c.checked)c.click()})
 await page.waitForFunction(()=>Array.from(document.querySelectorAll('button')).some(b=>b.textContent.includes('Gửi đơn ứng tuyển')&&!b.disabled))
 const pending=page.waitForResponse(r=>r.url().endsWith('/api/applications')&&r.request().method()==='POST')
 await page.evaluate(()=>Array.from(document.querySelectorAll('button')).find(b=>b.textContent.includes('Gửi đơn ứng tuyển')).click())
 const response=await pending;assert.equal(response.status(),201,await response.text())
 const body=JSON.parse(response.request().postData());assert.equal(body.jobId,job)
 process.stdout.write(JSON.stringify({id:await response.json(),attachCurrentCv:body.attachCurrentCv}))
}finally{await browser?.close();await server.close();rmSync(cacheDir,{recursive:true,force:true})}
