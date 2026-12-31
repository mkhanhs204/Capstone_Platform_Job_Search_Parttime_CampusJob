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

test("offer modal shows the three pair choices, saves the reminder and survives a failing pair lookup", {
  skip: process.env.CAMPUSJOB_OFFER_UI_TEST !== "1" || !existsSync(chrome),
  timeout: 90000,
}, async () => {
  const cacheDir = mkdtempSync(join(tmpdir(), "campusjob-pair-ui-"))
  const entry = "/__pair_ui_entry.js"
  const server = await createServer({
    root: fileURLToPath(new URL("..", import.meta.url)),
    configFile: false,
    envDir: false,
    cacheDir,
    server: { host: "127.0.0.1", port: 0 },
    plugins: [react(), {
      name: "pair-ui-fixture",
      enforce: "pre",
      resolveId(source) { if (source === entry) return entry },
      load(id) {
        if (id !== entry) return
        return `
          import React from 'react';
          import { createRoot } from 'react-dom/client';
          import Applications from '/src/pages/seeker/Applications.tsx';
          import { update } from '/src/store.ts';
          import { apiClient } from '/src/api/client.ts';
          import { AxiosError } from 'axios';

          localStorage.setItem('cjs_access_token', 'fixture-token');
          update(s => ({
            ...s,
            user: { id: 'owner', role: 'seeker', name: 'Owner', email: 'owner@example.test', phone: '' }
          }));

          const deadline = '2099-12-31T00:00:00Z';
          const nowServer = '2099-12-30T12:00:00Z';
          const offer = (applicationId, jobTitle) => ({
            applicationId, jobId: applicationId, jobTimeSlotId: applicationId * 10, jobType: 1,
            jobTitle, companyName: 'Quan Thu', workDate: '2099-12-31', startTime: '14:00:00', endTime: '18:00:00',
            salary: 35000, status: 'OFFERED', offeredAtUtc: '2099-12-30T10:00:00Z', serverTimeUtc: nowServer,
            offerExpiresAtUtc: deadline, effectiveDeadlineUtc: deadline, respondedAtUtc: null, confirmedAtUtc: null,
            hasValidOfferTerms: true, isExpired: false, hasConfirmedShiftConflict: false,
            canConfirm: true, canDecline: true, isRemote: false, salaryType: 'HOURLY'
          });
          const inbox = [offer(11, 'Ca Hai Cho Ca Mot'), offer(12, 'Ca Hai Loi Tra Cuu'), offer(13, 'Ca Hai Qua Gio Di'), offer(14, 'Ca Hai Mat Ca Mot')];
          const pair = (leaveAtUtc) => ({
            pairId: 1, situation: 'SECOND_OFFER_FIRST_PENDING', otherApplicationId: 5, otherJobTitle: 'Ca Mot Buoi Sang',
            otherCompanyName: 'Quan Thu', otherStatus: 'PENDING', otherDeadlineUtc: null, leaveAtUtc,
            reminderEnabled: false, restMinutes: 15, travelMin: 10, travelFits: true, isPrimary: false
          });

          window.ui = { calls: [] };
          apiClient.defaults.adapter = async config => {
            const url = config.url || '';
            const method = (config.method || 'get').toLowerCase();
            window.ui.calls.push({ url, method, data: config.data ? JSON.parse(config.data) : null });
            const response = (data, status = 200) => ({ data, config, status, statusText: String(status), headers: {} });

            if (url.includes('/saved-jobs') || url.includes('/my-applications')) {
              return response({ items: [], pageNumber: 1, pageSize: 10, totalCount: 0, totalPages: 0 });
            }
            if (url.includes('/offers/my-offers')) {
              return response({ items: inbox, pageNumber: 1, pageSize: 10, totalCount: inbox.length, totalPages: 1 });
            }
            if (url === '/offers/11/pair-context') {
              return response({ applicationId: 11, role: 'SECONDARY', effectiveDeadlineUtc: deadline, pairs: [pair(null)] });
            }
            if (url === '/offers/13/pair-context') {
              const past = '2020-01-01T00:00:00Z';
              return response({ applicationId: 13, role: 'SECONDARY', effectiveDeadlineUtc: past, pairs: [pair(past)] });
            }
            if (url === '/offers/14/pair-context') {
              return response({ applicationId: 14, role: 'SECONDARY', effectiveDeadlineUtc: deadline,
                pairs: [{ ...pair(null), situation: 'FIRST_ENDED', otherStatus: 'REJECTED' }] });
            }
            if (url === '/offers/12/pair-context') {
              throw new AxiosError('Not found', undefined, config, undefined, response({}, 404));
            }
            if (url === '/offers/11/reminder') return response({ pairId: 1, enabled: true, leaveAtUtc: null });
            const detail = /^\\/offers\\/(\\d+)$/.exec(url);
            if (detail) {
              const item = inbox.find(x => x.applicationId === Number(detail[1]));
              return response({ ...item, address: 'Cau Giay, Ha Noi',
                impact: { impactVersion: 'a'.repeat(64), affectedApplications: [], blockingConfirmedApplications: [] } });
            }
            return response([]);
          };

          createRoot(document.getElementById('root')).render(React.createElement(Applications, { initialTab: 'offers', notificationApplicationId: Number(new URLSearchParams(location.search).get('applicationId')) }));
        `
      },
      configureServer(vite) {
        vite.middlewares.use(async (req, res, next) => {
          if (req.url?.split("?")[0] !== "/__pair_ui_test") return next()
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
    page.on("pageerror", err => errors.push(String(err)))
    const root = "http://127.0.0.1:" + server.httpServer.address().port + "/__pair_ui_test"
    const modal = '[role="dialog"][aria-label="Chi tiết lời mời nhận ca & Kiểm tra trùng lịch"]'
    const notice = '[data-testid="pair-offer-notice"]'

    await page.goto(root + "?applicationId=11")
    await page.waitForSelector(notice)
    const text = await page.$eval(notice, el => el.innerText)
    for (const part of ["Chờ thêm", "Từ chối ca 2", "Vẫn nhận ca 2", "Nếu ca 1 bị từ chối, bạn vẫn phải đi làm ca 2."]) {
      assert.ok(text.includes(part), part)
    }
    await page.click('[data-testid="pair-remind"]')
    await page.click('[data-testid="pair-wait"]')
    await page.waitForFunction(() => window.ui.calls.some(c => c.method === "put"))
    const put = await page.evaluate(() => window.ui.calls.find(c => c.method === "put"))
    assert.deepEqual([put.url, put.data], ["/offers/11/reminder", { enabled: true }])

    await page.goto(root + "?applicationId=13")
    await page.waitForSelector(notice)
    assert.match(await page.$eval(notice, el => el.innerText), /Đã qua giờ cần xuất phát/)

    await page.goto(root + "?applicationId=12")
    await page.waitForFunction(sel => document.querySelector(sel)?.innerText.includes("Xác nhận nhận ca"), {}, modal)
    await page.waitForFunction(() => window.ui.calls.some(c => c.url === "/offers/12/pair-context"))
    assert.equal(await page.$(notice), null)
    assert.match(await page.$eval(modal, el => el.innerText), /Từ chối lời mời/)

    // Ca 1 không thành: tính lại đường của ca đang giữ, đúng ngày, không nhảy sang tìm ca 2.
    await page.goto(root + "?applicationId=14")
    await page.waitForSelector(notice)
    await page.evaluate(() => [...document.querySelectorAll("button")].find((el) => el.textContent.includes("Tính lại hành trình")).click())
    await page.waitForFunction(() => window.location.search.includes("journeyJob=14"))
    const replan = new URL(page.url()).searchParams
    assert.equal(replan.get("journeyShift"), "slot:140")
    assert.equal(replan.get("journeyDate"), "2099-12-31")
    assert.equal(replan.get("journeyStep"), null)

    assert.deepEqual(errors, [])
    await page.close()
  } finally {
    await browser?.close()
    await server.close()
    const target = resolve(cacheDir)
    if (target.startsWith(resolve(tmpdir()) + "\\") && target.includes("campusjob-pair-ui-")) {
      rmSync(target, { recursive: true, force: true })
    }
  }
})
