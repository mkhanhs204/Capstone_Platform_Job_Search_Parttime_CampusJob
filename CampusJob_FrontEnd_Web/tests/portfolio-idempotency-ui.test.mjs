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

test("portfolio creation reuses Idempotency-Key on retry, deduplicates by id and resets across edits/session changes", {
  skip: process.env.CAMPUSJOB_PORTFOLIO_IDEMPOTENCY_UI_TEST !== "1" || !existsSync(chrome), timeout: 120000,
}, async t => {
  const cacheDir = mkdtempSync(join(tmpdir(), "campusjob-portfolio-idem-ui-"))
  const img = join(cacheDir, "cert.png")
  writeFileSync(img, Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]))
  const entry = "/__portfolio_idem_entry.js"
  const server = await createServer({
    root: fileURLToPath(new URL("..", import.meta.url)), configFile: false, envDir: false, cacheDir,
    server: { host: "127.0.0.1", port: 0 },
    plugins: [react(), {
      name: "portfolio-idem-fixture", enforce: "pre",
      resolveId(source) { if (source === entry) return entry },
      load(id) {
        if (id !== entry) return
        return `
          import React from 'react';import {createRoot} from 'react-dom/client';import Me from '/src/pages/seeker/Me.tsx';
          import {actions,update} from '/src/store.ts';import {apiClient} from '/src/api/client.ts';import {AxiosError} from 'axios';
          localStorage.setItem('cjs_access_token','fixture-token');
          update(s=>({...s,user:{id:'owner',role:'seeker',name:'Owner',email:'owner@example.test',phone:''}}));
          window.fixture={
            owner:'owner',
            nextId:10,
            idempotency:{},
            calls:[],
            holdLinkPost:false,
            linkPostPending:[],
            hideNextCommitFromGet:false,
            failProfile:false,
            timeoutNextPost:false,
            networkFailNextPost:false,
            media:[
              {id:1,mediaType:'LINK',mediaUrl:'https://example.test/1',caption:'Portfolio 1',displayOrder:0},
              {id:2,mediaType:'LINK',mediaUrl:'https://example.test/2',caption:'Portfolio 2',displayOrder:1}
            ]
          };
          const f=window.fixture;
          window.swapSession=(owner)=>{
            f.owner=owner;
            f.media=[{id:99,mediaType:'LINK',mediaUrl:'https://example.test/'+owner,caption:owner+' item',displayOrder:0}];
            actions.setAuthSession({
              accessToken:'session-'+owner+'-'+Date.now(),
              user:{id:owner,role:'JobSeeker',fullName:owner,email:owner+'@example.test',phoneNumber:''}
            });
          };
          const getHeader=(headers, name)=>{
            if(!headers)return undefined;
            if(typeof headers.get==='function')return headers.get(name)??undefined;
            const target=name.toLowerCase();
            for(const [k,v] of Object.entries(headers)){if(k.toLowerCase()===target)return String(v);}
            return undefined;
          };
          apiClient.defaults.adapter=async config=>{
            const url=config.url,method=config.method;
            const idemKey=getHeader(config.headers,'Idempotency-Key');
            const response=(data,status=200)=>({data,config,status,statusText:String(status),headers:{}});
            if(url==='/job-seekers/me/profile'){
              f.calls.push({url,method});
              if(f.failProfile)throw new AxiosError('Profile GET failed',undefined,config,undefined,response({message:'Không thể tải danh sách.'},500));
              const list=f.hideNextCommitFromGet?f.media.slice(0,-1):f.media;
              return response(structuredClone({jobSeekerId:f.owner,displayName:f.owner,selfIntroduction:'Bio',skills:[],portfolioMedia:list,currentCv:null,workExperiences:[]}));
            }
            if(url?.endsWith('/skills/options'))return response([]);
            if(url?.endsWith('/work-experiences')||url?.includes('saved-jobs')||url?.includes('notifications'))return response({items:[],hasNextPage:false,totalCount:0});
            if(url?.endsWith('/portfolio-media/links')&&method==='post'){
              const input=JSON.parse(config.data);
              f.calls.push({url,method,idemKey,payload:input});
              if(f.holdLinkPost)await new Promise(resolve=>f.linkPostPending.push(resolve));
              const scopeKey=f.owner+':LINK:'+idemKey;
              let created=idemKey?f.idempotency[scopeKey]:undefined;
              let status=200;
              if(!created){
                created={id:f.nextId++,mediaType:'LINK',mediaUrl:input.url,caption:input.caption??'Link '+f.nextId,displayOrder:f.media.length};
                f.media.push(created);
                if(idemKey)f.idempotency[scopeKey]=created;
                status=201;
              }
              if(f.timeoutNextPost){
                f.timeoutNextPost=false;
                throw new AxiosError('timeout of 15000ms exceeded','ECONNABORTED',config);
              }
              return response(structuredClone(created), status);
            }
            if(url?.endsWith('/portfolio-media/files')&&method==='post'){
              const form=config.data;
              const file=form instanceof FormData?form.get('file'):null;
              const caption=form instanceof FormData?form.get('caption'):null;
              const mediaType=form instanceof FormData?form.get('mediaType'):null;
              const sig={fileName:file&&file.name?file.name:'',caption,mediaType};
              f.calls.push({url,method,idemKey,payload:sig});
              const scopeKey=f.owner+':FILE:'+idemKey;
              let created=idemKey?f.idempotency[scopeKey]:undefined;
              let status=200;
              if(!created){
                created={id:f.nextId++,mediaType:'IMAGE',mediaUrl:'https://cdn.example.test/'+sig.fileName,caption:caption||sig.fileName,displayOrder:f.media.length};
                f.media.push(created);
                if(idemKey)f.idempotency[scopeKey]=created;
                status=201;
              }
              if(f.networkFailNextPost){
                f.networkFailNextPost=false;
                throw new AxiosError('Network Error','ERR_NETWORK',config);
              }
              return response(structuredClone(created),status);
            }
            return response([]);
          };
          createRoot(document.getElementById('root')).render(React.createElement(Me));
        `
      },
      configureServer(vite) {
        vite.middlewares.use(async (req, res, next) => {
          if (req.url?.split("?")[0] !== "/__portfolio_idem_test") return next()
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
    browser = await puppeteer.launch({ executablePath: chrome, headless: true, args: ["--no-sandbox"] })
    const root = "http://127.0.0.1:" + server.httpServer.address().port + "/__portfolio_idem_test"
    const click = async (page, text, scope = "body") => {
      await page.waitForFunction((label, sel) => [...document.querySelectorAll(sel + " button")].some(b => b.textContent.trim().includes(label) && !b.disabled), {}, text, scope)
      const ok = await page.evaluate((label, sel) => {
        const b = [...document.querySelectorAll(sel + " button")].find(b => b.textContent.trim().includes(label) && !b.disabled)
        if (b) { b.click(); return true }
        return false
      }, text, scope)
      assert.equal(ok, true, `Button '${text}' not clicked`)
    }
    const fresh = async () => {
      const page = await browser.newPage()
      page.setDefaultTimeout(10000)
      page.on("pageerror", error => errors.push(String(error)))
      await page.goto(root)
      await page.waitForSelector('textarea[aria-label="Giới thiệu bản thân"]')
      await click(page, "Kinh nghiệm", '[role="tablist"]')
      await page.waitForFunction(() => document.querySelectorAll('[aria-label="Xóa mục này"]').length === 2)
      return page
    }

    await t.test("link timeout + stale GET keeps same Idempotency-Key on retry and deduplicates item", async () => {
      const page = await fresh()
      try {
        await page.evaluate(() => { Object.assign(window.fixture, { timeoutNextPost: true, hideNextCommitFromGet: true }) })
        await click(page, "+ Thêm minh chứng")
        await click(page, "Thêm Liên kết", '[role="dialog"]')
        await page.type('input[placeholder^="https://youtube.com/"]', "https://example.test/timeout-link")
        await page.evaluate(() => document.querySelector('[aria-label="Thêm minh chứng vào Portfolio"] form').requestSubmit())
        await page.waitForFunction(() => document.body.textContent.includes("Chưa xác nhận được kết quả từ máy chủ"))
        assert.equal(await page.$$eval('[aria-label="Xóa mục này"]', n => n.length), 2)
        await page.evaluate(() => { window.fixture.hideNextCommitFromGet = false })
        await click(page, "Thử lại", '[role="dialog"]')
        await page.waitForFunction(() => !document.querySelector('[aria-label="Thêm minh chứng vào Portfolio"]'))
        await page.waitForFunction(() => document.querySelectorAll('[aria-label="Xóa mục này"]').length === 3)
        const linkPosts = await page.evaluate(() => window.fixture.calls.filter(c => c.url.endsWith("/portfolio-media/links")))
        assert.equal(linkPosts.length, 2)
        assert.ok(linkPosts[0].idemKey && linkPosts[0].idemKey.length >= 8)
        assert.equal(linkPosts[1].idemKey, linkPosts[0].idemKey)
        assert.equal(await page.evaluate(() => window.fixture.media.length), 3)
      } finally { await page.close() }
    })

    await t.test("file upload network failure reuses same Idempotency-Key on retry and merges cleanly", async () => {
      const page = await fresh()
      try {
        await page.evaluate(() => { window.fixture.networkFailNextPost = true })
        await click(page, "+ Thêm minh chứng")
        const fileInput = await page.$('input[type="file"][accept="image/*"]')
        await fileInput.uploadFile(resolve(img))
        await page.evaluate(() => document.querySelector('[aria-label="Thêm minh chứng vào Portfolio"] form').requestSubmit())
        await page.waitForFunction(() => document.body.textContent.includes("Chưa xác nhận được kết quả từ máy chủ"))
        await click(page, "Thử lại", '[role="dialog"]')
        await page.waitForFunction(() => !document.querySelector('[aria-label="Thêm minh chứng vào Portfolio"]'))
        assert.equal(await page.$$eval('[aria-label="Xóa mục này"]', n => n.length), 3)
        const filePosts = await page.evaluate(() => window.fixture.calls.filter(c => c.url.endsWith("/portfolio-media/files")))
        assert.equal(filePosts.length, 2)
        assert.ok(filePosts[0].idemKey)
        assert.equal(filePosts[1].idemKey, filePosts[0].idemKey)
        assert.equal(await page.evaluate(() => window.fixture.media.length), 3)
      } finally { await page.close() }
    })

    await t.test("modifying link URL generates a new Idempotency-Key instead of reusing failed operation key", async () => {
      const page = await fresh()
      try {
        await page.evaluate(() => { window.fixture.timeoutNextPost = true })
        await click(page, "+ Thêm minh chứng")
        await click(page, "Thêm Liên kết", '[role="dialog"]')
        await page.type('input[placeholder^="https://youtube.com/"]', "https://example.test/first")
        await page.evaluate(() => document.querySelector('[aria-label="Thêm minh chứng vào Portfolio"] form').requestSubmit())
        await page.waitForFunction(() => document.body.textContent.includes("Chưa xác nhận được kết quả từ máy chủ"))
        await page.type('input[placeholder^="https://youtube.com/"]', "-edited")
        await page.evaluate(() => document.querySelector('[aria-label="Thêm minh chứng vào Portfolio"] form').requestSubmit())
        await page.waitForFunction(() => !document.querySelector('[aria-label="Thêm minh chứng vào Portfolio"]'))
        const linkPosts = await page.evaluate(() => window.fixture.calls.filter(c => c.url.endsWith("/portfolio-media/links")))
        assert.equal(linkPosts.length, 2)
        assert.notEqual(linkPosts[1].idemKey, linkPosts[0].idemKey)
      } finally { await page.close() }
    })

    await t.test("account switch clears pending retry state and drops stale in-flight creation", async () => {
      const page = await fresh()
      try {
        await page.evaluate(() => { window.fixture.holdLinkPost = true })
        await click(page, "+ Thêm minh chứng")
        await click(page, "Thêm Liên kết", '[role="dialog"]')
        await page.type('input[placeholder^="https://youtube.com/"]', "https://example.test/owner-only")
        await page.evaluate(() => document.querySelector('[aria-label="Thêm minh chứng vào Portfolio"] form').requestSubmit())
        await page.waitForFunction(() => window.fixture.linkPostPending.length === 1)
        await page.evaluate(() => {
          window.swapSession("other")
          window.fixture.holdLinkPost = false
          window.fixture.linkPostPending.splice(0).forEach(resolve => resolve())
        })
        await page.waitForFunction(() => document.body.textContent.includes("other item"))
        assert.equal(await page.evaluate(() => document.body.textContent.includes("Chưa xác nhận được kết quả")), false)
        assert.equal(await page.evaluate(() => document.body.textContent.includes("owner-only")), false)
      } finally { await page.close() }
    })

    await t.test("retry after item was deleted in another tab refreshes from server and does not resurrect deleted item", async () => {
      const page = await fresh()
      try {
        await page.evaluate(() => { window.fixture.timeoutNextPost = true })
        await click(page, "+ Thêm minh chứng")
        await click(page, "Thêm Liên kết", '[role="dialog"]')
        await page.type('input[placeholder^="https://youtube.com/"]', "https://example.test/deleted-in-other-tab")
        await page.evaluate(() => document.querySelector('[aria-label="Thêm minh chứng vào Portfolio"] form').requestSubmit())
        await page.waitForFunction(() => document.body.textContent.includes("Chưa xác nhận được kết quả từ máy chủ"))
        // Item was committed and then deleted from another tab before retry
        await page.evaluate(() => { window.fixture.media = window.fixture.media.filter(m => !m.mediaUrl.includes("deleted-in-other-tab")) })
        await click(page, "Thử lại", '[role="dialog"]')
        await page.waitForFunction(() => !document.querySelector('[aria-label="Thêm minh chứng vào Portfolio"]'))
        await page.waitForFunction(() => document.body.textContent.includes("đã bị xóa khỏi hồ sơ"))
        assert.equal(await page.$$eval('[aria-label="Xóa mục này"]', n => n.length), 2)
        assert.equal(await page.evaluate(() => document.body.textContent.includes("deleted-in-other-tab")), false)
        const linkPosts = await page.evaluate(() => window.fixture.calls.filter(c => c.url.endsWith("/portfolio-media/links")))
        assert.equal(linkPosts.length, 2)
        assert.equal(linkPosts[1].idemKey, linkPosts[0].idemKey)
      } finally { await page.close() }
    })

    await t.test("retry remains available with same Idempotency-Key even when reconciliation GET fails", async () => {
      const page = await fresh()
      try {
        await page.evaluate(() => { Object.assign(window.fixture, { timeoutNextPost: true, failProfile: true }) })
        await click(page, "+ Thêm minh chứng")
        await click(page, "Thêm Liên kết", '[role="dialog"]')
        await page.type('input[placeholder^="https://youtube.com/"]', "https://example.test/get-failed-then-retried")
        await page.evaluate(() => document.querySelector('[aria-label="Thêm minh chứng vào Portfolio"] form').requestSubmit())
        await page.waitForFunction(() =>
          document.body.textContent.includes("Chưa xác nhận được danh sách mới nhất") &&
          document.body.textContent.includes("Chưa xác nhận được kết quả từ máy chủ"))
        // List-dependent mutations remain locked, while Thử lại stays visible and enabled
        assert.equal(await page.evaluate(() => [...document.querySelectorAll('[aria-label="Xóa mục này"], [aria-label="Đưa ra sau"]')].every(b => b.disabled)), true)
        assert.equal(await page.evaluate(() => {
          const btn = [...document.querySelectorAll('[role="dialog"] button')].find(b => b.textContent.trim().includes("Thử lại"))
          return Boolean(btn && !btn.disabled)
        }), true)
        await page.evaluate(() => { window.fixture.failProfile = false })
        await click(page, "Thử lại", '[role="dialog"]')
        await page.waitForFunction(() => !document.querySelector('[aria-label="Thêm minh chứng vào Portfolio"]'))
        await page.waitForFunction(() => document.querySelectorAll('[aria-label="Xóa mục này"]').length === 3 && !document.querySelector('[aria-label="Xóa mục này"]').disabled)
        const linkPosts = await page.evaluate(() => window.fixture.calls.filter(c => c.url.endsWith("/portfolio-media/links")))
        assert.equal(linkPosts.length, 2)
        assert.equal(linkPosts[1].idemKey, linkPosts[0].idemKey)
        assert.equal(await page.evaluate(() => window.fixture.media.length), 3)
      } finally { await page.close() }
    })

    assert.deepEqual(errors, [])
  } finally {
    await browser?.close()
    await server.close()
    rmSync(cacheDir, { recursive: true, force: true })
  }
})
