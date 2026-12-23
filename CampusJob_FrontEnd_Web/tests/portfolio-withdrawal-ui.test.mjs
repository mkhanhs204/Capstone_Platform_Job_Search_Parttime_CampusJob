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

test("portfolio mutations serialize and withdrawal dialogs preserve all three work identities", {
  skip: process.env.CAMPUSJOB_PORTFOLIO_UI_TEST !== "1" || !existsSync(chrome), timeout: 90000,
}, async () => {
  const cacheDir = mkdtempSync(join(tmpdir(), "campusjob-portfolio-ui-"))
  const entry = "/__portfolio_entry.js"
  const server = await createServer({
    root: fileURLToPath(new URL("..", import.meta.url)), configFile: false, envDir: false, cacheDir,
    server: { host: "127.0.0.1", port: 0 },
    plugins: [react(), {
      name: "portfolio-withdrawal-fixture", enforce: "pre",
      resolveId(source) { if (source === entry) return entry },
      load(id) {
        if (id !== entry) return
        return `
          import React from 'react';import {createRoot} from 'react-dom/client';
          import Me from '/src/pages/seeker/Me.tsx';import Applications from '/src/pages/seeker/Applications.tsx';
          import {update} from '/src/store.ts';import {apiClient} from '/src/api/client.ts';import {AxiosError} from 'axios';
          const query=new URLSearchParams(location.search), kind=Number(query.get('kind')||1);
          localStorage.setItem('cjs_access_token','fixture-token');update(s=>({...s,user:{id:'owner',role:'seeker',name:'Owner',email:'owner@example.test',phone:''}}));
          window.ui={calls:[],pending:[],delay:false,stale:false};
          let portfolio=[1,2].map((id)=>({id,mediaType:'LINK',mediaUrl:'https://example.test/'+id,caption:'Portfolio '+id,displayOrder:id-1}));
          const application={id:101,jobId:10,jobType:kind,jobTimeSlotId:kind===1?11:null,jobRecurringShiftId:kind===2?22:null,
            jobTitle:'Fixture job',companyName:'Fixture recruiter',workDate:kind===3?'0001-01-01':'2099-12-01',
            startTime:kind===3?'00:00:00':'22:00:00',endTime:kind===3?'00:00:00':'02:00:00',status:'PENDING',
            recurringShiftName:'Nhóm ca buổi tối',recurringDaysOfWeek:'[1,3,5]',recurringStartDate:'2099-12-01',recurringEndDate:'2099-12-31',
            deadline:'2099-12-31T00:00:00Z',appliedAtUtc:'2099-11-01T00:00:00Z',salary:100000,hasCvSnapshot:false,statusHistory:[],criteriaResults:[]};
          apiClient.defaults.adapter=async config=>{
            const url=config.url, method=config.method;window.ui.calls.push({url,method});
            const response=(data,status=200)=>({data,config,status,statusText:String(status),headers:{}});
            if(url==='/job-seekers/me/profile')return response({jobSeekerId:'owner',displayName:'Owner',skills:[],portfolioMedia:portfolio,currentCv:null,workExperiences:[]});
            if(url?.endsWith('/skills/options'))return response([]);
            if(url?.includes('/portfolio-media')){
              if(window.ui.delay)await new Promise(resolve=>window.ui.pending.push(resolve));
              if(method==='put'){
                if(window.ui.stale){window.ui.stale=false;portfolio=portfolio.slice(0,-1);throw new AxiosError('changed',undefined,config,undefined,response({code:2023},400));}
                const ids=JSON.parse(config.data).orderedMediaIds;
                portfolio=ids.map((id,index)=>({...portfolio.find(p=>p.id===id),displayOrder:index}));return response(portfolio);
              }
              if(method==='post'){
                const input=JSON.parse(config.data),created={id:3,mediaType:'LINK',mediaUrl:input.url,caption:'Portfolio 3',displayOrder:portfolio.length};
                portfolio.push(created);return response(created,201);
              }
              if(method==='delete'){portfolio=portfolio.filter(p=>p.id!==Number(url.split('/').pop())).map((p,index)=>({...p,displayOrder:index}));return response(null,204);}
            }
            if(url?.includes('/my-applications'))return response({items:[application],pageNumber:1,pageSize:10,totalCount:1,totalPages:1});
            if(url==='/applications/101')return response(application);
            if(url==='/applications/101/withdraw'){application.status='WITHDRAWN';return response(null,204);}
            if(url?.includes('/my-offers')||url?.includes('/saved-jobs'))return response({items:[],pageNumber:1,totalCount:0,totalPages:0});
            return response([]);
          };
          createRoot(document.getElementById('root')).render(query.has('applications')?React.createElement(Applications,{initialTab:'applied'}):React.createElement(Me));
        `
      },
      configureServer(vite) {
        vite.middlewares.use(async (req, res, next) => {
          if (req.url?.split("?")[0] !== "/__portfolio_test") return next()
          res.setHeader("Content-Type", "text/html")
          res.end(await vite.transformIndexHtml(req.url, '<div id="root"></div><script type="module" src="' + entry + '"></script>'))
        })
      },
    }],
  })
  let browser
  try {
    await server.listen()
    browser = await puppeteer.launch({ executablePath: chrome, headless: true })
    const page = await browser.newPage()
    const errors = []
    page.on("pageerror", error => errors.push(String(error)))
    const root = "http://127.0.0.1:" + server.httpServer.address().port + "/__portfolio_test"
    const click = async (text, scope = "body") => {
      await page.waitForFunction((text, scope) => [...document.querySelectorAll(scope + " button")].some(b => b.textContent.trim().endsWith(text) && !b.disabled && !b.closest("fieldset:disabled")), {}, text, scope)
      await page.evaluate((text, scope) => [...document.querySelectorAll(scope + " button")].find(b => b.textContent.trim().endsWith(text)).click(), text, scope)
    }
    const galleryCount = count => page.waitForFunction(count => document.querySelectorAll('[aria-label="Xóa mục này"]').length === count, {}, count)
    const release = () => page.evaluate(() => { window.ui.delay = false; window.ui.pending.splice(0).forEach(resolve => resolve()) })
    await page.goto(root)
    await page.waitForSelector('textarea[aria-label="Giới thiệu bản thân"]')
    await click("Kinh nghiệm", '[role="tablist"]')
    await galleryCount(2)
    await click("+ Thêm minh chứng")
    await click("Thêm Liên kết", '[role="dialog"]')
    await page.type('input[placeholder^="https://youtube.com/"]', "https://example.test/new")
    await page.evaluate(() => {
      window.ui.delay = true
      const form = document.querySelector('[aria-label="Thêm minh chứng vào Portfolio"] form')
      form.requestSubmit(); form.requestSubmit()
    })
    await page.waitForFunction(() => window.ui.pending.length === 1)
    assert.equal(await page.evaluate(() => [...document.querySelectorAll('[aria-label="Xóa mục này"], [aria-label="Đưa ra sau"]')].every(b => b.disabled)), true)
    assert.equal(await page.evaluate(() => window.ui.calls.filter(c => c.url.endsWith('/portfolio-media/links')).length), 1)
    await release()
    await galleryCount(3)
    await page.evaluate(() => { window.ui.delay = true; document.querySelector('[aria-label="Đưa ra sau"]').click() })
    await page.waitForFunction(() => window.ui.pending.length === 1)
    assert.equal(await page.evaluate(() => [...document.querySelectorAll('[aria-label="Xóa mục này"]')].every(b => b.disabled)), true)
    await release()
    await page.waitForFunction(() => !document.querySelector('[aria-label="Xóa mục này"]').disabled)
    await page.evaluate(() => { window.ui.stale = true; document.querySelector('[aria-label="Đưa ra sau"]').click() })
    await galleryCount(2)
    assert.equal(await page.evaluate(() => window.ui.calls.filter(c => c.url === '/job-seekers/me/profile').length), 2)
    await page.evaluate(() => document.querySelector('[aria-label="Xóa mục này"]').click())
    await page.evaluate(() => {
      window.ui.delay = true
      const button = [...document.querySelectorAll('[role="dialog"] button')].find(b => b.textContent.trim() === 'Xóa')
      button.click(); button.click()
    })
    await page.waitForFunction(() => window.ui.pending.length === 1)
    assert.equal(await page.evaluate(() => window.ui.calls.filter(c => c.method === 'delete').length), 1)
    await release()
    await galleryCount(1)

    for (const kind of [1, 2, 3]) {
      await page.goto(root + "?applications=1&kind=" + kind)
      await click("Rút hồ sơ")
      const modal = '[role="dialog"][aria-label="Rút hồ sơ ứng tuyển"]'
      const check = async () => {
        const text = await page.$eval(modal, element => element.textContent)
        assert.match(text, new RegExp(kind === 1 ? 'không thể ứng tuyển lại ca làm này' : kind === 2 ? 'không thể ứng tuyển lại nhóm ca định kỳ này' : 'không thể ứng tuyển lại dự án này'))
        if (kind === 2) { assert.match(text, /Nhóm ca buổi tối/); assert.match(text, /22:00–02:00/) }
        if (kind === 3) { assert.match(text, /Dự án · Hạn bàn giao/); assert.doesNotMatch(text, /0001|00:00–00:00/) }
      }
      await check()
      await click("Giữ lại", modal)
      await click("Xem chi tiết")
      await click("Rút hồ sơ", '[role="dialog"][aria-label="Chi tiết đơn ứng tuyển"]')
      await check()
      await click("Xác nhận rút", modal)
      await page.waitForFunction(() => document.body.textContent.includes('Đã rút đơn ứng tuyển thành công.'))
      assert.equal(await page.evaluate(() => window.ui.calls.filter(c => c.url.endsWith('/withdraw')).length), 1)
    }
    assert.deepEqual(errors, [])
    await page.close()
  } finally {
    await browser?.close()
    await server.close()
    const target = resolve(cacheDir)
    if (target.startsWith(resolve(tmpdir()) + "\\") && target.includes("campusjob-portfolio-ui-")) rmSync(target, { recursive: true, force: true })
  }
})
