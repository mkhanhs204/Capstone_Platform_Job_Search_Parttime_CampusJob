import { test } from "node:test"
import assert from "node:assert/strict"
import { existsSync, mkdtempSync, rmSync, writeFileSync } from "node:fs"
import { tmpdir } from "node:os"
import { join, dirname, basename } from "node:path"
import { fileURLToPath } from "node:url"
import { createServer } from "vite"
import react from "@vitejs/plugin-react"
import tailwind from "@tailwindcss/vite"
import puppeteer from "puppeteer-core"

const chrome =
  process.env.CHROME_PATH ||
  "C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe"
test(
  "04.05 UI — CRUD/reload, evidence, conflict recovery, failed loads and account/request isolation",
  {
    skip:
      process.env.CAMPUSJOB_WORK_EXPERIENCE_UI_TEST !== "1" ||
      !existsSync(chrome),
    timeout: 120000,
  },
  async () => {
    const cacheDir = mkdtempSync(
      join(tmpdir(), "campusjob-work-experience-ui-"),
    )
    const image = join(cacheDir, "proof.png")
    writeFileSync(
      image,
      Buffer.from(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jZl8AAAAASUVORK5CYII=",
        "base64",
      ),
    )
    const entry = "/__work_experience_entry.js"
    const server = await createServer({
      root: fileURLToPath(new URL("..", import.meta.url)),
      configFile: false,
      envDir: false,
      cacheDir,
      plugins: [
        react(),
        tailwind(),
        {
          name: "work-experience-fixture",
          enforce: "pre",
          resolveId(source) {
            if (source === entry) return entry
          },
          load(id) {
            if (id !== entry) return
            return `
        import React,{useState} from 'react';import {createRoot} from 'react-dom/client';import '/src/index.css';
        import Me from '/src/pages/seeker/Me.tsx';import WorkExperienceDetails from '/src/components/WorkExperienceDetails.tsx';
        import {update,actions} from '/src/store.ts';import {apiClient} from '/src/api/client.ts';import {AxiosError} from 'axios';
        const records=JSON.parse(sessionStorage.getItem('controlled-experience-db')||'{}');
        const save=()=>sessionStorage.setItem('controlled-experience-db',JSON.stringify(records));
        window.ui={calls:[],pending:[],popups:[],delayMutation:false,delayAccess:false,failAccess:false,failList:false,conflict:false};
        window.loginExperience=(id,role='seeker')=>{localStorage.setItem('cjs_access_token','token-'+id);update(s=>({...s,user:{id,role,name:id,email:id+'@test.local',phone:'',school:''}}));};
        window.open=()=>{const popup={opener:window,closed:false,location:{replace(url){popup.url=url}},close(){popup.closed=true}};window.ui.popups.push(popup);return popup};
        apiClient.defaults.adapter=async config=>{
          const owner=String(config.headers.Authorization||'').replace('Bearer token-','');const list=records[owner]||=[];
          const url=config.url;const method=config.method;window.ui.calls.push({url,method});
          const respond=(data,status=200)=>({config,data,status,statusText:String(status),headers:{}});
          const fail=(status,code)=>{throw new AxiosError('controlled failure',undefined,config,undefined,respond({code},status))};
          if(url.endsWith('/access')){if(window.ui.delayAccess)await new Promise(resolve=>window.ui.pending.push(resolve));if(window.ui.failAccess)return fail(403,2050);return respond({accessUrl:'https://example.test/signed?request='+window.ui.calls.length,expiresAtUtc:'2099-01-01T00:00:00Z'})}
          if(url.endsWith('/skills/options'))return respond([]);
          if(url==='/job-seekers/me/profile'||url.endsWith('/profile/preview'))return respond({jobSeekerId:owner,displayName:owner,location:{latitude:10,longitude:106},skills:[],portfolioMedia:[],currentCv:null,workExperiences:list});
          if(url.includes('/work-experiences')){
            if(method==='get'){if(window.ui.failList)return fail(500,0);return respond({items:list,hasNextPage:false})}
            if(window.ui.delayMutation)await new Promise(resolve=>window.ui.pending.push(resolve));
            if(window.ui.conflict){window.ui.conflict=false;return fail(409,7103)}
            const segments=url.split('/');const index=segments.indexOf('work-experiences');const id=Number(segments[index+1]);const item=list.find(e=>e.id===id);
            const evidence=segments.includes('evidence');const payload=config.data instanceof FormData?{version:config.data.get('version')}:JSON.parse(config.data||'{}');
            const expected=config.params?.version||payload.version;
            if(item&&expected!==item.version)return fail(409,7103);
            if(evidence){if(!item)return fail(404,2040);if(method==='post'){if(item.evidence.length>=3)return fail(409,2051);item.evidence.push({id:Date.now(),originalFileName:'proof.png',contentType:'image/png',uploadedAtUtc:new Date().toISOString()})}else item.evidence=item.evidence.filter(e=>e.id!==Number(segments[index+3]));item.version=crypto.randomUUID();save();return respond(item)}
            if(method==='post'){const created={...payload,id:Date.now(),version:crypto.randomUUID(),evidence:[],createdAtUtc:new Date().toISOString(),updatedAtUtc:new Date().toISOString()};list.unshift(created);save();return respond(created,201)}
            if(!item)return fail(404,2040);
            if(method==='put'){Object.assign(item,payload,{version:crypto.randomUUID()});save();return respond(item)}
            records[owner]=list.filter(e=>e.id!==id);save();return respond(null,204);
          }
          return respond({items:[],unreadCount:0});
        };
        window.loginExperience('a');actions.profile({exps:[{id:999,role:'LEGACY_LOCAL_ONLY'}]},'a');
        const sample={id:12,role:'Candidate experience',organization:'Cafe',employmentType:'PART_TIME',startDate:'2025-01-01',endDate:null,isCurrent:true,recurringShift:null,description:null,evidence:[{id:7,originalFileName:'proof.png',contentType:'image/png',uploadedAtUtc:'2026-11-10T00:00:00Z'}]};
        function Candidate(){const [app,setApp]=useState(20);window.changeExperienceCandidate=setApp;return React.createElement(WorkExperienceDetails,{item:sample,context:{kind:'candidate',jobId:10,applicationId:app}})}
        const candidate=new URLSearchParams(location.search).has('candidate');
        if(candidate)window.loginExperience('r','recruiter');
        createRoot(document.getElementById('root')).render(React.createElement(candidate?Candidate:Me));
      `
          },
          configureServer(vite) {
            vite.middlewares.use(async (req, res, next) => {
              if (req.url?.split("?")[0] !== "/__work_experience_test")
                return next()
              res.setHeader("Content-Type", "text/html")
              res.end(
                await vite.transformIndexHtml(
                  req.url,
                  `<div id="root"></div><script type="module" src="${entry}"></script>`,
                ),
              )
            })
          },
        },
      ],
      server: { host: "127.0.0.1", port: 0 },
    })
    let browser
    try {
      await server.listen()
      browser = await puppeteer.launch({
        executablePath: chrome,
        headless: true,
      })
      const page = await browser.newPage()
      const errors = []
      page.on("pageerror", (error) => errors.push(error.message))
      const root = `http://127.0.0.1:${server.httpServer.address().port}/__work_experience_test`
      const click = async (text, scope = "body") => {
        await page.waitForFunction(
          (text, scope) => {
            const button = [
              ...(document.querySelector(scope)?.querySelectorAll("button") ??
                []),
            ].find((e) => e.textContent.trim() === text)
            return (
              button && !button.disabled && !button.closest("fieldset:disabled")
            )
          },
          {},
          text,
          scope,
        )
        return page.evaluate(
          (text, scope) => {
            const button = [
              ...document.querySelector(scope).querySelectorAll("button"),
            ].find((e) => e.textContent.trim() === text)
            if (
              !button ||
              button.disabled ||
              button.closest("fieldset:disabled")
            )
              throw new Error("Button unavailable: " + text)
            button.click()
          },
          text,
          scope,
        )
      }
      const field = async (label, value) =>
        page.evaluate(
          (label, value) => {
            const labelNode = [...document.querySelectorAll("label")].find(
              (e) => e.textContent.trim() === label,
            )
            if (!labelNode) throw new Error("Field not found: " + label)
            const input = document.getElementById(labelNode.htmlFor)
            Object.getOwnPropertyDescriptor(
              HTMLInputElement.prototype,
              "value",
            ).set.call(input, value)
            input.dispatchEvent(new Event("input", { bubbles: true }))
            input.dispatchEvent(new Event("change", { bubbles: true }))
          },
          label,
          value,
        )
      const ready = () =>
        page.waitForFunction(() => {
          const form = document.querySelector(
            'form[aria-label="Thông tin kinh nghiệm"]',
          )
          return (
            form &&
            !form.closest("fieldset:disabled") &&
            !form.querySelector("button[type=submit]").disabled
          )
        })
      const assertPublicationControlsAbsent = async () => {
        assert.equal(await page.evaluate(() =>
          /Hồ sơ công khai|Hồ sơ đang ẩn|Đang công khai|Công khai hồ sơ|Ẩn hồ sơ|Cho phép tìm kiếm/.test(document.body.innerText)), false)
        assert.equal(await page.evaluate(() => window.ui.calls.some(c => c.url.endsWith("/profile/visibility"))), false)
      }
      await page.goto(root)
      await click("Kinh nghiệm", '[role="tablist"]')
      await ready()
      await assertPublicationControlsAbsent()
      assert.equal(
        await page.evaluate(() =>
          document.body.innerText.includes("LEGACY_LOCAL_ONLY"),
        ),
        false,
      )
      await field("Vị trí *", "Barista test")
      await field("Đơn vị *", "Cafe test")
      await field("Ngày bắt đầu *", "2025-01-01")
      await page.evaluate(() =>
        [...document.querySelectorAll("label")]
          .find((e) => e.textContent.includes("Đang làm công việc này"))
          .querySelector("input")
          .click(),
      )
      assert.equal(
        await page.evaluate(
          () =>
            [...document.querySelectorAll("input[type=date]")].at(-1).disabled,
        ),
        true,
      )
      await page.evaluate(() => {
        const button = document.querySelector(
          'form[aria-label="Thông tin kinh nghiệm"] button[type=submit]',
        )
        button.click()
        button.click()
      })
      await ready()
      await page.waitForFunction(
        () =>
          document.querySelector("li") &&
          document.body.innerText.includes("Barista test"),
      )
      assert.equal(
        await page.evaluate(
          () =>
            window.ui.calls.filter(
              (c) => c.method === "post" && c.url.endsWith("/work-experiences"),
            ).length,
        ),
        1,
      )
      await page.reload()
      await click("Kinh nghiệm", '[role="tablist"]')
      await ready()
      assert(
        await page.evaluate(() =>
          document.body.innerText.includes("Barista test"),
        ),
      )
      await click("Sửa")
      await field("Vị trí *", "Updated role")
      await click("Lưu thay đổi")
      await ready()
      await page.waitForFunction(() =>
        document.body.innerText.includes("Updated role"),
      )
      await click("Sửa")
      await field("Vị trí *", "Conflicting draft")
      await page.evaluate(() => (window.ui.conflict = true))
      await click("Lưu thay đổi")
      await ready()
      await page.waitForFunction(() =>
        document.body.innerText.includes("Dữ liệu đã thay đổi"),
      )
      assert.equal(
        await page.evaluate(() =>
          document.body.innerText.includes("Đang sửa:"),
        ),
        false,
      )
      for (let count = 1; count <= 3; count++) {
        const input = await page.$(
          'input[aria-label="Thêm bằng chứng cho Updated role"]',
        )
        await input.uploadFile(image)
        await page.waitForFunction(
          (count) =>
            document.body.innerText.includes(
              "Ảnh bằng chứng (" + count + "/3)",
            ),
          {},
          count,
        )
        await ready()
      }
      assert.equal(
        await page.$eval(
          'input[aria-label="Thêm bằng chứng cho Updated role"]',
          (e) => e.disabled,
        ),
        true,
      )
      await click("Xem proof.png")
      await page.waitForFunction(() => window.ui.popups.at(-1)?.url)
      await click("Xóa proof.png")
      await page.waitForSelector("[role=dialog]")
      await click("Xóa", "[role=dialog]")
      await ready()
      await page.waitForFunction(() => !document.querySelector("[role=dialog]"))
      await page.waitForFunction(() =>
        document.body.innerText.includes("Ảnh bằng chứng (2/3)"),
      )
      await click("👁️ Xem như nhà tuyển dụng")
      await page.waitForFunction(() =>
        document.body.innerText.includes("Updated role"),
      )
      await assertPublicationControlsAbsent()
      await click("← Quay lại chỉnh sửa")
      await click("Kinh nghiệm", '[role="tablist"]')
      await ready()
      for (const width of [390, 768, 1440]) {
        await page.setViewport({ width, height: 1100 })
        assert(
          await page.evaluate(
            () => document.documentElement.scrollWidth <= innerWidth + 1,
          ),
          "horizontal overflow at " + width,
        )
        if (process.env.WORK_EXPERIENCE_TEST_ARTIFACT_DIR)
          await page.screenshot({
            path: join(
              process.env.WORK_EXPERIENCE_TEST_ARTIFACT_DIR,
              `work-experience-${width}.png`,
            ),
            fullPage: true,
          })
      }
      await field("Vị trí *", "Delayed A record")
      await field("Đơn vị *", "Cafe")
      await field("Ngày bắt đầu *", "2025-01-01")
      await field("Ngày kết thúc *", "2025-02-01")
      await page.evaluate(() => (window.ui.delayMutation = true))
      await click("Thêm kinh nghiệm")
      await page.waitForFunction(() => window.ui.pending.length === 1)
      await page.evaluate(() => {
        window.ui.failList = true
        window.loginExperience("b")
      })
      await page.waitForFunction(() =>
        document.body.innerText.includes("Tải lại kinh nghiệm"),
      )
      assert.equal(
        await page.evaluate(() =>
          document.body.innerText.includes("Updated role"),
        ),
        false,
      )
      await page.evaluate(() => {
        window.ui.delayMutation = false
        window.ui.pending.shift()()
      })
      await page.waitForFunction(
        () => !document.body.innerText.includes("Delayed A record"),
      )
      await page.evaluate(() => (window.ui.failList = false))
      await click("Tải lại kinh nghiệm")
      await ready()
      assert.equal(
        await page.evaluate(() =>
          document.body.innerText.includes("Delayed A record"),
        ),
        false,
      )
      await page.evaluate(() => window.loginExperience("a"))
      await ready()
      await page.waitForFunction(() =>
        document.body.innerText.includes("Delayed A record"),
      )
      await click("Xóa")
      await page.waitForSelector("[role=dialog]")
      await click("Hủy", "[role=dialog]")
      await page.waitForFunction(() => !document.querySelector("[role=dialog]"))
      await click("Xóa")
      await page.waitForSelector("[role=dialog]")
      await click("Xóa", "[role=dialog]")
      await ready()
      await page.waitForFunction(() => !document.querySelector("[role=dialog]"))
      assert.equal(
        await page.evaluate(() =>
          document.body.innerText.includes("Delayed A record"),
        ),
        false,
      )
      await page.goto(root + "?candidate=1")
      await page.waitForFunction(() =>
        document.body.innerText.includes("Candidate experience"),
      )
      await click("Xem proof.png")
      await page.waitForFunction(() => window.ui.popups[0]?.url)
      assert.equal(
        await page.evaluate(() => window.ui.calls.at(-1).url),
        "/jobs/10/applications/20/work-experiences/12/evidence/7/access",
      )
      await page.evaluate(() => (window.ui.delayAccess = true))
      await click("Xem proof.png")
      await page.waitForFunction(() => window.ui.pending.length === 1)
      await page.evaluate(() => window.changeExperienceCandidate(21))
      await page.waitForFunction(() => window.ui.popups[1].closed)
      await page.evaluate(() => {
        window.ui.delayAccess = false
        window.ui.pending.shift()()
      })
      await click("Xem proof.png")
      await page.waitForFunction(() => window.ui.popups.at(-1)?.url)
      assert.equal(
        await page.evaluate(() => window.ui.calls.at(-1).url),
        "/jobs/10/applications/21/work-experiences/12/evidence/7/access",
      )
      await page.evaluate(() => (window.ui.failAccess = true))
      await click("Xem proof.png")
      await page.waitForFunction(() => window.ui.popups.at(-1)?.closed)
      assert(await page.$("[role=alert]"))
      assert.deepEqual(errors, [])
    } finally {
      await browser?.close()
      await server.close()
      if (
        dirname(cacheDir) !== tmpdir() ||
        !basename(cacheDir).startsWith("campusjob-work-experience-ui-")
      )
        throw new Error("Unexpected test cache path")
      rmSync(cacheDir, { recursive: true, force: true })
    }
  },
)
