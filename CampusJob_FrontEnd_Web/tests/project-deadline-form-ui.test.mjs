import { test } from "node:test"
import assert from "node:assert/strict"
import { existsSync, mkdtempSync, rmSync } from "node:fs"
import { tmpdir } from "node:os"
import { join } from "node:path"
import { fileURLToPath } from "node:url"
import { createServer } from "vite"
import react from "@vitejs/plugin-react"
import puppeteer from "puppeteer-core"

const chrome = process.env.CHROME_PATH || "C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe"
const entry = "/__project_deadline_form.js"
const fixture = [
  "import React from 'react'; import {createRoot} from 'react-dom/client';",
  "import JobForm from '/src/pages/recruiter/JobForm.tsx';",
  "import {categoriesApi,recruitersApi} from '/src/api/index.ts';",
  "import {update,ractions} from '/src/store.ts';",
  "import {AxiosError} from 'axios';",
  "localStorage.setItem('cjs_access_token','test-token');",
  "update(s=>({...s,user:{id:'recruiter',role:'recruiter',name:'Recruiter'}}));",
  "ractions.fetchQuota=async()=>{}; ractions.fetchCompanyProfile=async()=>{};",
  "categoriesApi.getCategories=async()=>[{id:1,name:'Test category'}];",
  "const date = new Date(Date.now()+86400000);",
  "const iso = hour=>new Date(date.getFullYear(),date.getMonth(),date.getDate(),hour).toISOString();",
  "const mode = new URLSearchParams(location.search).get('mode') ?? 'editable';",
  "const job={id:10,title:'Deadline form fixture',description:'Complete this project by the agreed deadline.',address:'Online',isRemote:true,categoryId:1,salary:1000000,salaryType:'Project',jobType:'ProjectDeadline',status:'Open',totalApplications:mode==='editable'?0:1,managerModerationStatus:mode==='restricted'?4:2,vacancies:2,createdAtUtc:new Date().toISOString(),expiredAtUtc:iso(10),deadline:iso(12),shifts:[],recurringShifts:[],candidateCriteria:[]};",
  "recruitersApi.getJobManageDetail=async()=>job;",
  "window.deadlineRequests=[];",
  "window.originalDeadlines = [job.expiredAtUtc, job.deadline];",
  "recruitersApi.updateJob=async(id,payload)=>{",
  "  window.deadlineRequests.push(payload);",
  "  if(mode==='restricted') return job;",
  "  if(window.deadlineRequests.length===1) throw new AxiosError('late update',undefined,undefined,undefined,{status:400,data:{Errors:{ExpiredAtUtc:['Job expiration time must be in the future.'],Deadline:['Project deadline must be in the future.']}}});",
  "  if(window.deadlineRequests.length===2) throw new AxiosError('offer conflict',undefined,undefined,undefined,{status:409,data:{Code:4021}});",
  "  return job;",
  "};",
  "createRoot(document.getElementById('root')).render(React.createElement(JobForm,{id:10}));",
].join("\n")

test("recruiter can correct both elapsed deadlines and retry from the same form", {
  skip: process.env.CAMPUSJOB_PROJECT_DEADLINE_FORM_UI_TEST !== "1" || !existsSync(chrome),
  timeout: 60000,
}, async () => {
  const cacheDir = mkdtempSync(join(tmpdir(), "campusjob-deadline-form-ui-"))
  const server = await createServer({
    root: fileURLToPath(new URL("..", import.meta.url)), cacheDir, configFile: false, envDir: false,
    server: { host: "127.0.0.1", port: 0 },
    plugins: [react(), {
      name: "project-deadline-form-fixture", enforce: "pre",
      resolveId(source) { if (source === entry) return entry },
      load(id) { if (id === entry) return fixture },
      configureServer(vite) {
        vite.middlewares.use(async (req, res, next) => {
          if (req.url.split("?")[0] !== "/__project_deadline_form_test") return next()
          res.setHeader("Content-Type", "text/html")
          res.end(await vite.transformIndexHtml(req.url,
            '<div id="root"></div><script type="module" src="' + entry + '"></script>'))
        })
      },
    }],
  })
  let browser
  try {
    await server.listen()
    browser = await puppeteer.launch({ executablePath: chrome, headless: true })
    const errors = []
    const formUrl = "http://127.0.0.1:" + server.httpServer.address().port + "/__project_deadline_form_test"
    const openForm = async mode => {
      const tab = await browser.newPage()
      await tab.emulateTimezone("Asia/Ho_Chi_Minh")
      tab.on("pageerror", error => errors.push(String(error)))
      await tab.goto(formUrl + "?mode=" + mode)
      return tab
    }
    let page = await openForm("editable")

    const recruitmentDate = 'input[aria-label="Ngày đóng nhận hồ sơ"]'
    const recruitmentTime = 'input[aria-label="Giờ chót nhận hồ sơ"]'
    const deliveryTime = 'input[aria-label="Giờ chót bàn giao"]'
    const recruitmentError = "#job-recruitment-deadline-error"
    const deliveryError = "#job-project-deadline-error"
    const setInput = (selector, value) => page.$eval(selector, (input, nextValue) => {
      Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, "value").set.call(input, nextValue)
      input.dispatchEvent(new Event("input", { bubbles: true }))
      input.dispatchEvent(new Event("change", { bubbles: true }))
    }, value)
    const submit = () => page.$eval(recruitmentTime, input => input.form.requestSubmit())

    await page.waitForSelector(deliveryTime)
    const deadlineFields = [recruitmentDate, recruitmentTime, 'input[aria-label="Ngày bàn giao"]', deliveryTime]
    const checkDeadlineLock = async locked => {
      for (const selector of deadlineFields) {
        assert.equal(await page.$eval(selector, input => input.matches(":disabled")), locked, selector)
      }
    }
    await checkDeadlineLock(false)
    const originalDate = await page.$eval(recruitmentDate, input => input.value)
    const beyondLifetime = await page.evaluate(() => {
      const date = new Date()
      date.setDate(date.getDate() + 61)
      return date.toLocaleDateString("sv-SE")
    })
    await setInput(recruitmentDate, beyondLifetime)
    await submit()
    await page.waitForFunction(selector => document.querySelector(selector)?.textContent.includes("60 ngày"), { timeout: 5000 }, recruitmentError)
    assert.equal(await page.evaluate(() => window.deadlineRequests.length), 0)

    await setInput(recruitmentDate, originalDate)
    for (const invalidTime of ["12:00", "14:00"]) {
      await setInput(recruitmentTime, invalidTime)
      await submit()
      await page.waitForSelector(recruitmentError)
      assert.match(await page.$eval(recruitmentError, p => p.textContent), /phải trước hạn hoàn thành bàn giao/)
      assert.equal(await page.evaluate(() => window.deadlineRequests.length), 0)
    }

    await setInput(recruitmentTime, "10:00")
    await submit()
    await page.waitForSelector(deliveryError)
    assert.match(await page.$eval(recruitmentError, p => p.textContent), /đã qua trong lúc lưu/)
    assert.match(await page.$eval(deliveryError, p => p.textContent), /đã qua trong lúc lưu/)
    assert.equal(await page.$eval(recruitmentTime, input => input.value), "10:00")
    assert.equal(await page.$eval(deliveryTime, input => input.value), "12:00")

    await setInput(deliveryTime, "15:00")
    await page.waitForSelector(deliveryError, { hidden: true })
    assert.ok(await page.$(recruitmentError))
    await setInput(recruitmentTime, "11:00")
    await submit()
    await page.waitForSelector(deliveryError)
    assert.match(await page.$eval(deliveryError, p => p.textContent), /lời mời nhận việc đang chờ/)
    assert.equal(await page.$(recruitmentError), null)

    await setInput(deliveryTime, "16:00")
    await submit()
    await page.waitForFunction(() => location.pathname === "/r/job/10")
    assert.equal(await page.evaluate(() => window.deadlineRequests.length), 3)

    // With applicants, a manager's change request only unlocks descriptive fields.
    page = await openForm("restricted")
    await page.waitForSelector(deliveryTime)
    await checkDeadlineLock(true)
    const title = 'input[placeholder="Nhập tiêu đề công việc..."]'
    assert.equal(await page.$eval(title, input => input.matches(":disabled")), false)
    await setInput(title, "Updated project title")
    await submit()
    await page.waitForFunction(() => location.pathname === "/r/job/10")
    const [saved] = await page.evaluate(() => window.deadlineRequests)
    assert.equal(saved.title, "Updated project title")
    assert.deepEqual([saved.expiredAtUtc, saved.deadline], await page.evaluate(() => window.originalDeadlines))

    page = await openForm("locked")
    await page.waitForFunction(() => document.body.textContent.includes("Tin tuyển dụng đã khóa chỉnh sửa"))
    await checkDeadlineLock(true)
    assert.equal(await page.$eval(title, input => input.matches(":disabled")), true)
    await submit()
    assert.equal(await page.evaluate(() => window.deadlineRequests.length), 0)
    assert.deepEqual(errors, [])
  } finally {
    await browser?.close()
    await server.close()
    rmSync(cacheDir, { recursive: true, force: true })
  }
})
