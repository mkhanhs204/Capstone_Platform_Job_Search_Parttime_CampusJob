import { test } from "node:test"
import assert from "node:assert/strict"
import { existsSync, mkdtempSync, rmSync, writeFileSync } from "node:fs"
import { tmpdir } from "node:os"
import { join, resolve } from "node:path"
import { fileURLToPath } from "node:url"
import { createServer } from "vite"
import react from "@vitejs/plugin-react"
import puppeteer from "puppeteer-core"

const chrome = process.env.CHROME_PATH || "C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe"

test("profile reconciliation preserves acknowledged writes, locks unknown state and ignores retired reads", {
  skip: process.env.CAMPUSJOB_PROFILE_SYNC_UI_TEST !== "1" || !existsSync(chrome), timeout: 120000,
}, async t => {
  const cacheDir = mkdtempSync(join(tmpdir(), "campusjob-profile-sync-ui-"))
  const pdf = join(cacheDir, "CV_B.pdf")
  writeFileSync(pdf, "%PDF-1.4\nFixture PDF\n%%EOF")
  const entry = "/__profile_sync_entry.js"
  const server = await createServer({
    root: fileURLToPath(new URL("..", import.meta.url)), configFile: false, envDir: false, cacheDir,
    server: { host: "127.0.0.1", port: 0 },
    plugins: [react(), {
      name: "profile-sync-fixture", enforce: "pre",
      resolveId(source) { if (source === entry) return entry },
      load(id) {
        if (id !== entry) return
        return `
          import React from 'react';import {createRoot} from 'react-dom/client';import Me from '/src/pages/seeker/Me.tsx';
          import {actions,update} from '/src/store.ts';import {apiClient} from '/src/api/client.ts';import {AxiosError} from 'axios';
          localStorage.setItem('cjs_access_token','fixture-token');
          update(s=>({...s,user:{id:'owner',role:'seeker',name:'Owner',email:'owner@example.test',phone:''}}));
          window.fixture={owner:'owner',calls:[],cv:{id:1,originalFileName:'CV_A.pdf',uploadedAtUtc:'2099-01-01T00:00:00Z'},
            media:[{id:1,mediaType:'LINK',mediaUrl:'https://example.test/1',caption:'Portfolio 1',displayOrder:0},
              {id:2,mediaType:'LINK',mediaUrl:'https://example.test/2',caption:'Portfolio 2',displayOrder:1}],
            failProfile:false,wrongOwner:false,failAfterCv:false,cvLostResponse:false,portfolioLostResponse:false,
            holdProfile:false,profilePending:[],holdCv:false,cvPending:[],holdPreview:false,previewPending:[],previewText:'Preview current',failPreview:false};
          const f=window.fixture;
          window.swapSession=(owner)=>{f.owner=owner;f.failProfile=false;f.cv={id:8,originalFileName:owner+'_CV.pdf',uploadedAtUtc:'2099-02-01T00:00:00Z'};
            actions.setAuthSession({accessToken:'session-'+owner+'-'+Date.now(),user:{id:owner,role:'JobSeeker',fullName:owner,email:owner+'@example.test',phoneNumber:''}});};
          apiClient.defaults.adapter=async config=>{
            const url=config.url,method=config.method;f.calls.push({url,method});
            const response=(data,status=200)=>({data,config,status,statusText:String(status),headers:{}});
            const fail=()=>{throw new AxiosError('Fixture server error',undefined,config,undefined,response({message:'Không thể tải dữ liệu.'},500));};
            if(url==='/job-seekers/me/profile'){
              if(f.failProfile)return fail();
              const snapshot=structuredClone({jobSeekerId:f.wrongOwner?'wrong-owner':f.owner,displayName:f.owner,selfIntroduction:'Server introduction',skills:[],portfolioMedia:f.media,currentCv:f.cv,workExperiences:[]});
              if(f.holdProfile)await new Promise(resolve=>f.profilePending.push(resolve));return response(snapshot);
            }
            if(url?.endsWith('/skills/options'))return response([]);
            if(url==='/job-seekers/me/profile/cv'&&method==='put'){
              f.cv={id:2,originalFileName:'CV_B.pdf',uploadedAtUtc:'2099-02-01T00:00:00Z'};
              const snapshot=structuredClone(f.cv);if(f.failAfterCv)f.failProfile=true;
              if(f.holdCv)await new Promise(resolve=>f.cvPending.push(resolve));
              if(f.cvLostResponse)throw new AxiosError('Network response lost',undefined,config);
              return response(snapshot);
            }
            if(url==='/job-seekers/me/profile/cv'&&method==='delete'){f.cv=null;return response(null,204);}
            if(url?.endsWith('/profile/cv/access'))return response({accessUrl:''});
            if(url?.endsWith('/portfolio-media/links')&&method==='post'){
              const input=JSON.parse(config.data),created={id:3,mediaType:'LINK',mediaUrl:input.url,caption:'Portfolio 3',displayOrder:f.media.length};
              f.media.push(created);if(f.portfolioLostResponse)throw new AxiosError('Network response lost',undefined,config);return response(created,201);
            }
            if(url?.endsWith('/portfolio-media/order')&&method==='put')return fail();
            if(url?.endsWith('/profile/preview')){
              if(f.failPreview)return fail();
              const snapshot={displayName:f.owner,selfIntroduction:f.previewText,skills:[],portfolioMedia:[],workExperiences:[]};
              if(f.holdPreview)await new Promise(resolve=>f.previewPending.push(resolve));return response(snapshot);
            }
            if(url?.endsWith('/work-experiences')||url?.includes('saved-jobs')||url?.includes('notifications'))return response({items:[],hasNextPage:false,totalCount:0});
            return response([]);
          };
          createRoot(document.getElementById('root')).render(React.createElement(Me));
        `
      },
      configureServer(vite) {
        vite.middlewares.use(async (req, res, next) => {
          if (req.url?.split("?")[0] !== "/__profile_sync_test") return next()
          res.setHeader("Content-Type", "text/html")
          res.end(await vite.transformIndexHtml(req.url, '<div id="root"></div><script type="module" src="' + entry + '"></script>'))
        })
      },
    }],
  })
  let browser
  const errors = []
  try {
    await server.listen()
    browser = await puppeteer.launch({ executablePath: chrome, headless: true })
    const root = "http://127.0.0.1:" + server.httpServer.address().port + "/__profile_sync_test"
    const fresh = async () => {
      const page = await browser.newPage()
      page.setDefaultTimeout(10000)
      page.on("pageerror", error => errors.push(String(error)))
      await page.goto(root)
      await page.waitForSelector('textarea[aria-label="Giới thiệu bản thân"]')
      return page
    }
    const click = async (page, text, scope = "body") => {
      await page.waitForFunction((text, scope) => [...document.querySelectorAll(scope + " button")].some(b => b.textContent.trim().endsWith(text) && !b.disabled && !b.closest("fieldset:disabled")), {}, text, scope)
      await page.evaluate((text, scope) => [...document.querySelectorAll(scope + " button")].find(b => b.textContent.trim().endsWith(text)).click(), text, scope)
    }
    const upload = async page => { const input = await page.$('input[type="file"][accept=".pdf,application/pdf"]'); await input.uploadFile(pdf) }

    await t.test("acknowledged CV PUT and DELETE survive an optional GET failure", async () => {
      const page = await fresh()
      try {
        await click(page, "CV ứng tuyển")
        await page.evaluate(() => { window.fixture.failAfterCv = true })
        await upload(page)
        await page.waitForFunction(() => document.body.textContent.includes('CV_B.pdf') && [...document.querySelectorAll('[role="status"]')].some(n => n.textContent.includes('thành công')))
        await page.waitForFunction(() => !document.querySelector('input[accept=".pdf,application/pdf"]').disabled)
        assert.equal(await page.evaluate(() => [...document.querySelectorAll('button')].some(b => b.textContent === 'Tải lại trạng thái')), false)
        await click(page, "Xóa")
        await click(page, "Xóa", '[role="dialog"]')
        await page.waitForFunction(() => [...document.querySelectorAll('button')].some(b => b.textContent.trim() === 'Tải CV lên (PDF)' && !b.disabled))
        assert.equal(await page.evaluate(() => window.fixture.cv), null)
        assert.equal(await page.evaluate(() => document.body.textContent.includes('CV_A.pdf') || document.body.textContent.includes('CV_B.pdf')), false)
      } finally { await page.close() }
    })

    await t.test("unknown CV outcome locks writes until an owned reload succeeds without replay", async () => {
      const page = await fresh()
      try {
        await click(page, "CV ứng tuyển")
        await page.evaluate(() => { Object.assign(window.fixture, { cvLostResponse:true, failAfterCv:true }) })
        await upload(page)
        await page.waitForFunction(() => document.body.textContent.includes('Chưa xác nhận được trạng thái CV'))
        assert.equal(await page.$eval('input[accept=".pdf,application/pdf"]', n => n.disabled), true)
        await page.evaluate(() => { window.fixture.failProfile=false; window.fixture.wrongOwner=true })
        await click(page, "Tải lại trạng thái")
        await page.waitForFunction(() => document.body.textContent.includes('Không thể xác nhận CV thuộc tài khoản hiện tại.'))
        assert.equal(await page.$eval('input[accept=".pdf,application/pdf"]', n => n.disabled), true)
        await page.evaluate(() => { window.fixture.wrongOwner=false })
        await click(page, "Tải lại trạng thái")
        await page.waitForFunction(() => document.body.textContent.includes('CV_B.pdf') && !document.querySelector('input[accept=".pdf,application/pdf"]').disabled)
        assert.equal(await page.evaluate(() => window.fixture.calls.filter(c => c.url.endsWith('/profile/cv') && c.method==='put').length), 1)
      } finally { await page.close() }
    })

    await t.test("portfolio reconciliation preserves drafts and keeps mutations locked through reload", async () => {
      const page = await fresh()
      try {
        await page.type('textarea[aria-label="Giới thiệu bản thân"]', ' unsaved draft')
        const draft = await page.$eval('textarea[aria-label="Giới thiệu bản thân"]', n => n.value)
        await click(page, "Kinh nghiệm", '[role="tablist"]')
        await page.waitForFunction(() => document.querySelectorAll('[aria-label="Xóa mục này"]').length === 2)
        await page.evaluate(() => { Object.assign(window.fixture, { portfolioLostResponse:true, failProfile:true }) })
        await click(page, "+ Thêm minh chứng")
        await click(page, "Thêm Liên kết", '[role="dialog"]')
        await page.type('input[placeholder^="https://youtube.com/"]', 'https://example.test/new')
        await page.evaluate(() => document.querySelector('[aria-label="Thêm minh chứng vào Portfolio"] form').requestSubmit())
        await page.waitForFunction(() => document.body.textContent.includes('Chưa xác nhận được danh sách mới nhất'))
        assert.equal(await page.evaluate(() => [...document.querySelectorAll('[aria-label="Xóa mục này"], [aria-label="Đưa ra sau"]')].every(b => b.disabled)), true)
        await page.evaluate(() => { Object.assign(window.fixture, { failProfile:false, holdProfile:true }); })
        await click(page, "Tải lại danh sách")
        await page.waitForFunction(() => window.fixture.profilePending.length === 1)
        await page.evaluate(() => document.querySelector('[aria-label="Thêm minh chứng vào Portfolio"] form').requestSubmit())
        assert.equal(await page.evaluate(() => window.fixture.calls.filter(c => c.url.endsWith('/portfolio-media/links')).length), 1)
        await page.evaluate(() => { window.fixture.holdProfile=false;window.fixture.profilePending.splice(0).forEach(resolve=>resolve()) })
        await page.waitForFunction(() => document.querySelectorAll('[aria-label="Xóa mục này"]').length===3 && !document.querySelector('[aria-label="Xóa mục này"]').disabled)
        await click(page, "Hồ sơ & Kỹ năng", '[role="tablist"]')
        assert.equal(await page.$eval('textarea[aria-label="Giới thiệu bản thân"]', n => n.value), draft)
      } finally { await page.close() }
    })

    await t.test("latest preview wins and retry recovers a preview error", async () => {
      const page = await fresh()
      try {
        await page.evaluate(() => { Object.assign(window.fixture, { holdPreview:true,previewText:'Old preview' }) })
        await click(page, "Xem như nhà tuyển dụng")
        await page.waitForFunction(() => window.fixture.previewPending.length===1)
        await click(page, "Quay lại chỉnh sửa")
        await page.evaluate(() => { Object.assign(window.fixture, { holdPreview:false,previewText:'New preview' }) })
        await click(page, "Xem như nhà tuyển dụng")
        await page.waitForFunction(() => document.body.textContent.includes('New preview'))
        await page.evaluate(() => window.fixture.previewPending.splice(0).forEach(resolve=>resolve()))
        await page.waitForFunction(() => !document.querySelector('[aria-label="Làm mới bản xem trước"]').disabled)
        assert.equal(await page.evaluate(() => document.body.textContent.includes('Old preview')), false)
        await page.evaluate(() => { window.fixture.failPreview=true })
        await page.click('[aria-label="Làm mới bản xem trước"]')
        await page.waitForFunction(() => [...document.querySelectorAll('[role="alert"]')].some(n=>n.textContent.includes('Không thể tải dữ liệu.')))
        await page.evaluate(() => { Object.assign(window.fixture, { failPreview:false,previewText:'Recovered preview' }) })
        await click(page, "Thử lại", '[role="alert"]')
        await page.waitForFunction(() => document.body.textContent.includes('Recovered preview'))
      } finally { await page.close() }
    })

    await t.test("new login retires an old write while token rotation in the same session is accepted", async () => {
      const page = await fresh()
      try {
        await click(page, "CV ứng tuyển")
        await page.evaluate(() => { window.fixture.holdCv=true })
        await upload(page)
        await page.waitForFunction(() => window.fixture.cvPending.length===1)
        await page.evaluate(() => { window.swapSession('owner'); window.fixture.holdCv=false })
        await page.waitForFunction(() => document.body.textContent.includes('owner_CV.pdf'))
        await page.evaluate(() => window.fixture.cvPending.splice(0).forEach(resolve=>resolve()))
        await page.waitForFunction(() => !document.querySelector('input[accept=".pdf,application/pdf"]').disabled)
        assert.equal(await page.evaluate(() => document.body.textContent.includes('CV_B.pdf')), false)
        await page.evaluate(() => { window.fixture.holdCv=true })
        await upload(page)
        await page.waitForFunction(() => window.fixture.cvPending.length===1)
        await page.evaluate(() => { localStorage.setItem('cjs_access_token','legitimate-refreshed-token');window.fixture.holdCv=false;window.fixture.cvPending.splice(0).forEach(resolve=>resolve()) })
        await page.waitForFunction(() => document.body.textContent.includes('CV_B.pdf') && !document.querySelector('input[accept=".pdf,application/pdf"]').disabled)
        await page.evaluate(() => { window.fixture.holdCv=true })
        await upload(page)
        await page.waitForFunction(() => window.fixture.cvPending.length===1)
        await page.evaluate(() => { window.swapSession('other');window.fixture.cvPending.splice(0).forEach(resolve=>resolve()) })
        await page.waitForFunction(() => document.body.textContent.includes('other_CV.pdf'))
        assert.equal(await page.evaluate(() => document.body.textContent.includes('CV_B.pdf')), false)
      } finally { await page.close() }
    })
    assert.deepEqual(errors, [])
  } finally {
    await browser?.close()
    await server.close()
    const target = resolve(cacheDir)
    if (target.startsWith(resolve(tmpdir()) + "\\") && target.includes("campusjob-profile-sync-ui-")) rmSync(target, { recursive: true, force: true })
  }
})
