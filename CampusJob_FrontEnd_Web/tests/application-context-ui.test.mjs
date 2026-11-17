import { test } from "node:test"
import assert from "node:assert/strict"
import { existsSync, mkdtempSync, rmSync } from "node:fs"
import { tmpdir } from "node:os"
import { join, resolve } from "node:path"
import { fileURLToPath } from "node:url"
import { createServer } from "vite"
import react from "@vitejs/plugin-react"
import puppeteer from "puppeteer-core"

const chrome = process.env.CHROME_PATH || "C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe"
test("JobDetail waits for complete history, retries later-page errors and rejects retired job/session results", {
  skip: process.env.CAMPUSJOB_APPLICATION_CONTEXT_UI_TEST !== "1" || !existsSync(chrome), timeout: 90000,
}, async () => {
  const cacheDir = mkdtempSync(join(tmpdir(), "campusjob-context-ui-")), entry = "/__context_entry.js"
  const server = await createServer({ root: fileURLToPath(new URL("..", import.meta.url)), configFile: false, envDir: false,
    cacheDir, server: { host: "127.0.0.1", port: 0 }, plugins: [react(), {
      name: "context-fixture", enforce: "pre", resolveId(s) { if (s === entry) return entry },
      load(id) { if (id !== entry) return; return `
        import React,{useState} from 'react';import {createRoot} from 'react-dom/client';
        import JobDetail from '/src/pages/JobDetail.tsx';import {actions,update} from '/src/store.ts';import {apiClient} from '/src/api/client.ts';
        const scenario=new URLSearchParams(location.search).get('case');window.calls=[];window.submissions=[];
        window.pending=[];window.failSecond=scenario==='error';window.release=()=>window.pending.splice(0).forEach(r=>r());
        localStorage.setItem('cjs_access_token','token-owner-v1');update(s=>({...s,user:{id:'owner',role:'seeker',name:'Owner',email:'owner@example.test',phone:''}}));
        const row=(id)=>({id,jobId:10,jobTimeSlotId:id===51?11:100+id,status:7,jobType:1});
        apiClient.defaults.adapter=async config=>{
          window.calls.push({url:config.url,params:config.params});let data=null;
          const match=config.url?.match(/^\\/jobs\\/(\\d+)$/);
          if(match){const jobId=Number(match[1]);data={id:jobId,title:'Context vacancy '+jobId,description:'Description',requirements:'Requirements',jobType:1,salaryType:'HOURLY',salaryPerHour:30000,address:'Online',categoryId:1,categoryName:'Test',recruiter:{id:'rec',companyName:'Fixture'},shifts:[{id:11,workDate:'2099-12-01',startTime:'08:00',endTime:'12:00',vacancies:1,remainingVacancies:1}]};}
          else if(config.url==='/applications/my-applications'){
            const jobId=Number(config.params.jobId),page=Number(config.params.pageNumber);
            if(jobId===20||String(config.headers.Authorization).includes('v2'))data={items:[],pageNumber:page,totalCount:0,hasNextPage:false};
            else if(page===1)data={items:Array.from({length:50},(_,i)=>row(i+1)),pageNumber:1,totalCount:51,totalPages:2,hasNextPage:true};
            else {if(window.failSecond)throw new Error('controlled later page failure');if(scenario!=='error')await new Promise(r=>window.pending.push(r));data={items:[row(51)],pageNumber:2,totalCount:51,totalPages:2,hasNextPage:false};}
          }else if(config.url==='/applications'&&config.method==='post'){window.submissions.push(JSON.parse(config.data));data=999;}
          else data={items:[],hasNextPage:false,unreadCount:0};
          return {data,config,status:200,statusText:'OK',headers:{}};
        };
        window.relogin=(owner)=>actions.setAuthSession({accessToken:'token-'+owner+'-v2',user:{id:owner,role:'JOBSEEKER',fullName:owner,username:owner,email:owner+'@example.test'}});
        function Harness(){const [id,setId]=useState(10);window.changeJob=setId;return React.createElement(JobDetail,{id});}
        createRoot(document.getElementById('root')).render(React.createElement(Harness));
      ` },
      configureServer(vite) { vite.middlewares.use(async (req, res, next) => {
        if (req.url?.split("?")[0] !== "/__context_test") return next()
        res.setHeader("Content-Type", "text/html")
        res.end(await vite.transformIndexHtml(req.url, '<div id="root"></div><script type="module" src="' + entry + '"></script>'))
      }) },
    }] })
  let browser
  try {
    await server.listen(); browser = await puppeteer.launch({ executablePath: chrome, headless: true })
    for (const scenario of ["complete", "error", "job", "account", "same-user-session"]) {
      const page = await browser.newPage(), errors = []
      page.on("pageerror", error => errors.push(error.message))
      page.setDefaultTimeout(12000)
      try {
      await page.goto("http://127.0.0.1:" + server.httpServer.address().port + "/__context_test?case=" + scenario)
      await page.waitForFunction(() => document.querySelector("h1")?.textContent.includes("Context vacancy 10"))
      if (scenario === "error") {
        await page.waitForFunction(() => [...document.querySelectorAll("button")].some(b => b.textContent.includes("Thử lại kiểm tra đơn")))
        assert.equal(await page.evaluate(() => [...document.querySelectorAll("button")].some(b => b.textContent.includes("Ứng tuyển") && !b.disabled)), false)
        await page.evaluate(() => { window.failSecond = false; [...document.querySelectorAll("button")].find(b => b.textContent.includes("Thử lại kiểm tra đơn")).click() })
      } else {
        await page.waitForFunction(() => window.pending.length === 1)
        assert.equal(await page.evaluate(() => [...document.querySelectorAll("button")].some(b => b.textContent.includes("Ứng tuyển") && !b.disabled)), false)
        if (scenario === "job") await page.evaluate(() => window.changeJob(20))
        if (scenario === "account") await page.evaluate(() => window.relogin("other"))
        if (scenario === "same-user-session") await page.evaluate(() => window.relogin("owner"))
        if (["job", "account", "same-user-session"].includes(scenario))
          await page.waitForFunction(() => [...document.querySelectorAll("button")].some(b => b.textContent.includes("Ứng tuyển ngay") && !b.disabled))
        await page.evaluate(() => window.release())
      }
      if (["complete", "error"].includes(scenario)) {
        await page.waitForFunction(() => document.body.innerText.includes("Đã nộp tất cả ca"))
        assert.equal(await page.evaluate(() => [...document.querySelectorAll("button")].some(b => b.textContent.includes("Ứng tuyển") && !b.disabled)), false)
      } else {
        await page.waitForFunction(() => !document.body.innerText.includes("Đang kiểm tra đầy đủ"))
        assert.equal(await page.evaluate(() => document.body.innerText.includes("Đã nộp tất cả ca")), false)
      }
      assert.equal(await page.evaluate(() => window.submissions.length), 0)
      assert.deepEqual(errors, [])
      } catch (error) {
        throw new Error(scenario + ": " + error.message + " | " + JSON.stringify(errors) + " | " + await page.evaluate(() => document.body.innerText))
      }
      await page.close()
    }
  } finally {
    await browser?.close(); await server.close()
    if (resolve(cacheDir).startsWith(resolve(tmpdir()) + "\\") && cacheDir.includes("campusjob-context-ui-")) rmSync(cacheDir, { recursive: true, force: true })
  }
})
