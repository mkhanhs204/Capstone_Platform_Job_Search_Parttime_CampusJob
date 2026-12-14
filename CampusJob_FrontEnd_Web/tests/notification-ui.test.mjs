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
// Opt in to browser tests. The harness uses real React components, store and service,
// but controlled API/transport responses; it never logs in or writes to a working DB.
test("notification UI: four roles, unread page, failed reads, replay and account isolation", {
  skip: process.env.CAMPUSJOB_NOTIFICATION_UI_TEST !== "1" || !existsSync(chrome), timeout: 60000,
}, async () => {
  const entry = "/__notification_test_entry.js"
  const hub = "\0notification-test-hub"
  const cacheDir = mkdtempSync(join(tmpdir(), "campusjob-notification-ui-"))
  const server = await createServer({
    root: fileURLToPath(new URL("..", import.meta.url)), configFile: false, envDir: false,
    cacheDir, resolve: { alias: { "@microsoft/signalr": hub } },
    optimizeDeps: { exclude: ["@microsoft/signalr"] },
    server: { host: "127.0.0.1", port: 0 },
    plugins: [react(), {
      name: "notification-browser-fixture",
      enforce: "pre",
      resolveId(source, importer) {
        if (source === hub) return hub
        if (source === "@microsoft/signalr" && importer?.includes("realtimeNotifications")) return hub
        if (source === entry) return entry
      },
      load(id) {
        if (id === hub) return `
          export const HttpTransportType = { WebSockets:1, LongPolling:4 }, LogLevel = { Warning:3 }, HubConnectionState = { Disconnected:'Disconnected' };
          export class HubConnectionBuilder {
            withUrl(){return this} withAutomaticReconnect(){return this} configureLogging(){return this}
            build(){const c={state:'Disconnected', on(_,f){this.receive=f}, onreconnected(f){this.reconnected=f}, async start(){this.state='Connected'}, async stop(){this.state='Disconnected'}}; window.testHubs??=[]; window.testHubs.push(c); return c}
          }`
        if (id === entry) return `
          import React from 'react';
          import {createRoot} from 'react-dom/client';
          import Notifications from '/src/pages/seeker/Notifications.tsx';
          import {RealtimeNotificationToast} from '/src/components/RealtimeNotificationToast.tsx';
          import {update,actions} from '/src/store.ts';
          import {apiClient} from '/src/api/client.ts';
          import {initRealtimeNotifications,stopRealtimeNotifications} from '/src/services/realtimeNotifications.ts';
          import {notificationTarget} from '/src/utils/notificationTarget.ts';
          import ManagerJobs from '/src/pages/manager/Jobs.tsx';
          window.target=notificationTarget;
          window.testItems=[{id:100,title:'Newest read',content:'Read notice',isRead:true,createdAtUtc:'2026-11-10T08:00:00Z'}];
          window.testUnread=[{id:1,title:'Older unread',content:'Older notice',isRead:false,createdAtUtc:'2026-11-01T08:00:00Z'}];
          window.testCount=75; window.testFailRead=false; window.toastEvents=0;
          window.addEventListener('cjs-notification-received',()=>window.toastEvents++);
          apiClient.defaults.adapter=async config=>{
            let data={}; const url=config.url;
            if (url==='/moderation/jobs') {
              data={items:config.params?.jobId===91 ? [{id:91, title:'Test moderation 91', jobType:1,
                companyName:'Test company',categoryName:'Test',address:'Hanoi',description:'Test',
                status:'OPEN',aiModerationStatus:'FLAGGED',managerModerationStatus:'PENDING',
                createdAtUtc:'2026-12-14T09:00:00Z'}] : []};
            }
            if(url.endsWith('/unread-count')) data={unreadCount:window.testCount};
            else if(url.endsWith('/mark-read')) {
              if(window.testFailRead) throw new Error('offline');
              const id=Number(url.split('/').at(-2)); window.testUnread=window.testUnread.filter(n=>n.id!==id); window.testCount--;
            } else if(url.endsWith('/mark-all-read')) {window.testUnread=[];window.testCount=0}
            else if(url==='/Notifications') data={items:config.params.isRead===false?window.testUnread:window.testItems,totalCount:window.testCount};
            return {data,status:200,statusText:'OK',headers:{},config};
          };
          window.switchAccount=async (id,role='seeker')=>{
            localStorage.setItem('cjs_access_token','test-'+id);
            update(s=>({...s,user:{id,role,name:id,email:id+'@test.local',phone:'',school:'',major:'',year:''}}));
            initRealtimeNotifications(id); await actions.fetchNotifications();
          };
          window.testActions=actions; window.stopTest=stopRealtimeNotifications;
          const root=createRoot(document.getElementById('root'));
          window.renderManager=jobId=>root.render(React.createElement(ManagerJobs,{notificationJobId:jobId}));
          root.render(React.createElement(React.Fragment,null,React.createElement(Notifications),React.createElement(RealtimeNotificationToast)));
          await window.switchAccount('a'); window.testReady=true;
        `
      },
      configureServer(vite) {
        vite.middlewares.use(async (req,res,next) => {
          if (req.url?.split("?")[0] !== "/__notification_test") return next()
          res.setHeader("Content-Type","text/html")
          res.end(await vite.transformIndexHtml(req.url, `<div id="root"></div><script type="module" src="${entry}"></script>`))
        })
      },
    }],
  })
  let browser
  try {
    await server.listen()
    const address = server.httpServer.address()
    browser = await puppeteer.launch({executablePath:chrome,headless:true,args:["--disable-dev-shm-usage"]})
    const page = await browser.newPage()
    const errors=[]; page.on("pageerror",error=>errors.push(error.message))
    await page.goto(`http://127.0.0.1:${address.port}/__notification_test`)
    try { await page.waitForFunction(()=>window.testReady,{timeout:10000}) }
    catch(error) { throw new Error(`Fixture did not initialize: ${errors.join('; ')}`,{cause:error}) }
    await page.waitForFunction(()=>document.body.textContent.includes('Bạn có 75 thông báo chưa đọc'))
    for (const [role,width] of [["seeker",390],["recruiter",768],["manager",1440],["admin",1440]]) {
      await page.setViewport({width,height:950})
      await page.evaluate(role=>window.switchAccount(role,role),role)
      await page.waitForFunction(()=>document.body.textContent.includes('Bạn có 75 thông báo chưa đọc'))
    }
    const clickText = text => page.evaluate(text=>[...document.querySelectorAll('button')].find(b=>b.textContent.trim()===text)?.click(),text)
    await clickText("Chưa đọc")
    await page.waitForFunction(()=>document.body.textContent.includes('Older unread')&&!document.body.textContent.includes('Newest read'))
    await page.evaluate(()=>window.testFailRead=true)
    await clickText("Đánh dấu đã đọc")
    assert.equal(await page.evaluate(()=>document.body.textContent.includes('Older unread')),true)
    await page.evaluate(()=>window.testFailRead=false)
    await clickText("Đánh dấu đã đọc")
    await page.waitForFunction(()=>document.body.textContent.includes('Bạn có 74 thông báo chưa đọc')&&!document.body.textContent.includes('Older unread'))
    const emit = (id,title) => page.evaluate(({id,title})=>window.testHubs.at(-1).receive({id,eventId:'notification:'+id,title,message:'Test event',timestamp:'2026-11-10T08:00:00Z'}),{id,title})
    await emit(42,"Private A"); await emit(42,"Private A")
    await page.waitForSelector('aside[aria-label="Thông báo mới nhận"]')
    assert.equal(await page.evaluate(()=>window.toastEvents),1)
    await clickText("Bỏ qua")
    await emit(43,"Next toast")
    await page.waitForFunction(()=>document.querySelector('aside[aria-label="Thông báo mới nhận"]')?.textContent.includes('Next toast'))
    await new Promise(resolve=>setTimeout(resolve,400))
    assert.equal(await page.$eval('aside[aria-label="Thông báo mới nhận"]',e=>e.textContent.includes('Next toast')),true)
    await page.evaluate(()=>window.switchAccount('b'))
    await page.waitForFunction(()=>!document.querySelector('aside[aria-label="Thông báo mới nhận"]'))
    const target = (role, kind, payload) => page.evaluate((...args) => window.target(...args), role, kind, payload)
    const candidate = { jobId:24, applicationId:118 }
    for (const kind of ["OFFER_CONFIRMED","OFFER_DECLINED","AUTO_WITHDRAWN_CONFLICT","AUTO_CANCELLED_CONFLICT","APPLICATION_WITHDRAWN","JOB_OFFER_EXPIRED"]) {
      assert.equal(await target("recruiter",kind,JSON.stringify(candidate)), "/r/candidate/24/118")
    }
    assert.equal(await target("recruiter","NEW_APPLICATION",candidate), "/r/job/24")
    assert.equal(await target("seeker","JOB_OFFER_EXPIRED",candidate), "/applications?tab=applied&applicationId=118")
    for (const kind of ["APPLICATION_REJECTED", "APPLICATION_NO_SHOW", "SHIFT_COMPLETED", "APPLICATION_COMPLETED"]) {
      assert.equal(await target("seeker", kind, JSON.stringify({ ...candidate, targetUrl: "/job/24" })),
        "/applications?tab=applied&applicationId=118")
      assert.equal(await target("seeker", kind, { jobId: 24, applicationId: -1 }), "/applications?tab=applied")
      assert.equal(await target("recruiter", kind, candidate), "/r/job/24")
    }
    assert.equal(await target("seeker","HIGH_MATCH_JOB_ALERT",{jobId:2}), "/job/2")
    assert.equal(await target("seeker","HIGH_MATCH_JOB_ALERT",{alertMode:"digest",minScore:85,jobIds:[2,3]}), "/jobs?tab=matching&minScore=85&alertJobs=2%2C3")
    for (const targetUrl of ["https://bad.test","//bad.test","/r/job/24","/manager/jobs","/job/../admin"]) {
      assert.equal(await target("seeker","SYSTEM",{targetUrl}), undefined)
    }
    await page.evaluate(()=>window.testHubs.at(-1).receive({id:186,title:'Offer 119',message:'Open me',
      notificationType:'JOB_OFFER_RECEIVED',payload:{jobId:2,applicationId:119}}))
    await page.waitForSelector('aside[aria-label="Thông báo mới nhận"]')
    const previousCount = await page.evaluate(()=>window.testCount)
    await clickText("Xem thông báo")
    await page.waitForFunction(()=>location.pathname+location.search==='/applications?tab=offers&applicationId=119')
    await page.waitForFunction(n=>window.testCount===n-1,{},previousCount)
    await page.evaluate(()=>window.testHubs.at(-1).receive({id:188,title:'Application 119',message:'Outcome',
      notificationType:'APPLICATION_REJECTED',payload:{jobId:2,applicationId:119}}))
    await page.waitForFunction(()=>document.querySelector('aside[aria-label="Thông báo mới nhận"]')?.textContent.includes('Application 119'))
    await clickText("Xem thông báo")
    await page.waitForFunction(()=>location.pathname+location.search==='/applications?tab=applied&applicationId=119')
    assert.equal(await target("manager","JOB_MODERATION",null),"/manager/jobs")
    assert.equal(await target("recruiter","JOB_MODERATION",{jobId:91,status:"CHANGES_REQUESTED"}),"/r/edit/91")
    await page.evaluate(()=>window.switchAccount('mgr','manager'))
    await page.evaluate(()=>window.testHubs.at(-1).receive({id:189,title:'Moderate 91',message:'Review',
      notificationType:'JOB_MODERATION',payload:{jobId:91,status:'PENDING'}}))
    await page.waitForFunction(()=>document.querySelector('aside[aria-label="Thông báo mới nhận"]')?.textContent.includes('Moderate 91'))
    await clickText("Xem thông báo")
    await page.waitForFunction(()=>location.pathname+location.search==='/manager/jobs?jobId=91')
    await page.evaluate(()=>window.renderManager(91))
    await page.waitForFunction(()=>document.body.textContent.includes("Test moderation 91"),{timeout:6000})
    await page.evaluate(()=>window.renderManager(999))
    await page.waitForFunction(()=>document.body.textContent.includes("Tin không còn trong danh sách kiểm duyệt."),{timeout:6000})
    assert.equal(await page.evaluate(()=>document.body.textContent.includes("Test moderation 91")),false)
    await page.evaluate(()=>window.stopTest())
    assert.deepEqual(errors,[])
  } finally {
    await browser?.close()
    await server.close()
    rmSync(cacheDir,{recursive:true,force:true})
  }
})
