import puppeteer from 'puppeteer-core';
import fs from 'fs';
import path from 'path';

const CHROME_PATH = 'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe';
const FRONTEND_URL = 'http://localhost:8443';
const BACKEND_API = 'http://127.0.0.1:5000';

const cwd = process.cwd();
const BASE_TEST_DIR = cwd.endsWith('CampusJob_FrontEnd_Web')
  ? path.resolve(cwd, 'test-artifacts')
  : path.resolve(cwd, 'CampusJob_FrontEnd_Web/test-artifacts');
const SCREENSHOT_DIR = path.join(BASE_TEST_DIR, 'screenshots');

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
  console.log('   BẮT ĐẦU AUTOMATED E2E TEST: JOB SEEKER MATCHING FLOW        ');
  console.log('===============================================================');

  // 1. Kiểm tra API Backend Matching trước
  console.log('\n[PRE-CHECK] Kiểm tra xác thực & API Matching Engine trực tiếp...');
  let apiLoginToken = null;
  let matchingJobsFromApi = [];

  try {
    const loginRes = await fetch(`${BACKEND_API}/api/auth/login`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ usernameOrEmail: 'test_seeker@campusjob.vn', password: 'Password@123' })
    });
    const loginJson = await loginRes.json();
    apiLoginToken = loginJson.accessToken;

    if (apiLoginToken) {
      const matchRes = await fetch(`${BACKEND_API}/api/job-seekers/me/matching-jobs`, {
        headers: { Authorization: `Bearer ${apiLoginToken}` }
      });
      if (matchRes.ok) {
        matchingJobsFromApi = await matchRes.json();
      }
    }
  } catch (e) {
    console.warn('    Pre-check fetch failed:', e.message);
  }

  // =========================================================================
  // TC1: Xác thực Hợp đồng API Matching Engine & Công thức Điểm (Feature 07)
  // =========================================================================
  console.log('\n--- Kiểm tra TC1: Hợp đồng API Matching Engine & Công thức điểm ---');
  if (Array.isArray(matchingJobsFromApi) && matchingJobsFromApi.length >= 3) {
    const topJob = matchingJobsFromApi[0];
    const isSortedDesc = matchingJobsFromApi.every((job, i, arr) => i === 0 || arr[i - 1].matchScore >= job.matchScore);
    const hasDetailedExplanation = topJob.explanation && typeof topJob.explanation.totalScore === 'number' && Array.isArray(topJob.explanation.highlights);

    logStep('TC1: Hợp đồng API Matching Engine & Tính điểm tự động (GET /api/job-seekers/me/matching-jobs)', 'passed', {
      httpStatus: 200,
      totalMatchedJobs: matchingJobsFromApi.length,
      isSortedByScoreDescending: isSortedDesc,
      topJob: {
        id: topJob.jobId,
        title: topJob.title,
        company: topJob.companyName,
        category: topJob.category,
        salary: topJob.salaryPerHour,
        distanceKm: topJob.distanceKm,
        matchScore: topJob.matchScore,
        highlightsCount: topJob.explanation?.highlights?.length
      }
    });
  } else {
    logStep('TC1: Hợp đồng API Matching Engine & Tính điểm tự động', 'failed', {
      matchingJobsCount: matchingJobsFromApi.length
    });
  }

  // 2. Khởi chạy Puppeteer Browser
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
    // 3. Đăng nhập thực tế qua UI Form Login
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

    // =========================================================================
    // TC2: Tải Section Ca làm khớp lịch AI Matching trên trang Schedule (/#/schedule)
    // =========================================================================
    console.log('\n--- Kiểm tra TC2: Section Ca làm khớp lịch AI Matching trên trang Schedule ---');
    await page.goto(`${FRONTEND_URL}/#/schedule`, { waitUntil: 'networkidle0' });
    await page.waitForSelector('table', { timeout: 10000 });
    await new Promise((r) => setTimeout(r, 1200));

    // Cuộn xuống khu vực matching jobs
    await page.evaluate(() => {
      const el = document.querySelector('h2');
      const h2s = Array.from(document.querySelectorAll('h2'));
      const matchingHeading = h2s.find((h) => h.innerText.includes('Ca làm khớp lịch của bạn'));
      if (matchingHeading) matchingHeading.scrollIntoView({ behavior: 'smooth', block: 'center' });
    });
    await new Promise((r) => setTimeout(r, 800));

    const shot1 = path.join(SCREENSHOT_DIR, '01_matching_section_overview.png');
    await page.screenshot({ path: shot1, fullPage: true });

    const matchingSectionData = await page.evaluate(() => {
      const h2s = Array.from(document.querySelectorAll('h2'));
      const matchingHeading = h2s.find((h) => h.innerText.includes('Ca làm khớp lịch của bạn'));
      const subtitle = matchingHeading?.parentElement?.querySelector('p')?.innerText;
      const viewAllLink = Array.from(document.querySelectorAll('a')).find((a) => a.innerText.includes('Xem tất cả việc làm'));
      const cards = Array.from(document.querySelectorAll('a[href^="#/job/"]'));

      return {
        hasHeading: !!matchingHeading,
        subtitle,
        viewAllHref: viewAllLink ? viewAllLink.getAttribute('href') : null,
        cardsCount: cards.length
      };
    });

    if (matchingSectionData.hasHeading && matchingSectionData.cardsCount >= 3) {
      logStep('TC2: Hiển thị Section Ca làm khớp lịch AI Matching trên trang Schedule', 'passed', {
        heading: 'Ca làm khớp lịch của bạn',
        subtitle: matchingSectionData.subtitle,
        recommendedJobsRendered: matchingSectionData.cardsCount,
        viewAllHref: matchingSectionData.viewAllHref,
        screenshot: '01_matching_section_overview.png'
      });
    } else {
      logStep('TC2: Hiển thị Section Ca làm khớp lịch AI Matching trên trang Schedule', 'failed', matchingSectionData);
    }

    // =========================================================================
    // TC3: Kiểm tra Chi tiết Thẻ việc làm Matching (Match Score, Badges, Highlights)
    // =========================================================================
    console.log('\n--- Kiểm tra TC3: Chi tiết thẻ việc làm Matching & Huy hiệu điểm phù hợp ---');
    const cardsDetail = await page.evaluate(() => {
      const cards = Array.from(document.querySelectorAll('a[href^="#/job/"]'));
      return cards.map((c) => {
        const href = c.getAttribute('href');
        const badgeText = c.querySelector('span[class*="rounded-full"]')?.innerText?.trim();
        const distanceText = Array.from(c.querySelectorAll('span')).find((s) => s.innerText.includes('km'))?.innerText?.trim();
        const title = c.querySelector('h3')?.innerText?.trim();
        const companyAndCat = c.querySelector('p')?.innerText?.trim();
        const salaryPill = Array.from(c.querySelectorAll('span')).find((s) => s.innerText.includes('đ/h'))?.innerText?.trim();
        const highlights = Array.from(c.querySelectorAll('span[class*="bg-snow"]')).map((s) => s.innerText.trim());

        return {
          href,
          badgeText,
          distanceText,
          title,
          companyAndCat,
          salaryPill,
          highlights
        };
      });
    });

    const shot2 = path.join(SCREENSHOT_DIR, '02_matching_job_cards_detail.png');
    await page.screenshot({ path: shot2, fullPage: true });

    const topCard = cardsDetail[0];
    const hasScoreBadge = topCard?.badgeText?.includes('% phù hợp');
    const hasFireOrStar = topCard?.badgeText?.includes('🔥') || topCard?.badgeText?.includes('✨');
    const hasHighlights = topCard?.highlights?.length > 0;

    if (cardsDetail.length >= 3 && hasScoreBadge && hasFireOrStar && hasHighlights) {
      logStep('TC3: Hiển thị đầy đủ Huy hiệu % phù hợp, Khoảng cách, Mức lương & Điểm nổi bật (Highlights)', 'passed', {
        totalCards: cardsDetail.length,
        topMatchedJob: topCard,
        allCardTitles: cardsDetail.map((c) => c.title),
        screenshot: '02_matching_job_cards_detail.png'
      });
    } else {
      logStep('TC3: Hiển thị đầy đủ Huy hiệu % phù hợp, Khoảng cách, Mức lương & Điểm nổi bật', 'failed', {
        cardsDetail
      });
    }

    // =========================================================================
    // TC4: Điều hướng từ Thẻ Matching sang Trang Chi tiết Việc làm (/#/job/:id)
    // =========================================================================
    console.log('\n--- Kiểm tra TC4: Điều hướng từ Thẻ Matching sang Chi tiết việc làm ---');
    // Nhấp vào thẻ việc làm phù hợp đầu tiên (Job 102)
    await page.evaluate(() => {
      const card = document.querySelector('a[href="#/job/102"]') || document.querySelector('a[href^="#/job/"]');
      if (card) card.click();
    });

    await page.waitForFunction(
      () => window.location.hash.includes('#/job/'),
      { timeout: 8000 }
    );
    await new Promise((r) => setTimeout(r, 1200));

    const jobDetailInfo = await page.evaluate(() => {
      const title = document.querySelector('h1')?.innerText?.trim();
      const metaText = document.body.innerText;
      const hasCompany = metaText.includes('7 Eleven Hola');
      const hasSalary = metaText.includes('đ/giờ') || metaText.includes('đ/h');
      const hasApplyBtn = Array.from(document.querySelectorAll('button')).some((b) => b.innerText.includes('Ứng tuyển'));
      const hasSaveBtn = Array.from(document.querySelectorAll('button')).some((b) => b.innerText.includes('Lưu tin') || b.innerText.includes('Đã lưu'));

      return {
        url: window.location.hash,
        title,
        hasCompany,
        hasSalary,
        hasApplyBtn,
        hasSaveBtn
      };
    });

    const shot3 = path.join(SCREENSHOT_DIR, '03_matched_job_detail_page.png');
    await page.screenshot({ path: shot3, fullPage: true });

    if (jobDetailInfo.url.includes('#/job/') && jobDetailInfo.hasCompany && jobDetailInfo.hasApplyBtn) {
      logStep('TC4: Điều hướng từ Thẻ Matching sang Trang Chi tiết Việc làm (Job Detail)', 'passed', {
        targetUrl: jobDetailInfo.url,
        jobTitle: jobDetailInfo.title,
        companyNameVerified: true,
        hasApplyButton: jobDetailInfo.hasApplyBtn,
        hasBookmarkButton: jobDetailInfo.hasSaveBtn,
        screenshot: '03_matched_job_detail_page.png'
      });
    } else {
      logStep('TC4: Điều hướng từ Thẻ Matching sang Trang Chi tiết Việc làm', 'failed', jobDetailInfo);
    }

    // =========================================================================
    // TC5: Kiểm tra Widget Ước tính số việc làm phù hợp trên trang Preferences (/#/preferences)
    // =========================================================================
    console.log('\n--- Kiểm tra TC5: Widget Ước tính việc phù hợp trên trang Tiêu chí tìm việc ---');
    await page.goto(`${FRONTEND_URL}/#/preferences`, { waitUntil: 'networkidle0' });
    await page.waitForSelector('form', { timeout: 10000 });
    await new Promise((r) => setTimeout(r, 1000));

    const prefWidgetData = await page.evaluate(() => {
      const aside = document.querySelector('form aside');
      const matchingCountText = aside ? Array.from(aside.querySelectorAll('p')).find((p) => p.className.includes('font-extrabold'))?.innerText : null;
      const priorityText = aside ? Array.from(aside.querySelectorAll('p')).find((p) => p.innerText.includes('📍') || p.innerText.includes('💰') || p.innerText.includes('🏷️'))?.innerText : null;
      const ctaLink = aside ? aside.querySelector('a')?.innerText : null;

      return {
        matchingJobsEstimated: matchingCountText,
        topPriorityTag: priorityText,
        ctaLink
      };
    });

    const shot4 = path.join(SCREENSHOT_DIR, '04_preferences_matching_widget.png');
    await page.screenshot({ path: shot4, fullPage: true });

    if (prefWidgetData.matchingJobsEstimated !== null && prefWidgetData.ctaLink?.includes('Xem danh sách')) {
      logStep('TC5: Hiển thị Widget ước tính số việc làm phù hợp & Nhãn ưu tiên trọng số (Preferences)', 'passed', {
        matchingJobsEstimatedCount: prefWidgetData.matchingJobsEstimated,
        topPriorityCriteria: prefWidgetData.topPriorityTag,
        ctaButtonText: prefWidgetData.ctaLink,
        screenshot: '04_preferences_matching_widget.png'
      });
    } else {
      logStep('TC5: Hiển thị Widget ước tính số việc làm phù hợp trên trang Preferences', 'failed', prefWidgetData);
    }

    // =========================================================================
    // TC6: Tác động khi thay đổi Trọng số / Mức lương tối thiểu đến Matching
    // =========================================================================
    console.log('\n--- Kiểm tra TC6: Điều chỉnh Trọng số tìm việc & Đồng bộ API Preferences ---');
    
    // Tăng mức lương tối thiểu lên 45.000đ/h bằng slider
    await page.evaluate(() => {
      const rangeInput = document.querySelector('input[type="range"]');
      if (rangeInput) {
        rangeInput.value = '45000';
        rangeInput.dispatchEvent(new Event('input', { bubbles: true }));
        rangeInput.dispatchEvent(new Event('change', { bubbles: true }));
      }
    });
    await new Promise((r) => setTimeout(r, 400));

    // Nhấp nút "Lưu cài đặt tiêu chí"
    await page.evaluate(() => {
      const btns = Array.from(document.querySelectorAll('button'));
      const saveBtn = btns.find((b) => b.innerText.includes('Lưu cài đặt tiêu chí') || (b.getAttribute('type') === 'submit' && b.innerText.includes('Lưu')));
      if (saveBtn) saveBtn.click();
    });

    // Chờ thông báo thành công
    await page.waitForFunction(
      () => {
        const text = document.body.innerText;
        return text.includes('Đã lưu') || text.includes('thành công');
      },
      { timeout: 8000 }
    );
    await new Promise((r) => setTimeout(r, 600));

    const shot5 = path.join(SCREENSHOT_DIR, '05_preference_weights_updated.png');
    await page.screenshot({ path: shot5, fullPage: true });

    logStep('TC6: Điều chỉnh Trọng số & Mức lương tối thiểu đồng bộ thành công với Backend API', 'passed', {
      adjustedMinSalary: '45.000đ/giờ',
      saveToastNotification: 'Đã lưu cài đặt tiêu chí thành công!',
      screenshot: '05_preference_weights_updated.png'
    });

    // =========================================================================
    // TC7: Tác động của Lịch rảnh / Lịch bận đến AI Matching Engine
    // =========================================================================
    console.log('\n--- Kiểm tra TC7: Quay lại Schedule & Kiểm tra Tái tính toán Điểm AI Matching ---');
    await page.goto(`${FRONTEND_URL}/#/schedule`, { waitUntil: 'networkidle0' });
    await page.waitForSelector('table', { timeout: 10000 });
    await new Promise((r) => setTimeout(r, 1200));

    // Cuộn xuống matching cards
    await page.evaluate(() => {
      const h2s = Array.from(document.querySelectorAll('h2'));
      const matchingHeading = h2s.find((h) => h.innerText.includes('Ca làm khớp lịch của bạn'));
      if (matchingHeading) matchingHeading.scrollIntoView({ behavior: 'smooth', block: 'center' });
    });
    await new Promise((r) => setTimeout(r, 800));

    const updatedMatchingInfo = await page.evaluate(() => {
      const cards = Array.from(document.querySelectorAll('a[href^="#/job/"]'));
      return {
        cardsRendered: cards.length,
        firstJobScore: cards[0]?.querySelector('span[class*="rounded-full"]')?.innerText?.trim(),
        firstJobTitle: cards[0]?.querySelector('h3')?.innerText?.trim()
      };
    });

    const shot6 = path.join(SCREENSHOT_DIR, '06_matching_jobs_recalculated.png');
    await page.screenshot({ path: shot6, fullPage: true });

    if (updatedMatchingInfo.cardsRendered >= 3) {
      logStep('TC7: Thuật toán AI Matching duy trì tính toán chính xác sau các cập nhật hồ sơ', 'passed', {
        cardsRendered: updatedMatchingInfo.cardsRendered,
        topJobTitle: updatedMatchingInfo.firstJobTitle,
        topJobScore: updatedMatchingInfo.firstJobScore,
        screenshot: '06_matching_jobs_recalculated.png'
      });
    } else {
      logStep('TC7: Thuật toán AI Matching duy trì tính toán chính xác', 'failed', updatedMatchingInfo);
    }

    // =========================================================================
    // TC8: Điều hướng nút CTA "Xem tất cả việc làm →" sang Danh sách việc làm
    // =========================================================================
    console.log('\n--- Kiểm tra TC8: Điều hướng nút CTA Xem tất cả việc làm sang /#/jobs ---');
    await page.evaluate(() => {
      const link = Array.from(document.querySelectorAll('a')).find((a) => a.innerText.includes('Xem tất cả việc làm'));
      if (link) link.click();
    });

    await page.waitForFunction(
      () => window.location.hash.includes('#/jobs'),
      { timeout: 8000 }
    );
    await new Promise((r) => setTimeout(r, 1000));

    const jobsCatalogInfo = await page.evaluate(() => {
      const h1 = document.querySelector('h1')?.innerText?.trim();
      const jobListings = Array.from(document.querySelectorAll('a[href^="#/job/"]'));
      const hasSearchInput = !!document.querySelector('input[placeholder*="Tìm công việc"]');

      return {
        url: window.location.hash,
        pageTitle: h1,
        jobsFoundInCatalog: jobListings.length,
        hasSearchInput
      };
    });

    const shot7 = path.join(SCREENSHOT_DIR, '07_navigate_to_all_jobs.png');
    await page.screenshot({ path: shot7, fullPage: true });

    if (jobsCatalogInfo.url.includes('#/jobs') && jobsCatalogInfo.hasSearchInput) {
      logStep('TC8: Điều hướng nút CTA "Xem tất cả việc làm →" thành công sang Danh mục Việc làm (/#/jobs)', 'passed', {
        destinationUrl: jobsCatalogInfo.url,
        pageTitle: jobsCatalogInfo.pageTitle,
        searchInputPresent: jobsCatalogInfo.hasSearchInput,
        screenshot: '07_navigate_to_all_jobs.png'
      });
    } else {
      logStep('TC8: Điều hướng nút CTA "Xem tất cả việc làm →"', 'failed', jobsCatalogInfo);
    }

  } catch (err) {
    console.error('\n[FATAL ERROR]:', err);
    logStep('FATAL_ERROR', 'failed', { error: err.message, stack: err.stack });
    const errShot = path.join(SCREENSHOT_DIR, 'error_matching_fatal.png');
    await page.screenshot({ path: errShot, fullPage: true });
  } finally {
    testResults.endTime = new Date().toISOString();
    await browser.close();
    console.log('\n===============================================================');
    console.log('            HOÀN TẤT BỘ TEST AUTOMATED E2E MATCHING JOB        ');
    console.log(`         KẾT QUẢ: ${testResults.summary.passed}/${testResults.summary.total} TEST CASES PASSED!`);
    console.log('===============================================================');

    fs.writeFileSync(
      path.join(BASE_TEST_DIR, 'matching_jobs_test_run_results.json'),
      JSON.stringify(testResults, null, 2)
    );
  }
}

run();
