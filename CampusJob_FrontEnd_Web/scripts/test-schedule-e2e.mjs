import puppeteer from 'puppeteer-core';
import fs from 'fs';
import path from 'path';

const CHROME_PATH = 'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe';
const FRONTEND_URL = 'http://localhost:8443';
const BACKEND_API = 'http://127.0.0.1:5000';
const SCREENSHOT_DIR = path.resolve('CampusJob_FrontEnd_Web/test-artifacts/screenshots');

if (!fs.existsSync(SCREENSHOT_DIR)) {
  fs.mkdirSync(SCREENSHOT_DIR, { recursive: true });
}

const testResults = {
  scenarios: [],
  summary: { total: 0, passed: 0, failed: 0 },
  startTime: new Date().toISOString(),
  endTime: null,
};

function logStep(name, status, details = {}) {
  console.log(`\n>>> [${status.toUpperCase()}] ${name}`);
  if (details && Object.keys(details).length > 0) {
    console.log('    Details:', JSON.stringify(details, null, 2));
  }
  testResults.scenarios.push({ name, status, details, time: new Date().toISOString() });
  testResults.summary.total++;
  if (status === 'passed') testResults.summary.passed++;
  else testResults.summary.failed++;
}

async function run() {
  console.log('===============================================================');
  console.log('   BẮT ĐẦU AUTOMATED E2E TEST: JOB SEEKER SCHEDULE FLOW        ');
  console.log('===============================================================');

  console.log('\n[INIT] Khởi chạy Chrome browser (1440x960)...');
  const browser = await puppeteer.launch({
    executablePath: CHROME_PATH,
    headless: true,
    defaultViewport: { width: 1440, height: 960 },
    args: ['--no-sandbox', '--disable-setuid-sandbox', '--disable-dev-shm-usage']
  });

  const page = await browser.newPage();

  page.on('console', (msg) => {
    if (msg.type() === 'error') {
      console.log('    [PAGE BROWSER ERROR]:', msg.text());
    }
  });

  try {
    // 1. Đăng nhập thực tế qua UI Form Login
    console.log('\n[STEP 1] Điều hướng đến trang Đăng nhập UI (/#/login)...');
    await page.goto(`${FRONTEND_URL}/#/login`, { waitUntil: 'networkidle0' });

    console.log('          Nhập email: test_seeker@campusjob.vn và mật khẩu...');
    await page.waitForSelector('input[placeholder="Nhập tên đăng nhập hoặc email"]', { timeout: 8000 });
    await page.type('input[placeholder="Nhập tên đăng nhập hoặc email"]', 'test_seeker@campusjob.vn', { delay: 15 });
    await page.type('input[placeholder="Nhập mật khẩu"]', 'Password@123', { delay: 15 });

    console.log('          Click nút Đăng nhập →...');
    await page.click('button[type="submit"]');

    await page.waitForFunction(
      () => window.location.hash !== '#/login',
      { timeout: 10000 }
    );
    console.log('          Đăng nhập thành công! URL hiện tại:', page.url());

    // Dọn dẹp dữ liệu specific busy dates cũ (nếu có) trước khi bắt đầu test suite
    console.log('          Dọn dẹp các ngày bận cũ của tài khoản test nếu có...');
    await page.evaluate(async (backendUrl) => {
      const token = localStorage.getItem('cjs_access_token');
      if (!token) return;
      try {
        const res = await fetch(`${backendUrl}/api/job-seekers/me/schedule`, {
          headers: { Authorization: `Bearer ${token}` }
        });
        if (res.ok) {
          const data = await res.json();
          if (data.specificBusyDates && data.specificBusyDates.length > 0) {
            for (const item of data.specificBusyDates) {
              await fetch(`${backendUrl}/api/job-seekers/me/schedule/specific-busy-dates/${item.id}`, {
                method: 'DELETE',
                headers: { Authorization: `Bearer ${token}` }
              });
            }
          }
        }
      } catch (e) {
        console.error('Lỗi dọn dẹp ngày bận cũ:', e);
      }
    }, BACKEND_API);

    // 2. Điều hướng đến trang Thời khóa biểu & Lịch rảnh (/#/schedule)
    console.log('\n[STEP 2] Điều hướng đến trang Lịch rảnh (/#/schedule)...');
    await page.goto(`${FRONTEND_URL}/#/schedule`, { waitUntil: 'networkidle0' });

    await page.waitForSelector('h1', { timeout: 10000 });
    await page.waitForSelector('table', { timeout: 10000 });
    await new Promise((r) => setTimeout(r, 1000));

    // =========================================================================
    // TC1: Khởi tạo trang & Tải lưới Thời khóa biểu 60 phút (SRS Mục 6.2)
    // =========================================================================
    console.log('\n--- Kiểm tra TC1: Khởi tạo trang & Tải lưới thời khóa biểu 60 phút ---');
    const pageTitle = await page.$eval('h1', (el) => el.innerText.trim());

    const gridInfo = await page.evaluate(() => {
      const headers = Array.from(document.querySelectorAll('table thead th')).map((th) => th.innerText.trim());
      const rows = Array.from(document.querySelectorAll('table tbody tr'));
      const cells = Array.from(document.querySelectorAll('table tbody td button'));
      const freeBadge = Array.from(document.querySelectorAll('span')).find((s) => s.innerText.includes('giờ rảnh / tuần'))?.innerText;
      return {
        headers,
        rowCount: rows.length,
        cellCount: cells.length,
        freeBadge
      };
    });

    const shot1 = path.join(SCREENSHOT_DIR, '01_schedule_initial_load.png');
    await page.screenshot({ path: shot1, fullPage: true });

    if (
      pageTitle.includes('Thời khóa biểu & Lịch rảnh') &&
      gridInfo.rowCount === 16 &&
      gridInfo.cellCount === 112 &&
      gridInfo.headers.includes('T2') &&
      gridInfo.headers.includes('CN') &&
      gridInfo.freeBadge?.includes('giờ rảnh / tuần')
    ) {
      logStep('TC1: Khởi tạo trang & Tải lưới thời khóa biểu 60 phút (7 ngày x 16 ca = 112 ô)', 'passed', {
        pageTitle,
        days: gridInfo.headers.filter((h) => h !== 'KHUNG GIỜ (60P)'),
        hourlySlotsCount: gridInfo.rowCount,
        totalInteractiveCells: gridInfo.cellCount,
        freeHoursBadge: gridInfo.freeBadge,
        screenshot: '01_schedule_initial_load.png'
      });
    } else {
      logStep('TC1: Khởi tạo trang & Tải lưới thời khóa biểu 60 phút', 'failed', {
        pageTitle,
        gridInfo
      });
    }

    // =========================================================================
    // TC2: Tương tác nhấp chọn ô bận thủ công (Click-to-toggle Hourly Cells)
    // =========================================================================
    console.log('\n--- Kiểm tra TC2: Nhấp chọn các ô bận thủ công (mousedown) ---');
    const targetCellTitles = ['T2 07:00', 'T2 08:00', 'T4 13:00'];
    for (const titleSnippet of targetCellTitles) {
      await page.evaluate((snippet) => {
        const buttons = Array.from(document.querySelectorAll('table tbody td button'));
        const cell = buttons.find((b) => b.getAttribute('title')?.includes(snippet));
        if (cell) {
          cell.dispatchEvent(new MouseEvent('mousedown', { bubbles: true, cancelable: true, button: 0 }));
        }
      }, titleSnippet);
      await new Promise((r) => setTimeout(r, 200));
    }

    await new Promise((r) => setTimeout(r, 600));

    const cellsAfterClick = await page.evaluate(() => {
      const busyButtons = Array.from(document.querySelectorAll('table tbody td button')).filter((b) =>
        b.innerText.trim() === 'Bận'
      );
      const freeBadge = Array.from(document.querySelectorAll('span')).find((s) => s.innerText.includes('giờ rảnh / tuần'))?.innerText;
      return {
        busyCount: busyButtons.length,
        freeBadge,
        busyTitles: busyButtons.map((b) => b.getAttribute('title'))
      };
    });

    const shot2 = path.join(SCREENSHOT_DIR, '02_toggle_hourly_cells.png');
    await page.screenshot({ path: shot2, fullPage: true });

    if (cellsAfterClick.busyCount >= 3) {
      logStep('TC2: Nhấp chọn chuyển đổi ô Rảnh -> Bận học thủ công (mousedown)', 'passed', {
        busyCellsCount: cellsAfterClick.busyCount,
        freeHoursBadge: cellsAfterClick.freeBadge,
        busyTitles: cellsAfterClick.busyTitles,
        screenshot: '02_toggle_hourly_cells.png'
      });
    } else {
      logStep('TC2: Nhấp chọn chuyển đổi ô Rảnh -> Bận học thủ công (mousedown)', 'failed', cellsAfterClick);
    }

    // =========================================================================
    // TC3: Sử dụng các bộ Preset chọn nhanh (Quick Presets)
    // =========================================================================
    console.log('\n--- Kiểm tra TC3: Sử dụng các preset chọn nhanh (Bận sáng T2-T6, Rảnh cuối tuần) ---');
    
    // Click "Bận các sáng (T2–T6)"
    await page.evaluate(() => {
      const btns = Array.from(document.querySelectorAll('button'));
      const morningBtn = btns.find((b) => b.innerText.includes('Bận các sáng (T2–T6)'));
      if (morningBtn) morningBtn.click();
    });
    await new Promise((r) => setTimeout(r, 300));

    // Click "Rảnh cuối tuần (T7, CN)"
    await page.evaluate(() => {
      const btns = Array.from(document.querySelectorAll('button'));
      const weekendBtn = btns.find((b) => b.innerText.includes('Rảnh cuối tuần (T7, CN)'));
      if (weekendBtn) weekendBtn.click();
    });
    await new Promise((r) => setTimeout(r, 500));

    const presetResult = await page.evaluate(() => {
      const busyButtons = Array.from(document.querySelectorAll('table tbody td button')).filter((b) =>
        b.innerText.trim() === 'Bận'
      );
      const freeBadge = Array.from(document.querySelectorAll('span')).find((s) => s.innerText.includes('giờ rảnh / tuần'))?.innerText;
      return {
        busyCount: busyButtons.length,
        freeBadge
      };
    });

    const shot3 = path.join(SCREENSHOT_DIR, '03_quick_presets_applied.png');
    await page.screenshot({ path: shot3, fullPage: true });

    if (presetResult.busyCount >= 25) {
      logStep('TC3: Áp dụng các Preset chọn nhanh (Bận các sáng T2-T6 & Rảnh cuối tuần)', 'passed', {
        busyCellsCount: presetResult.busyCount,
        freeHoursBadge: presetResult.freeBadge,
        screenshot: '03_quick_presets_applied.png'
      });
    } else {
      logStep('TC3: Áp dụng các Preset chọn nhanh', 'failed', presetResult);
    }

    // =========================================================================
    // TC4: Tải lại trang (F5) & Xác thực Persistence từ MySQL Database
    // =========================================================================
    console.log('\n--- Kiểm tra TC4: Tải lại trang (F5) & Xác thực Persistence từ DB ---');
    await page.reload({ waitUntil: 'networkidle0' });
    await page.waitForSelector('table', { timeout: 10000 });
    await new Promise((r) => setTimeout(r, 800));

    const persistedResult = await page.evaluate(() => {
      const busyButtons = Array.from(document.querySelectorAll('table tbody td button')).filter((b) =>
        b.innerText.trim() === 'Bận'
      );
      const freeBadge = Array.from(document.querySelectorAll('span')).find((s) => s.innerText.includes('giờ rảnh / tuần'))?.innerText;
      return {
        busyCount: busyButtons.length,
        freeBadge
      };
    });

    const shot4 = path.join(SCREENSHOT_DIR, '04_persistence_after_reload.png');
    await page.screenshot({ path: shot4, fullPage: true });

    if (persistedResult.busyCount >= 25) {
      logStep('TC4: Tải lại trang (F5) & Lịch bận hàng tuần được lưu bền vững vào DB', 'passed', {
        persistedBusyCells: persistedResult.busyCount,
        persistedFreeBadge: persistedResult.freeBadge,
        screenshot: '04_persistence_after_reload.png'
      });
    } else {
      logStep('TC4: Tải lại trang (F5) & Lịch bận hàng tuần được lưu bền vững vào DB', 'failed', persistedResult);
    }

    // =========================================================================
    // TC5: Đặt lại toàn bộ lịch về Rảnh (Reset All-Free Preset)
    // =========================================================================
    console.log('\n--- Kiểm tra TC5: Đặt lại toàn bộ lịch về Rảnh (Reset All-Free) ---');
    await page.evaluate(() => {
      const btns = Array.from(document.querySelectorAll('button'));
      const resetBtn = btns.find((b) => b.innerText.includes('Đặt lại (Rảnh toàn bộ)'));
      if (resetBtn) resetBtn.click();
    });

    await new Promise((r) => setTimeout(r, 600));

    const allFreeResult = await page.evaluate(() => {
      const busyButtons = Array.from(document.querySelectorAll('table tbody td button')).filter((b) =>
        b.innerText.trim() === 'Bận'
      );
      const freeBadge = Array.from(document.querySelectorAll('span')).find((s) => s.innerText.includes('giờ rảnh / tuần'))?.innerText;
      return {
        busyCount: busyButtons.length,
        freeBadge
      };
    });

    const shot5 = path.join(SCREENSHOT_DIR, '05_reset_all_free.png');
    await page.screenshot({ path: shot5, fullPage: true });

    if (allFreeResult.busyCount === 0 && allFreeResult.freeBadge?.includes('112')) {
      logStep('TC5: Đặt lại toàn bộ lịch về Rảnh (112 giờ rảnh / tuần)', 'passed', {
        busyCellsRemaining: allFreeResult.busyCount,
        freeHoursBadge: allFreeResult.freeBadge,
        screenshot: '05_reset_all_free.png'
      });
    } else {
      logStep('TC5: Đặt lại toàn bộ lịch về Rảnh', 'failed', allFreeResult);
    }

    // =========================================================================
    // TC6: Thêm Lịch bận đột xuất / Lịch thi (SRS Mục 6.3 Add Specific Busy Date)
    // =========================================================================
    console.log('\n--- Kiểm tra TC6: Thêm ngày bận đột xuất / Lịch thi ---');
    let addDatePostPayload = null;
    let addDateResponseStatus = null;
    let addDateResponseBody = null;

    page.on('request', (req) => {
      if (req.url().includes('/api/job-seekers/me/schedule/specific-busy-dates') && req.method() === 'POST') {
        try {
          addDatePostPayload = JSON.parse(req.postData());
        } catch {
          addDatePostPayload = req.postData();
        }
      }
    });

    page.on('response', async (res) => {
      if (res.url().includes('/api/job-seekers/me/schedule/specific-busy-dates') && res.request().method() === 'POST') {
        addDateResponseStatus = res.status();
        try {
          addDateResponseBody = await res.json();
        } catch {
          addDateResponseBody = null;
        }
      }
    });

    // 1. Click "+ Thêm ngày bận"
    await page.evaluate(() => {
      const btns = Array.from(document.querySelectorAll('button'));
      const addBtn = btns.find((b) => b.innerText.includes('Thêm ngày bận'));
      if (addBtn) addBtn.click();
    });

    // Chờ Modal xuất hiện
    await page.waitForSelector('form input[type="date"]', { timeout: 6000 });

    // 2. Điền form thêm ngày bận chuẩn React
    await page.evaluate(() => {
      const dateInput = document.querySelector('form input[type="date"]');
      const nativeSetter = Object.getOwnPropertyDescriptor(window.HTMLInputElement.prototype, 'value').set;
      if (dateInput) {
        nativeSetter.call(dateInput, '2026-11-20');
        dateInput.dispatchEvent(new Event('input', { bubbles: true }));
        dateInput.dispatchEvent(new Event('change', { bubbles: true }));
      }
    });

    await page.type('input[placeholder*="Giải tích"]', 'Thi vấn đáp Tiếng Anh chuyên ngành B2', { delay: 10 });

    // 3. Submit form modal bằng page.click
    const submitBtn = await page.$('form button[type="submit"]');
    if (submitBtn) await submitBtn.click();

    // Chờ modal đóng
    await page.waitForFunction(
      () => !document.querySelector('form input[type="date"]'),
      { timeout: 8000 }
    );
    await new Promise((r) => setTimeout(r, 600));

    const addedItemText = await page.evaluate(() => {
      const listItems = Array.from(document.querySelectorAll('li'));
      const item = listItems.find((li) => li.innerText.includes('Tiếng Anh chuyên ngành B2'));
      return item ? item.innerText : null;
    });

    const shot6 = path.join(SCREENSHOT_DIR, '06_specific_date_added.png');
    await page.screenshot({ path: shot6, fullPage: true });

    if (addDateResponseStatus === 201 && addedItemText?.includes('Tiếng Anh chuyên ngành B2')) {
      logStep('TC6: Thêm Lịch bận đột xuất / Lịch thi (POST API HTTP 201 Created)', 'passed', {
        httpStatus: addDateResponseStatus,
        sentPayload: addDatePostPayload,
        createdItem: addDateResponseBody,
        displayedInList: true,
        screenshot: '06_specific_date_added.png'
      });
    } else {
      logStep('TC6: Thêm Lịch bận đột xuất / Lịch thi', 'failed', {
        addDateResponseStatus,
        addedItemText,
        addDateResponseBody
      });
    }

    // =========================================================================
    // TC7: Hộp thoại xác nhận xóa ngày bận (SRS Mục 6.3 Delete Confirmation Modal)
    // =========================================================================
    console.log('\n--- Kiểm tra TC7: Hiển thị Hộp thoại xác nhận xóa ngày bận ---');
    // Click nút "Xóa" của item
    await page.evaluate(() => {
      const listItems = Array.from(document.querySelectorAll('li'));
      const item = listItems.find((li) => li.innerText.includes('Tiếng Anh chuyên ngành B2'));
      const delBtn = item?.querySelector('button');
      if (delBtn) delBtn.click();
    });

    // Chờ Modal xác nhận xóa xuất hiện
    await page.waitForFunction(
      () => {
        const h2s = Array.from(document.querySelectorAll('h2'));
        return h2s.some((h2) => h2.innerText.includes('Xác nhận xóa ngày bận'));
      },
      { timeout: 8000 }
    );

    const deleteModalDetails = await page.evaluate(() => {
      const modal = document.querySelector('div[role="dialog"]') || document.body;
      const text = modal.innerText;
      const hasWarning = text.includes('Sau khi xóa, khoảng thời gian này sẽ được tính là Rảnh');
      const hasCancelBtn = Array.from(modal.querySelectorAll('button')).some((b) => b.innerText.includes('Hủy bỏ'));
      const hasConfirmBtn = Array.from(modal.querySelectorAll('button')).some((b) => b.innerText.includes('Xác nhận xóa'));
      return { hasWarning, hasCancelBtn, hasConfirmBtn };
    });

    const shot7 = path.join(SCREENSHOT_DIR, '07_delete_confirmation_modal.png');
    await page.screenshot({ path: shot7, fullPage: true });

    if (deleteModalDetails.hasWarning && deleteModalDetails.hasConfirmBtn && deleteModalDetails.hasCancelBtn) {
      logStep('TC7: Hiển thị Modal xác nhận xóa ngày bận (SRS Mục 6.3)', 'passed', {
        modalTitle: 'Xác nhận xóa ngày bận',
        warningDetected: true,
        cancelButtonDetected: true,
        confirmButtonDetected: true,
        screenshot: '07_delete_confirmation_modal.png'
      });
    } else {
      logStep('TC7: Hiển thị Modal xác nhận xóa ngày bận', 'failed', deleteModalDetails);
    }

    // =========================================================================
    // TC8: Xác nhận xóa & Đồng bộ DELETE API thành công
    // =========================================================================
    console.log('\n--- Kiểm tra TC8: Xác nhận xóa & Đồng bộ DELETE API ---');
    let deleteApiResponseStatus = null;

    page.on('response', (res) => {
      if (res.url().includes('/api/job-seekers/me/schedule/specific-busy-dates/') && res.request().method() === 'DELETE') {
        deleteApiResponseStatus = res.status();
      }
    });

    // Click nút "Xác nhận xóa"
    await page.evaluate(() => {
      const btns = Array.from(document.querySelectorAll('button'));
      const confirmBtn = btns.find((b) => b.innerText.includes('Xác nhận xóa'));
      if (confirmBtn) confirmBtn.click();
    });

    // Chờ modal đóng
    await page.waitForFunction(
      () => !document.body.innerText.includes('Xác nhận xóa ngày bận'),
      { timeout: 8000 }
    );
    await new Promise((r) => setTimeout(r, 600));

    const emptyNoticeText = await page.evaluate(() => {
      const p = Array.from(document.querySelectorAll('p')).find((el) =>
        el.innerText.includes('Chưa có ngày bận đột xuất nào')
      );
      return p ? p.innerText : null;
    });

    const shot8 = path.join(SCREENSHOT_DIR, '08_specific_date_deleted.png');
    await page.screenshot({ path: shot8, fullPage: true });

    if (deleteApiResponseStatus === 204 && emptyNoticeText?.includes('Chưa có ngày bận đột xuất nào')) {
      logStep('TC8: Xác nhận xóa & Nhận phản hồi DELETE API HTTP 204 No Content', 'passed', {
        deleteHttpStatus: deleteApiResponseStatus,
        emptyStateNotice: emptyNoticeText,
        screenshot: '08_specific_date_deleted.png'
      });
    } else {
      logStep('TC8: Xác nhận xóa & Nhận phản hồi DELETE API', 'failed', {
        deleteApiResponseStatus,
        emptyNoticeText
      });
    }

    // =========================================================================
    // TC9: Hiển thị danh sách Ca làm khớp lịch AI Matching (SRS Mục 6.1/6.2)
    // =========================================================================
    console.log('\n--- Kiểm tra TC9: Hiển thị Ca làm khớp lịch AI Matching ---');
    const matchingSectionInfo = await page.evaluate(() => {
      const h2 = Array.from(document.querySelectorAll('h2')).find((el) =>
        el.innerText.includes('Ca làm khớp lịch của bạn')
      );
      const link = document.querySelector('a[href="#/jobs"]')?.innerText;
      const jobCards = Array.from(document.querySelectorAll('a[href^="#/job/"]'));
      return {
        hasHeading: !!h2,
        viewAllLinkText: link,
        jobCardsCount: jobCards.length
      };
    });

    const shot9 = path.join(SCREENSHOT_DIR, '09_matching_jobs_preview.png');
    await page.screenshot({ path: shot9, fullPage: true });

    if (matchingSectionInfo.hasHeading && matchingSectionInfo.viewAllLinkText?.includes('Xem tất cả việc làm')) {
      logStep('TC9: Hiển thị Section Ca làm khớp lịch AI Matching (Feature 07)', 'passed', {
        hasHeading: true,
        viewAllLinkText: matchingSectionInfo.viewAllLinkText,
        recommendedJobCardsCount: matchingSectionInfo.jobCardsCount,
        screenshot: '09_matching_jobs_preview.png'
      });
    } else {
      logStep('TC9: Hiển thị Section Ca làm khớp lịch AI Matching', 'failed', matchingSectionInfo);
    }

  } catch (err) {
    console.error('\n[FATAL ERROR]:', err);
    logStep('FATAL_ERROR', 'failed', { error: err.message, stack: err.stack });
    const errShot = path.join(SCREENSHOT_DIR, 'error_schedule_fatal.png');
    await page.screenshot({ path: errShot, fullPage: true });
  } finally {
    testResults.endTime = new Date().toISOString();
    await browser.close();
    console.log('\n===============================================================');
    console.log('               HOÀN TẤT BỘ TEST AUTOMATED E2E SCHEDULE         ');
    console.log(`         KẾT QUẢ: ${testResults.summary.passed}/${testResults.summary.total} TEST CASES PASSED!`);
    console.log('===============================================================');

    fs.writeFileSync(
      path.resolve('CampusJob_FrontEnd_Web/test-artifacts/schedule_test_run_results.json'),
      JSON.stringify(testResults, null, 2)
    );
  }
}

run();
