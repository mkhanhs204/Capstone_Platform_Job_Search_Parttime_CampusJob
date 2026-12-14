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

test("offer modal reloads on 3030, clears stale consent, confirms clean impact, and handles decline/expired regressions", {
  skip: process.env.CAMPUSJOB_OFFER_UI_TEST !== "1" || !existsSync(chrome),
  timeout: 90000,
}, async () => {
  const cacheDir = mkdtempSync(join(tmpdir(), "campusjob-offer-ui-"))
  const entry = "/__offer_ui_entry.js"
  const server = await createServer({
    root: fileURLToPath(new URL("..", import.meta.url)),
    configFile: false,
    envDir: false,
    cacheDir,
    server: { host: "127.0.0.1", port: 0 },
    plugins: [react(), {
      name: "offer-ui-fixture",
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

          const futureDeadline = '2099-12-31T00:00:00Z';
          const pastDeadline = '2020-01-01T00:00:00Z';
          const nowServer = '2099-12-30T12:00:00Z';

          const v101Old = 'a'.repeat(64);
          const v101New = 'b'.repeat(64);
          const v201Old = 'c'.repeat(64);
          const v201New = 'd'.repeat(64);
          const v301 = 'e'.repeat(64);

          const conflictB = {
            applicationId: 902, jobId: 2, jobTimeSlotId: 20, jobType: 1,
            jobTitle: 'Offer B Het Han', companyName: 'Tra Sua B',
            workDate: '2099-12-31', startTime: '08:00:00', endTime: '12:00:00',
            status: 'OFFERED', resultingStatus: 'CANCELLED_CONFLICT', isRemote: false, salaryType: 'HOURLY'
          };
          const pendingC = {
            applicationId: 903, jobId: 3, jobTimeSlotId: 30, jobType: 1,
            jobTitle: 'Don C Con Hieu Luc', companyName: 'Tiem Banh C',
            workDate: '2099-12-31', startTime: '08:00:00', endTime: '12:00:00',
            status: 'PENDING', resultingStatus: 'WITHDRAWN', isRemote: false, salaryType: 'HOURLY'
          };

          const inbox = [
            {
              applicationId: 101, jobId: 1, jobTimeSlotId: 10, jobType: 1,
              jobTitle: 'Offer A Chi Con Minh No', companyName: 'Quan Ca Phe A',
              workDate: '2099-12-31', startTime: '08:00:00', endTime: '12:00:00',
              salary: 35000, status: 'OFFERED', offeredAtUtc: '2099-12-30T10:00:00Z',
              offerExpiresAtUtc: futureDeadline, effectiveDeadlineUtc: futureDeadline,
              respondedAtUtc: null, confirmedAtUtc: null,
              hasValidOfferTerms: true, isExpired: false, hasConfirmedShiftConflict: false,
              canConfirm: true, canDecline: true, isRemote: false, salaryType: 'HOURLY'
            },
            {
              applicationId: 201, jobId: 4, jobTimeSlotId: 40, jobType: 1,
              jobTitle: 'Offer D Van Con Pending C', companyName: 'Quan Com D',
              workDate: '2099-12-31', startTime: '08:00:00', endTime: '12:00:00',
              salary: 32000, status: 'OFFERED', offeredAtUtc: '2099-12-30T10:00:00Z',
              offerExpiresAtUtc: futureDeadline, effectiveDeadlineUtc: futureDeadline,
              respondedAtUtc: null, confirmedAtUtc: null,
              hasValidOfferTerms: true, isExpired: false, hasConfirmedShiftConflict: false,
              canConfirm: true, canDecline: true, isRemote: false, salaryType: 'HOURLY'
            },
            {
              applicationId: 301, jobId: 5, jobTimeSlotId: 50, jobType: 1,
              jobTitle: 'Offer E Tu Choi', companyName: 'Studio E',
              workDate: '2099-12-31', startTime: '14:00:00', endTime: '18:00:00',
              salary: 40000, status: 'OFFERED', offeredAtUtc: '2099-12-30T10:00:00Z',
              offerExpiresAtUtc: futureDeadline, effectiveDeadlineUtc: futureDeadline,
              respondedAtUtc: null, confirmedAtUtc: null,
              hasValidOfferTerms: true, isExpired: false, hasConfirmedShiftConflict: false,
              canConfirm: true, canDecline: true, isRemote: false, salaryType: 'HOURLY'
            },
            {
              applicationId: 401, jobId: 6, jobTimeSlotId: 60, jobType: 1,
              jobTitle: 'Offer F Da Het Han', companyName: 'Kho F',
              workDate: '2020-01-02', startTime: '08:00:00', endTime: '12:00:00',
              salary: 30000, status: 'OFFERED', offeredAtUtc: '2019-12-31T10:00:00Z',
              offerExpiresAtUtc: pastDeadline, effectiveDeadlineUtc: pastDeadline,
              respondedAtUtc: null, confirmedAtUtc: null,
              hasValidOfferTerms: true, isExpired: true, hasConfirmedShiftConflict: false,
              canConfirm: false, canDecline: false, isRemote: false, salaryType: 'HOURLY'
            }
          ];

          const phase = { 101: 'initial', 201: 'initial' };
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
            if (url === '/offers/101') {
              const item = inbox[0];
              const isNew = phase[101] === 'reloaded';
              return response({
                ...item,
                address: 'Cau Giay, Ha Noi',
                serverTimeUtc: nowServer,
                impact: {
                  impactVersion: isNew ? v101New : v101Old,
                  affectedApplications: isNew ? [] : [conflictB],
                  blockingConfirmedApplications: []
                }
              });
            }
            if (url === '/offers/201') {
              const item = inbox[1];
              const isNew = phase[201] === 'reloaded';
              return response({
                ...item,
                address: 'Dong Da, Ha Noi',
                serverTimeUtc: nowServer,
                impact: {
                  impactVersion: isNew ? v201New : v201Old,
                  affectedApplications: isNew ? [pendingC] : [conflictB, pendingC],
                  blockingConfirmedApplications: []
                }
              });
            }
            if (url === '/offers/301') {
              const refreshed = window.ui.calls.filter(c => c.url === url).length > 1;
              if (refreshed) Object.assign(inbox[2], {
                canConfirm: false, confirmBlockedReason: 'JOB_EXPIRED', serverTimeUtc: '2099-12-30T12:00:02Z'
              });
              return response({
                ...inbox[2],
                address: 'Thanh Xuan, Ha Noi',
                recruitmentExpiresAtUtc: '2099-12-30T12:00:02Z',
                serverTimeUtc: inbox[2].serverTimeUtc || nowServer,
                impact: { impactVersion: v301, affectedApplications: [], blockingConfirmedApplications: [] }
              });
            }
            if (url === '/offers/401') {
              return response({
                ...inbox[3],
                address: 'Ha Dong, Ha Noi',
                serverTimeUtc: '2020-01-01T00:05:00Z',
                impact: { impactVersion: 'f'.repeat(64), affectedApplications: [], blockingConfirmedApplications: [] }
              });
            }
            if (url === '/offers/101/confirm') {
              const body = JSON.parse(config.data);
              if (body.impactVersion === v101Old) {
                phase[101] = 'reloaded';
                throw new AxiosError('Conflict', undefined, config, undefined, response({ code: 3030, message: 'Offer impact changed' }, 409));
              }
              inbox[0].status = 'CONFIRMED'; inbox[0].canConfirm = false; inbox[0].canDecline = false;
              return response({ applicationId: 101, status: 'CONFIRMED', respondedAtUtc: nowServer, confirmedAtUtc: nowServer, isReplay: false, affectedApplicationIds: [] });
            }
            if (url === '/offers/201/confirm') {
              const body = JSON.parse(config.data);
              if (body.impactVersion === v201Old) {
                phase[201] = 'reloaded';
                throw new AxiosError('Conflict', undefined, config, undefined, response({ code: 3030, message: 'Offer impact changed' }, 409));
              }
              inbox[1].status = 'CONFIRMED'; inbox[1].canConfirm = false; inbox[1].canDecline = false;
              return response({ applicationId: 201, status: 'CONFIRMED', respondedAtUtc: nowServer, confirmedAtUtc: nowServer, isReplay: false, affectedApplicationIds: [903] });
            }
            if (url === '/offers/301/decline') {
              inbox[2].status = 'DECLINED'; inbox[2].canConfirm = false; inbox[2].canDecline = false;
              return response({ applicationId: 301, status: 'DECLINED', respondedAtUtc: nowServer, confirmedAtUtc: null, isReplay: false, affectedApplicationIds: [] });
            }
            return response([]);
          };

          createRoot(document.getElementById('root')).render(React.createElement(Applications, { initialTab: 'offers', notificationApplicationId: Number(new URLSearchParams(location.search).get('applicationId')) }));
        `
      },
      configureServer(vite) {
        vite.middlewares.use(async (req, res, next) => {
          if (req.url?.split("?")[0] !== "/__offer_ui_test") return next()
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
    const root = "http://127.0.0.1:" + server.httpServer.address().port + "/__offer_ui_test"
    const modal = '[role="dialog"][aria-label="Chi tiết lời mời nhận ca & Kiểm tra trùng lịch"]'

    const openOfferCard = async (title) => {
      await page.waitForFunction(title => document.body.innerText.includes(title), {}, title)
      await page.evaluate(title => {
        const cards = [...document.querySelectorAll('li')];
        const card = cards.find(el => el.textContent?.includes(title));
        const btn = [...card.querySelectorAll('button')].find(b => b.textContent?.includes('lời mời'));
        btn.click();
      }, title)
      await page.waitForSelector(modal)
    }

    const clickModalBtn = async (text) => {
      await page.waitForFunction((sel, text) => {
        const rootEl = document.querySelector(sel)
        return rootEl && [...rootEl.querySelectorAll('button')].some(b => b.textContent.trim().includes(text) && !b.disabled)
      }, {}, modal, text)
      await page.evaluate((sel, text) => {
        const rootEl = document.querySelector(sel)
        const btn = [...rootEl.querySelectorAll('button')].find(b => b.textContent.trim().includes(text) && !b.disabled)
        btn.click()
      }, modal, text)
    }

    await page.emulateTimezone("America/New_York")
    await page.goto(root + "?applicationId=101")
    await page.waitForSelector(modal)
    assert.equal(await page.evaluate(() => location.pathname + location.search), "/applications?tab=offers")
    await page.goto(root)

    // Scenario A: 101 receives 3030, reloads with 0 remaining conflicts, allows confirm without checkbox
    await openOfferCard('Offer A Chi Con Minh No')
    await page.waitForFunction((sel) => document.querySelector(sel)?.textContent.includes('Offer B Het Han'), {}, modal)
    assert.match(await page.$eval(modal, el => el.textContent), /Hạn phản hồi:\s*07:00 · 31\/12\/2099/)
    await page.click(modal + ' input[type="checkbox"]')
    await clickModalBtn('Xác nhận nhận ca')
    await page.waitForFunction((sel) => {
      const text = document.querySelector(sel)?.textContent || ''
      return text.includes('Danh sách đơn trùng lịch vừa được cập nhật mới nhất') && !text.includes('Offer B Het Han')
    }, {}, modal)
    assert.equal(await page.$(modal + ' input[type="checkbox"]'), null)
    await clickModalBtn('Xác nhận nhận ca')
    await page.waitForFunction(() => document.body.textContent.includes('Đã xác nhận nhận ca làm việc thành công!'))

    // Scenario B: 201 receives 3030, B is removed but C stays -> old consent checkbox is cleared, requires re-check
    await openOfferCard('Offer D Van Con Pending C')
    await page.waitForFunction((sel) => {
      const t = document.querySelector(sel)?.textContent || ''
      return t.includes('Offer B Het Han') && t.includes('Don C Con Hieu Luc')
    }, {}, modal)
    await page.click(modal + ' input[type="checkbox"]')
    await clickModalBtn('Xác nhận nhận ca')
    await page.waitForFunction((sel) => {
      const t = document.querySelector(sel)?.textContent || ''
      return t.includes('Danh sách đơn trùng lịch vừa được cập nhật mới nhất') && !t.includes('Offer B Het Han') && t.includes('Don C Con Hieu Luc')
    }, {}, modal)
    assert.equal(await page.$eval(modal + ' input[type="checkbox"]', el => el.checked), false)
    await clickModalBtn('Xác nhận nhận ca')
    await page.waitForFunction((sel) => document.querySelector(sel)?.textContent.includes('Vui lòng tích chọn đồng ý tự động rút/hủy 1 đơn trùng lịch'), {}, modal)
    await page.click(modal + ' input[type="checkbox"]')
    await clickModalBtn('Xác nhận nhận ca')
    await page.waitForFunction(() => document.body.textContent.includes('Hệ thống đã tự động đóng 1 đơn/lời mời trùng khung giờ.'))

    // Scenario C: Decline & Expired regression
    await openOfferCard('Offer E Tu Choi')
    await page.waitForFunction(sel => document.querySelector(sel)?.innerText.includes('trước khi tin hết hạn tuyển'), {}, modal)
    await page.waitForFunction(sel => document.querySelector(sel)?.innerText.includes('Tin đã hết hạn tuyển')
      && window.ui.calls.filter(c => c.url === '/offers/301').length === 2, {}, modal)
    const blocked = await page.$eval(modal, el => el.innerText)
    assert.match(blocked, /vẫn có thể từ chối trước/)
    assert.doesNotMatch(blocked, /Xác nhận nhận ca|Không có đơn ứng tuyển đang chờ/)
    assert.ok(await page.evaluate(() => [...document.querySelectorAll('li')].some(el =>
      el.innerText.includes('Offer E Tu Choi') && el.innerText.includes('Tin đã hết hạn tuyển'))))
    await clickModalBtn('Từ chối lời mời')
    await clickModalBtn('Xác nhận từ chối')
    await page.waitForFunction(() => document.body.textContent.includes('Đã từ chối lời mời nhận ca làm việc.'))

    await openOfferCard('Offer F Da Het Han')
    await page.waitForFunction((sel) => document.querySelector(sel)?.textContent.includes('Lời mời nhận ca đã hết thời hạn phản hồi'), {}, modal)
    const actionBtns = await page.evaluate((sel) => [...document.querySelectorAll(sel + ' button')].map(b => b.textContent.trim()), modal)
    assert.equal(actionBtns.some(t => t.includes('Xác nhận nhận ca') || t.includes('Từ chối lời mời')), false)

    assert.deepEqual(errors, [])
    await page.close()
  } finally {
    await browser?.close()
    await server.close()
    const target = resolve(cacheDir)
    if (target.startsWith(resolve(tmpdir()) + "\\") && target.includes("campusjob-offer-ui-")) {
      rmSync(target, { recursive: true, force: true })
    }
  }
})
