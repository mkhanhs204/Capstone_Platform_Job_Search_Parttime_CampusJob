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
  console.log('   BẮT ĐẦU AUTOMATED E2E TEST: JOB SEEKER PREFERENCES FLOW     ');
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
    console.log('\n[STEP 1] Điều hướng đến trang Đăng nhập UI (/login)...');
    await page.goto(`${FRONTEND_URL}/login`, { waitUntil: 'networkidle0' });

    console.log('          Nhập email: test_seeker@campusjob.vn và mật khẩu...');
    await page.waitForSelector('input[placeholder="Nhập tên đăng nhập hoặc email"]', { timeout: 8000 });
    await page.type('input[placeholder="Nhập tên đăng nhập hoặc email"]', 'test_seeker@campusjob.vn', { delay: 15 });
    await page.type('input[placeholder="Nhập mật khẩu"]', 'Password@123', { delay: 15 });

    console.log('          Click nút Đăng nhập →...');
    await page.click('button[type="submit"]');

    await page.waitForFunction(
      () => window.location.pathname !== '/login',
      { timeout: 10000 }
    );
    console.log('          Đăng nhập thành công! URL hiện tại:', page.url());

    // 2. Điều hướng đến trang Tiêu chí tìm việc (Preferences)
    console.log('\n[STEP 2] Điều hướng đến trang Tiêu chí tìm việc (/preferences)...');
    await page.goto(`${FRONTEND_URL}/preferences`, { waitUntil: 'networkidle0' });

    // Chờ tiêu đề xuất hiện và chờ các Chip danh mục được render từ API
    await page.waitForSelector('h1', { timeout: 10000 });
    await page.waitForSelector('button[aria-pressed]', { timeout: 10000 });

    // =========================================================================
    // TC1: Khởi tạo trang & Tải danh mục ngành nghề từ Backend
    // =========================================================================
    console.log('\n--- Kiểm tra TC1: Khởi tạo trang & Tải danh mục từ API ---');
    const pageTitle = await page.$eval('h1', (el) => el.innerText.trim());
    const summaryAsideText = await page.$eval('form aside', (el) => el.innerText);

    const availableChips = await page.evaluate(() => {
      const chips = Array.from(document.querySelectorAll('button[aria-pressed]'));
      return chips.map((c) => ({
        name: c.innerText.trim(),
        ariaPressed: c.getAttribute('aria-pressed')
      }));
    });

    const shot1 = path.join(SCREENSHOT_DIR, '01_initial_load.png');
    await page.screenshot({ path: shot1, fullPage: true });

    if (pageTitle.includes('Tiêu chí tìm việc') && availableChips.length >= 10 && summaryAsideText.includes('Tóm tắt cấu hình')) {
      logStep('TC1: Khởi tạo trang & Tải danh mục ngành nghề từ Backend', 'passed', {
        pageTitle,
        categoryChipsCount: availableChips.length,
        categoriesPreview: availableChips.slice(0, 4).map((c) => c.name),
        summaryAsideDetected: true,
        screenshot: '01_initial_load.png'
      });
    } else {
      logStep('TC1: Khởi tạo trang & Tải danh mục ngành nghề từ Backend', 'failed', {
        pageTitle,
        chipsCount: availableChips.length
      });
    }

    // =========================================================================
    // TC2: Chọn nhiều ngành nghề quan tâm (Multi-category selection)
    // =========================================================================
    console.log('\n--- Kiểm tra TC2: Chọn nhiều ngành nghề quan tâm ---');
    const targetCats = ['Bán lẻ và dịch vụ', 'Thiết kế và công nghệ', 'Việc làm tại nhà'];
    for (const catName of targetCats) {
      await page.evaluate((name) => {
        const chips = Array.from(document.querySelectorAll('button[aria-pressed]'));
        const chip = chips.find((b) => b.innerText.trim() === name);
        if (chip) chip.click();
      }, catName);
      await new Promise((r) => setTimeout(r, 200));
    }

    await new Promise((r) => setTimeout(r, 500));

    const asideAfterCats = await page.$eval('form aside', (el) => el.innerText);
    const selectedBadgeCount = await page.evaluate(() => {
      const strong = document.querySelector('strong.text-brand');
      return strong ? strong.innerText.trim() : null;
    });

    const shot2 = path.join(SCREENSHOT_DIR, '02_categories_selected.png');
    await page.screenshot({ path: shot2, fullPage: true });

    if (asideAfterCats.includes('Bán lẻ và dịch vụ') && selectedBadgeCount === '3') {
      logStep('TC2: Chọn nhiều ngành nghề & kiểm tra Aside tóm tắt cập nhật', 'passed', {
        selectedCountBadge: selectedBadgeCount,
        asideIndustriesText: asideAfterCats.split('\n').find((l) => l.includes('Bán lẻ')),
        screenshot: '02_categories_selected.png'
      });
    } else {
      logStep('TC2: Chọn nhiều ngành nghề & kiểm tra Aside tóm tắt cập nhật', 'failed', {
        selectedBadgeCount,
        asideAfterCats
      });
    }

    // =========================================================================
    // TC3: Kích hoạt & Điều chỉnh mức lương tối thiểu (Min Salary)
    // =========================================================================
    console.log('\n--- Kiểm tra TC3: Kích hoạt checkbox & Điều chỉnh mức lương tối thiểu (50.000đ/giờ) ---');
    // 1. Kiểm tra checkbox và click bật nếu chưa chọn
    await page.evaluate(() => {
      const checkbox = document.querySelector('input[type="checkbox"]');
      if (checkbox && !checkbox.checked) {
        checkbox.click();
      }
    });

    // Chờ slider lương xuất hiện
    await page.waitForSelector('input[type="range"][max="100000"]', { timeout: 3000 });

    // 2. Kéo slider mức lương lên 50.000đ
    await page.evaluate(() => {
      const ranges = Array.from(document.querySelectorAll('input[type="range"]'));
      const salaryRange = ranges.find((r) => Number(r.getAttribute('max')) === 100000);
      if (salaryRange) {
        const nativeSetter = Object.getOwnPropertyDescriptor(
          window.HTMLInputElement.prototype,
          'value'
        ).set;
        nativeSetter.call(salaryRange, 50000);
        salaryRange.dispatchEvent(new Event('input', { bubbles: true }));
        salaryRange.dispatchEvent(new Event('change', { bubbles: true }));
      }
    });

    await new Promise((r) => setTimeout(r, 500));

    const salaryLabel = await page.evaluate(() => {
      const labels = Array.from(document.querySelectorAll('span.font-display.font-bold.text-brand'));
      const salSpan = labels.find((l) => l.innerText.includes('đ/giờ'));
      return salSpan ? salSpan.innerText.trim() : '';
    });
    const asideAfterSalary = await page.$eval('form aside', (el) => el.innerText);

    const shot3 = path.join(SCREENSHOT_DIR, '03_salary_adjusted.png');
    await page.screenshot({ path: shot3, fullPage: true });

    if (salaryLabel.includes('50.000') && asideAfterSalary.includes('50.000')) {
      logStep('TC3: Thay đổi mức lương tối thiểu (50.000đ/giờ)', 'passed', {
        salaryLabel,
        asideSalaryReflected: true,
        screenshot: '03_salary_adjusted.png'
      });
    } else {
      logStep('TC3: Thay đổi mức lương tối thiểu (50.000đ/giờ)', 'failed', {
        salaryLabel,
        asideAfterSalary
      });
    }

    // =========================================================================
    // TC4: Điều chỉnh bán kính di chuyển & trọng số AI Matching
    // =========================================================================
    console.log('\n--- Kiểm tra TC4: Điều chỉnh Bán kính (25km) & Trọng số AI Matching ---');
    await page.evaluate(() => {
      const ranges = Array.from(document.querySelectorAll('input[type="range"]'));
      const nativeSetter = Object.getOwnPropertyDescriptor(
        window.HTMLInputElement.prototype,
        'value'
      ).set;

      // Distance range (max 50)
      const distRange = ranges.find((r) => Number(r.getAttribute('max')) === 50);
      if (distRange) {
        nativeSetter.call(distRange, 25);
        distRange.dispatchEvent(new Event('input', { bubbles: true }));
        distRange.dispatchEvent(new Event('change', { bubbles: true }));
      }

      // Weight ranges (max 3)
      const weightRanges = ranges.filter((r) => Number(r.getAttribute('max')) === 3);
      if (weightRanges.length >= 3) {
        // Distance weight = 2.0
        nativeSetter.call(weightRanges[0], 2.0);
        weightRanges[0].dispatchEvent(new Event('input', { bubbles: true }));
        weightRanges[0].dispatchEvent(new Event('change', { bubbles: true }));

        // Salary weight = 1.5
        nativeSetter.call(weightRanges[1], 1.5);
        weightRanges[1].dispatchEvent(new Event('input', { bubbles: true }));
        weightRanges[1].dispatchEvent(new Event('change', { bubbles: true }));

        // Category weight = 0.5
        nativeSetter.call(weightRanges[2], 0.5);
        weightRanges[2].dispatchEvent(new Event('input', { bubbles: true }));
        weightRanges[2].dispatchEvent(new Event('change', { bubbles: true }));
      }
    });

    await new Promise((r) => setTimeout(r, 600));

    const weightsInfo = await page.evaluate(() => {
      const aside = document.querySelector('form aside')?.innerText || '';
      const totalWeightBadge = Array.from(document.querySelectorAll('span')).find(
        (s) => s.innerText.includes('Tổng trọng số:')
      )?.innerText;
      return { aside, totalWeightBadge };
    });

    const shot4 = path.join(SCREENSHOT_DIR, '04_sliders_weights_adjusted.png');
    await page.screenshot({ path: shot4, fullPage: true });

    if (weightsInfo.totalWeightBadge?.includes('4') && weightsInfo.aside.includes('25 km')) {
      logStep('TC4: Điều chỉnh bán kính (25km) & trọng số (Tổng 4.0)', 'passed', {
        totalWeightBadge: weightsInfo.totalWeightBadge,
        asideRadiusText: 'Trong vòng 25 km',
        screenshot: '04_sliders_weights_adjusted.png'
      });
    } else {
      logStep('TC4: Điều chỉnh bán kính & trọng số', 'failed', weightsInfo);
    }

    // =========================================================================
    // TC5: Lưu tiêu chí & Xác thực PUT API HTTP 200 OK + Toast Banner
    // =========================================================================
    console.log('\n--- Kiểm tra TC5: Lưu tiêu chí & Bắt gói tin PUT API ---');
    let apiPutRequestPayload = null;
    let apiPutResponseStatus = null;
    let apiPutResponseBody = null;

    page.on('request', (req) => {
      if (req.url().includes('/api/job-seekers/me/preferences') && req.method() === 'PUT') {
        try {
          apiPutRequestPayload = JSON.parse(req.postData());
        } catch {
          apiPutRequestPayload = req.postData();
        }
      }
    });

    page.on('response', async (res) => {
      if (res.url().includes('/api/job-seekers/me/preferences') && res.request().method() === 'PUT') {
        apiPutResponseStatus = res.status();
        try {
          apiPutResponseBody = await res.json();
        } catch {
          apiPutResponseBody = null;
        }
      }
    });

    // Click submit button "Lưu cài đặt tiêu chí"
    await page.evaluate(() => {
      const submitBtn = Array.from(document.querySelectorAll('button[type="submit"]')).find(
        (b) => b.innerText.includes('Lưu cài đặt tiêu chí')
      );
      if (submitBtn) submitBtn.click();
    });

    // Chờ phản hồi thành công
    await page.waitForFunction(
      () => {
        const text = document.body.innerText;
        return text.includes('Đã lưu cài đặt tiêu chí') || text.includes('thành công');
      },
      { timeout: 8000 }
    );

    const feedbackBanner = await page.evaluate(() => {
      const el = document.querySelector('.bg-mint\\/30');
      return el ? el.innerText.trim() : null;
    });

    const shot5 = path.join(SCREENSHOT_DIR, '05_saved_successfully.png');
    await page.screenshot({ path: shot5, fullPage: true });

    if (apiPutResponseStatus === 200 && feedbackBanner?.includes('thành công')) {
      logStep('TC5: Gửi PUT API & Nhận phản hồi HTTP 200 OK cùng thông báo Toast UI', 'passed', {
        httpStatus: apiPutResponseStatus,
        sentPayload: apiPutRequestPayload,
        responseSummary: {
          jobSeekerId: apiPutResponseBody?.jobSeekerId,
          maxDistanceKm: apiPutResponseBody?.maxDistanceKm,
          expectedSalaryMin: apiPutResponseBody?.expectedSalaryMin,
          weights: {
            dist: apiPutResponseBody?.weightDistance,
            sal: apiPutResponseBody?.weightSalary,
            cat: apiPutResponseBody?.weightCategory
          },
          preferredCategoriesCount: apiPutResponseBody?.preferredCategories?.length
        },
        bannerText: feedbackBanner,
        screenshot: '05_saved_successfully.png'
      });
    } else {
      logStep('TC5: Gửi PUT API & Nhận phản hồi HTTP 200 OK cùng thông báo Toast UI', 'failed', {
        apiPutResponseStatus,
        feedbackBanner,
        apiPutRequestPayload
      });
    }

    // =========================================================================
    // TC6: Tải lại trang (F5) & Xác thực Persistence từ Database
    // =========================================================================
    console.log('\n--- Kiểm tra TC6: Tải lại trang (F5) & Xác thực Persistence DB ---');
    await page.reload({ waitUntil: 'networkidle0' });
    await page.waitForSelector('h1', { timeout: 10000 });
    await page.waitForSelector('button[aria-pressed]', { timeout: 10000 });

    const persistedState = await page.evaluate(() => {
      const ranges = Array.from(document.querySelectorAll('input[type="range"]'));
      const salaryRange = ranges.find((r) => Number(r.getAttribute('max')) === 100000);
      const distRange = ranges.find((r) => Number(r.getAttribute('max')) === 50);
      const weightRanges = ranges.filter((r) => Number(r.getAttribute('max')) === 3);

      const pressedChips = Array.from(document.querySelectorAll('button[aria-pressed="true"]')).map(
        (b) => b.innerText.trim()
      );

      const aside = document.querySelector('form aside')?.innerText || '';

      return {
        salary: salaryRange ? Number(salaryRange.value) : null,
        distance: distRange ? Number(distRange.value) : null,
        weights: weightRanges.map((w) => Number(w.value)),
        pressedChips,
        aside
      };
    });

    const shot6 = path.join(SCREENSHOT_DIR, '06_persistence_after_reload.png');
    await page.screenshot({ path: shot6, fullPage: true });

    const isSalaryPersisted = persistedState.salary === 50000;
    const isDistPersisted = persistedState.distance === 25;
    const isWeightsPersisted =
      persistedState.weights[0] === 2.0 &&
      persistedState.weights[1] === 1.5 &&
      persistedState.weights[2] === 0.5;
    const isCatsPersisted = persistedState.aside.includes('Bán lẻ và dịch vụ');

    if (isSalaryPersisted && isDistPersisted && isWeightsPersisted && isCatsPersisted) {
      logStep('TC6: Tải lại trang (F5) & Toàn bộ tiêu chí được lưu bền vững vào DB', 'passed', {
        persistedSalary: `${persistedState.salary}đ/giờ`,
        persistedDistance: `${persistedState.distance} km`,
        persistedWeights: persistedState.weights,
        persistedChipsCount: persistedState.pressedChips.length,
        persistedCategoriesInAside: true,
        screenshot: '06_persistence_after_reload.png'
      });
    } else {
      logStep('TC6: Tải lại trang (F5) & Toàn bộ tiêu chí được lưu bền vững vào DB', 'failed', persistedState);
    }

    // =========================================================================
    // TC7: Khôi phục mặc định (Reset Defaults)
    // =========================================================================
    console.log('\n--- Kiểm tra TC7: Nhấn nút Khôi phục mặc định ---');
    await page.evaluate(() => {
      const resetBtn = Array.from(document.querySelectorAll('button')).find((b) =>
        b.innerText.includes('Khôi phục mặc định')
      );
      if (resetBtn) resetBtn.click();
    });

    await new Promise((r) => setTimeout(r, 600));

    const resetState = await page.evaluate(() => {
      const ranges = Array.from(document.querySelectorAll('input[type="range"]'));
      const salaryRange = ranges.find((r) => Number(r.getAttribute('max')) === 100000);
      const distRange = ranges.find((r) => Number(r.getAttribute('max')) === 50);
      const weightRanges = ranges.filter((r) => Number(r.getAttribute('max')) === 3);
      const feedback = document.querySelector('.bg-mint\\/30')?.innerText || '';

      return {
        salary: salaryRange ? Number(salaryRange.value) : null,
        distance: distRange ? Number(distRange.value) : null,
        weights: weightRanges.map((w) => Number(w.value)),
        feedback
      };
    });

    const shot7 = path.join(SCREENSHOT_DIR, '07_reset_defaults.png');
    await page.screenshot({ path: shot7, fullPage: true });

    if (
      resetState.distance === 10 &&
      resetState.salary === 25000 &&
      resetState.weights[0] === 1.0 &&
      resetState.weights[1] === 1.0 &&
      resetState.weights[2] === 1.0 &&
      resetState.feedback.includes('mặc định')
    ) {
      logStep('TC7: Khôi phục mặc định giao diện (Reset Defaults)', 'passed', {
        resetDistance: `${resetState.distance} km`,
        resetSalary: `${resetState.salary}đ/giờ`,
        resetWeights: resetState.weights,
        feedbackMessage: resetState.feedback,
        screenshot: '07_reset_defaults.png'
      });
    } else {
      logStep('TC7: Khôi phục mặc định giao diện (Reset Defaults)', 'failed', resetState);
    }

    // =========================================================================
    // TC8: Nút CTA Chuyển hướng "Xem danh sách việc này →"
    // =========================================================================
    console.log('\n--- Kiểm tra TC8: CTA Chuyển hướng Xem danh sách việc này ---');
    const currentPathBefore = await page.evaluate(() => window.location.pathname);
    await page.evaluate(() => {
      const cta = Array.from(document.querySelectorAll('form aside a')).find((a) =>
        a.innerText.includes('Xem danh sách việc này')
      );
      if (cta) cta.click();
    });

    await new Promise((r) => setTimeout(r, 600));
    const currentPathAfter = await page.evaluate(() => window.location.pathname);

    const shot8 = path.join(SCREENSHOT_DIR, '08_navigate_jobs_cta.png');
    await page.screenshot({ path: shot8, fullPage: true });

    if (currentPathAfter.includes('/jobs')) {
      logStep('TC8: Điều hướng CTA Xem danh sách việc này sang trang Danh sách việc làm', 'passed', {
        urlBefore: currentPathBefore,
        urlAfter: currentPathAfter,
        screenshot: '08_navigate_jobs_cta.png'
      });
    } else {
      logStep('TC8: Điều hướng CTA Xem danh sách việc này', 'failed', {
        currentPathBefore,
        currentPathAfter
      });
    }

  } catch (err) {
    console.error('\n[FATAL ERROR]:', err);
    logStep('FATAL_ERROR', 'failed', { error: err.message, stack: err.stack });
    const errShot = path.join(SCREENSHOT_DIR, 'error_fatal.png');
    await page.screenshot({ path: errShot, fullPage: true });
  } finally {
    testResults.endTime = new Date().toISOString();
    await browser.close();
    console.log('\n===============================================================');
    console.log('               HOÀN TẤT BỘ TEST AUTOMATED E2E                  ');
    console.log(`         KẾT QUẢ: ${testResults.summary.passed}/${testResults.summary.total} TEST CASES PASSED!`);
    console.log('===============================================================');

    fs.writeFileSync(
      path.resolve('CampusJob_FrontEnd_Web/test-artifacts/test_run_results.json'),
      JSON.stringify(testResults, null, 2)
    );
  }
}

run();
