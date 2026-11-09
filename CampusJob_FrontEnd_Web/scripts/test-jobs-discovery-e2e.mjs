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
  console.log('   BẮT ĐẦU E2E TEST: TÌM KIẾM, LỌC NÂNG CAO, SẮP XẾP & PHÂN TRANG ');
  console.log('===============================================================');

  // Khởi chạy Puppeteer Browser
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
    // =========================================================================
    // TC1: Khởi tạo Trang & Tải Danh mục Việc làm ban đầu (Trang 1 / 2, 12 jobs)
    // =========================================================================
    console.log('\n--- Kiểm tra TC1: Khởi tạo Trang & Tải Danh mục Việc làm ban đầu ---');
    await page.goto(`${FRONTEND_URL}/#/jobs`, { waitUntil: 'networkidle0' });
    await page.waitForSelector('h1', { timeout: 10000 });
    await new Promise((r) => setTimeout(r, 1200));

    const initialData = await page.evaluate(() => {
      const h1 = document.querySelector('h1')?.innerText?.trim();
      const countText = document.querySelector('p strong')?.innerText?.trim();
      const pageInfo = Array.from(document.querySelectorAll('span')).find((s) => s.innerText.includes('Trang '))?.innerText?.trim();
      const jobCards = Array.from(document.querySelectorAll('a[href^="#/job/"]'));
      const cardTitles = jobCards.map((c) => c.querySelector('h3')?.innerText?.trim()).filter(Boolean);
      const prevBtnDisabled = Array.from(document.querySelectorAll('button')).find((b) => b.getAttribute('aria-label') === 'Trang trước')?.hasAttribute('disabled');
      const nextBtnDisabled = Array.from(document.querySelectorAll('button')).find((b) => b.getAttribute('aria-label') === 'Trang sau')?.hasAttribute('disabled');

      return {
        h1,
        countText,
        pageInfo,
        renderedCardsCount: cardTitles.length,
        cardTitles,
        prevBtnDisabled,
        nextBtnDisabled
      };
    });

    const shot1 = path.join(SCREENSHOT_DIR, '01_jobs_initial_load.png');
    await page.screenshot({ path: shot1, fullPage: true });

    if (
      initialData.h1?.includes('Việc làm part-time sinh viên') &&
      initialData.pageInfo?.includes('Trang 1 / 2') &&
      initialData.renderedCardsCount === 6 &&
      initialData.prevBtnDisabled === true &&
      initialData.nextBtnDisabled === false
    ) {
      logStep('TC1: Khởi tạo Danh mục Việc làm ban đầu & Phân trang (Trang 1 / 2, 6 việc/trang)', 'passed', {
        pageTitle: initialData.h1,
        totalJobsBadge: initialData.countText,
        paginationIndicator: initialData.pageInfo,
        jobsOnPage1: initialData.renderedCardsCount,
        firstPageCardTitles: initialData.cardTitles,
        screenshot: '01_jobs_initial_load.png'
      });
    } else {
      logStep('TC1: Khởi tạo Danh mục Việc làm ban đầu & Phân trang', 'failed', initialData);
    }

    // =========================================================================
    // TC2: Tìm kiếm Theo Từ khóa (Keyword Text Search - "Barista")
    // =========================================================================
    console.log('\n--- Kiểm tra TC2: Tìm kiếm theo từ khóa "Barista" ---');
    await page.type('input[placeholder*="Tìm công việc"]', 'Barista', { delay: 15 });
    await page.click('button[type="submit"]');
    await new Promise((r) => setTimeout(r, 1000));

    const keywordSearchResult = await page.evaluate(() => {
      const chip = Array.from(document.querySelectorAll('div button')).find((b) => b.innerText.includes('Barista'))?.innerText?.trim();
      const countText = document.querySelector('p strong')?.innerText?.trim();
      const pageInfo = Array.from(document.querySelectorAll('span')).find((s) => s.innerText.includes('Trang '))?.innerText?.trim();
      const jobCards = Array.from(document.querySelectorAll('a[href^="#/job/"]'));
      const cardTitles = jobCards.map((c) => c.querySelector('h3')?.innerText?.trim()).filter(Boolean);

      return {
        chip,
        countText,
        pageInfo,
        renderedCardsCount: cardTitles.length,
        cardTitles
      };
    });

    const shot2 = path.join(SCREENSHOT_DIR, '02_keyword_search_barista.png');
    await page.screenshot({ path: shot2, fullPage: true });

    if (
      keywordSearchResult.chip?.includes('Barista') &&
      keywordSearchResult.cardTitles.some((t) => t.includes('Barista')) &&
      keywordSearchResult.pageInfo?.includes('Trang 1 / 1')
    ) {
      logStep('TC2: Tìm kiếm Việc làm theo Từ khóa ("Barista") & Render Chip lọc', 'passed', {
        searchKeyword: 'Barista',
        appliedFilterChip: keywordSearchResult.chip,
        matchedJobsCount: keywordSearchResult.countText,
        matchedCardTitles: keywordSearchResult.cardTitles,
        screenshot: '02_keyword_search_barista.png'
      });
    } else {
      logStep('TC2: Tìm kiếm Việc làm theo Từ khóa ("Barista")', 'failed', keywordSearchResult);
    }

    // =========================================================================
    // TC3: Xóa Filter Chip & Phục hồi Toàn bộ Danh sách (Clear Chip)
    // =========================================================================
    console.log('\n--- Kiểm tra TC3: Xóa Filter Chip & Phục hồi danh sách ---');
    await page.evaluate(() => {
      const chipBtn = Array.from(document.querySelectorAll('div button')).find((b) => b.innerText.includes('Barista'));
      if (chipBtn) chipBtn.click();
    });
    await new Promise((r) => setTimeout(r, 1000));

    const clearedResult = await page.evaluate(() => {
      const chips = Array.from(document.querySelectorAll('div button')).filter((b) => b.innerText.includes('Từ khóa:'));
      const countText = document.querySelector('p strong')?.innerText?.trim();
      const pageInfo = Array.from(document.querySelectorAll('span')).find((s) => s.innerText.includes('Trang '))?.innerText?.trim();
      const searchInputValue = document.querySelector('input[placeholder*="Tìm công việc"]')?.value;

      return {
        activeKeywordChipsCount: chips.length,
        countText,
        pageInfo,
        searchInputValue
      };
    });

    const shot3 = path.join(SCREENSHOT_DIR, '03_clear_filter_chip.png');
    await page.screenshot({ path: shot3, fullPage: true });

    if (clearedResult.activeKeywordChipsCount === 0 && clearedResult.pageInfo?.includes('Trang 1 / 2')) {
      logStep('TC3: Xóa Filter Chip ("×") & Tự động phục hồi Danh sách việc làm ban đầu', 'passed', {
        activeChipsRemaining: clearedResult.activeKeywordChipsCount,
        restoredCount: clearedResult.countText,
        restoredPagination: clearedResult.pageInfo,
        screenshot: '03_clear_filter_chip.png'
      });
    } else {
      logStep('TC3: Xóa Filter Chip ("×") & Phục hồi danh sách', 'failed', clearedResult);
    }

    // =========================================================================
    // TC4: Lọc Theo Khu vực / Quận Huyện (District / Area Filter)
    // =========================================================================
    console.log('\n--- Kiểm tra TC4: Lọc theo Khu vực "Cầu Giấy" ---');
    await page.select('select[aria-label="Khu vực"]', 'Cầu Giấy');
    await page.click('button[type="submit"]');
    await new Promise((r) => setTimeout(r, 1000));

    const areaFilterResult = await page.evaluate(() => {
      const chip = Array.from(document.querySelectorAll('div button')).find((b) => b.innerText.includes('Khu vực: Cầu Giấy'))?.innerText?.trim();
      const countText = document.querySelector('p strong')?.innerText?.trim();
      const jobCards = Array.from(document.querySelectorAll('a[href^="#/job/"]'));
      const locations = jobCards.map((c) => c.innerText);

      return {
        chip,
        countText,
        renderedCount: jobCards.length,
        allMatchDistrict: locations.every((loc) => loc.includes('Cầu Giấy') || loc.includes('Hà Nội'))
      };
    });

    const shot4 = path.join(SCREENSHOT_DIR, '04_area_filter_cau_giay.png');
    await page.screenshot({ path: shot4, fullPage: true });

    if (areaFilterResult.chip?.includes('Cầu Giấy') && areaFilterResult.renderedCount > 0) {
      logStep('TC4: Lọc Việc làm theo Khu vực / Quận huyện ("Cầu Giấy")', 'passed', {
        selectedArea: 'Cầu Giấy',
        areaFilterChip: areaFilterResult.chip,
        jobsInAreaCount: areaFilterResult.countText,
        screenshot: '04_area_filter_cau_giay.png'
      });
    } else {
      logStep('TC4: Lọc Việc làm theo Khu vực / Quận huyện', 'failed', areaFilterResult);
    }

    // =========================================================================
    // TC5: Lọc Nâng cao Theo Ngành nghề (Category Filter - "Thiết kế và công nghệ")
    // =========================================================================
    console.log('\n--- Kiểm tra TC5: Lọc nâng cao theo Ngành nghề ---');
    // Đặt lại bộ lọc và khu vực về mặc định
    await page.evaluate(() => {
      const resetBtn = Array.from(document.querySelectorAll('button')).find((b) =>
        b.innerText.toLowerCase().includes('xóa tất cả') || b.innerText.toLowerCase().includes('đặt lại')
      );
      if (resetBtn) resetBtn.click();
      const areaSelect = document.querySelector('select[aria-label="Khu vực"]');
      if (areaSelect) {
        areaSelect.value = '';
        areaSelect.dispatchEvent(new Event('change', { bubbles: true }));
      }
    });
    await new Promise((r) => setTimeout(r, 600));

    // Nhấp nút "+ Xem thêm" để mở rộng toàn bộ danh mục ngành nghề
    await page.evaluate(() => {
      const moreBtn = Array.from(document.querySelectorAll('button')).find((b) => b.innerText.includes('Xem thêm'));
      if (moreBtn) moreBtn.click();
    });
    await new Promise((r) => setTimeout(r, 400));

    // Nhấp chọn ngành nghề "Thiết kế và công nghệ"
    await page.evaluate(() => {
      const labels = Array.from(document.querySelectorAll('label'));
      const catLabel = labels.find((l) => l.innerText.includes('Thiết kế và công nghệ'));
      const checkbox = catLabel?.querySelector('input[type="checkbox"]');
      if (checkbox) checkbox.click();
    });
    await new Promise((r) => setTimeout(r, 1000));

    const categoryFilterResult = await page.evaluate(() => {
      const chip = Array.from(document.querySelectorAll('div button')).find((b) => b.innerText.includes('Ngành: Thiết kế và công nghệ'))?.innerText?.trim();
      const countText = document.querySelector('p strong')?.innerText?.trim();
      const jobCards = Array.from(document.querySelectorAll('a[href^="#/job/"]'));
      const cardTitles = jobCards.map((c) => c.querySelector('h3')?.innerText?.trim()).filter(Boolean);

      return {
        chip,
        countText,
        cardTitles
      };
    });

    const shot5 = path.join(SCREENSHOT_DIR, '05_category_filter_design.png');
    await page.screenshot({ path: shot5, fullPage: true });

    if (
      categoryFilterResult.chip?.includes('Thiết kế và công nghệ') &&
      categoryFilterResult.cardTitles.some((t) => t.includes('Thiết kế') || t.includes('Lập trình viên'))
    ) {
      logStep('TC5: Lọc Nâng cao theo Ngành nghề ("Thiết kế và công nghệ")', 'passed', {
        selectedCategory: 'Thiết kế và công nghệ',
        categoryFilterChip: categoryFilterResult.chip,
        matchedJobsCount: categoryFilterResult.countText,
        matchedJobTitles: categoryFilterResult.cardTitles,
        screenshot: '05_category_filter_design.png'
      });
    } else {
      logStep('TC5: Lọc Nâng cao theo Ngành nghề', 'failed', categoryFilterResult);
    }

    // =========================================================================
    // TC6: Lọc Theo Khoảng Mức Lương ("Trên 40.000đ/giờ")
    // =========================================================================
    console.log('\n--- Kiểm tra TC6: Lọc theo Khoảng Mức lương ("Trên 40.000đ/giờ") ---');
    // Xóa bộ lọc cũ và reset khu vực
    await page.evaluate(() => {
      const resetBtn = Array.from(document.querySelectorAll('button')).find((b) =>
        b.innerText.toLowerCase().includes('xóa tất cả') || b.innerText.toLowerCase().includes('đặt lại')
      );
      if (resetBtn) resetBtn.click();
      const areaSelect = document.querySelector('select[aria-label="Khu vực"]');
      if (areaSelect) {
        areaSelect.value = '';
        areaSelect.dispatchEvent(new Event('change', { bubbles: true }));
      }
    });
    await new Promise((r) => setTimeout(r, 600));

    // Chọn radio "Trên 40.000đ/giờ"
    await page.evaluate(() => {
      const labels = Array.from(document.querySelectorAll('label'));
      const payLabel = labels.find((l) => l.innerText.includes('Trên 40.000đ/giờ'));
      const radio = payLabel?.querySelector('input[type="radio"]');
      if (radio) radio.click();
    });
    await new Promise((r) => setTimeout(r, 1000));

    const salaryFilterResult = await page.evaluate(() => {
      const chip = Array.from(document.querySelectorAll('div button')).find((b) => b.innerText.includes('Trên 40.000đ/giờ'))?.innerText?.trim();
      const countText = document.querySelector('p strong')?.innerText?.trim();
      const jobCards = Array.from(document.querySelectorAll('a[href^="#/job/"]'));
      const salaryPills = jobCards.map((c) => Array.from(c.querySelectorAll('span')).find((s) => s.innerText.includes('đ/giờ'))?.innerText?.trim()).filter(Boolean);

      return {
        chip,
        countText,
        renderedCount: jobCards.length,
        salaryPills
      };
    });

    const shot6 = path.join(SCREENSHOT_DIR, '06_salary_range_high.png');
    await page.screenshot({ path: shot6, fullPage: true });

    if (salaryFilterResult.chip?.includes('Trên 40.000đ/giờ') && salaryFilterResult.renderedCount >= 3) {
      logStep('TC6: Lọc Việc làm theo Mức lương ("Trên 40.000đ/giờ")', 'passed', {
        selectedSalaryRange: 'Trên 40.000đ/giờ',
        salaryFilterChip: salaryFilterResult.chip,
        highPayingJobsCount: salaryFilterResult.countText,
        salariesSample: salaryFilterResult.salaryPills,
        screenshot: '06_salary_range_high.png'
      });
    } else {
      logStep('TC6: Lọc Việc làm theo Mức lương', 'failed', salaryFilterResult);
    }

    // =========================================================================
    // TC7: Sắp xếp Việc làm theo Lương cao nhất (Sort by Salary Descending)
    // =========================================================================
    console.log('\n--- Kiểm tra TC7: Sắp xếp theo Lương cao nhất ---');
    // Xóa bộ lọc cũ để xem toàn bộ danh mục sắp xếp
    await page.evaluate(() => {
      const resetBtn = Array.from(document.querySelectorAll('button')).find((b) =>
        b.innerText.toLowerCase().includes('xóa tất cả') || b.innerText.toLowerCase().includes('đặt lại')
      );
      if (resetBtn) resetBtn.click();
      const areaSelect = document.querySelector('select[aria-label="Khu vực"]');
      if (areaSelect) {
        areaSelect.value = '';
        areaSelect.dispatchEvent(new Event('change', { bubbles: true }));
      }
    });
    await new Promise((r) => setTimeout(r, 600));

    // Chọn sắp xếp "Lương cao nhất"
    await page.evaluate(() => {
      const selects = Array.from(document.querySelectorAll('select'));
      const sortSelect = selects.find((s) => Array.from(s.options).some((o) => o.value === 'pay'));
      if (sortSelect) {
        sortSelect.value = 'pay';
        sortSelect.dispatchEvent(new Event('change', { bubbles: true }));
      }
    });
    await new Promise((r) => setTimeout(r, 1200));

    const sortResult = await page.evaluate(() => {
      const jobCards = Array.from(document.querySelectorAll('a[href^="#/job/"]'));
      const topJobTitle = jobCards[0]?.querySelector('h3')?.innerText?.trim();
      const topJobSalary = Array.from(jobCards[0]?.querySelectorAll('span') || []).find((s) => s.innerText.includes('đ/giờ'))?.innerText?.trim();
      const secondJobTitle = jobCards[1]?.querySelector('h3')?.innerText?.trim();
      const secondJobSalary = Array.from(jobCards[1]?.querySelectorAll('span') || []).find((s) => s.innerText.includes('đ/giờ'))?.innerText?.trim();

      return {
        topJobTitle,
        topJobSalary,
        secondJobTitle,
        secondJobSalary,
        renderedCount: jobCards.length
      };
    });

    const shot7 = path.join(SCREENSHOT_DIR, '07_sorted_by_salary_desc.png');
    await page.screenshot({ path: shot7, fullPage: true });

    if (sortResult.topJobSalary?.includes('85.000') && sortResult.secondJobSalary?.includes('70.000')) {
      logStep('TC7: Sắp xếp Danh mục theo "Lương cao nhất" (Thứ tự giảm dần chính xác)', 'passed', {
        sortBy: 'pay (Lương cao nhất)',
        rank1Job: { title: sortResult.topJobTitle, salary: sortResult.topJobSalary },
        rank2Job: { title: sortResult.secondJobTitle, salary: sortResult.secondJobSalary },
        screenshot: '07_sorted_by_salary_desc.png'
      });
    } else {
      logStep('TC7: Sắp xếp Danh mục theo "Lương cao nhất"', 'failed', sortResult);
    }

    // =========================================================================
    // TC8: Chuyển trang Phân trang (Pagination Controls: Trang 1 -> Trang 2 -> Trang 1)
    // =========================================================================
    console.log('\n--- Kiểm tra TC8: Chuyển trang phân trang (Trang 1 -> Trang 2) ---');
    // Nhấp vào nút trang "2"
    await page.evaluate(() => {
      const pageBtns = Array.from(document.querySelectorAll('button')).filter((b) => b.innerText.trim() === '2');
      if (pageBtns.length > 0) pageBtns[0].click();
    });
    await new Promise((r) => setTimeout(r, 1000));

    const page2Data = await page.evaluate(() => {
      const pageInfo = Array.from(document.querySelectorAll('span')).find((s) => s.innerText.includes('Trang '))?.innerText?.trim();
      const jobCards = Array.from(document.querySelectorAll('a[href^="#/job/"]'));
      const cardTitles = jobCards.map((c) => c.querySelector('h3')?.innerText?.trim()).filter(Boolean);
      const isBtn2Active = Array.from(document.querySelectorAll('button')).find((b) => b.innerText.trim() === '2')?.className.includes('bg-brand');
      const prevBtnDisabled = Array.from(document.querySelectorAll('button')).find((b) => b.getAttribute('aria-label') === 'Trang trước')?.hasAttribute('disabled');
      const nextBtnDisabled = Array.from(document.querySelectorAll('button')).find((b) => b.getAttribute('aria-label') === 'Trang sau')?.hasAttribute('disabled');

      return {
        pageInfo,
        renderedCount: cardTitles.length,
        cardTitles,
        isBtn2Active,
        prevBtnDisabled,
        nextBtnDisabled
      };
    });

    const shot8 = path.join(SCREENSHOT_DIR, '08_pagination_page_2.png');
    await page.screenshot({ path: shot8, fullPage: true });

    // Nhấp nút Previous (‹) quay về trang 1
    await page.evaluate(() => {
      const prevBtn = Array.from(document.querySelectorAll('button')).find((b) => b.getAttribute('aria-label') === 'Trang trước');
      if (prevBtn) prevBtn.click();
    });
    await new Promise((r) => setTimeout(r, 800));

    const backToPage1 = await page.evaluate(() => {
      return Array.from(document.querySelectorAll('span')).find((s) => s.innerText.includes('Trang '))?.innerText?.trim();
    });

    if (
      page2Data.pageInfo?.includes('Trang 2 / 2') &&
      page2Data.isBtn2Active === true &&
      page2Data.renderedCount === 6 &&
      page2Data.nextBtnDisabled === true &&
      backToPage1?.includes('Trang 1 / 2')
    ) {
      logStep('TC8: Điều khiển Phân trang (Trang 1 -> Trang 2, Nút số & Nút ‹ / ›)', 'passed', {
        page2Indicator: page2Data.pageInfo,
        button2HighlightedActive: page2Data.isBtn2Active,
        jobsOnPage2Count: page2Data.renderedCount,
        nextButtonDisabledOnLastPage: page2Data.nextBtnDisabled,
        backToPage1Verified: backToPage1,
        screenshot: '08_pagination_page_2.png'
      });
    } else {
      logStep('TC8: Điều khiển Phân trang (Trang 1 -> Trang 2)', 'failed', { page2Data, backToPage1 });
    }

    // =========================================================================
    // TC9: Trạng thái Trống khi Không có kết quả & Nút Xóa bộ lọc (Empty State)
    // =========================================================================
    console.log('\n--- Kiểm tra TC9: Trạng thái Trống (Empty State) ---');
    await page.click('input[placeholder*="Tìm công việc"]', { clickCount: 3 });
    await page.keyboard.press('Backspace');
    await page.type('input[placeholder*="Tìm công việc"]', 'TừKhóaKhôngTồnTại99999', { delay: 10 });
    await page.click('button[type="submit"]');
    await new Promise((r) => setTimeout(r, 1000));

    const emptyStateData = await page.evaluate(() => {
      const emptyTitle = document.querySelector('div[class*="border-dashed"] p[class*="font-bold"]')?.innerText?.trim();
      const emptySubtitle = document.querySelector('div[class*="border-dashed"] p[class*="text-ink-soft"]')?.innerText?.trim();
      const clearBtn = Array.from(document.querySelectorAll('button')).find((b) => b.innerText.includes('Xóa tất cả bộ lọc'))?.innerText?.trim();

      return {
        emptyTitle,
        emptySubtitle,
        hasClearButton: !!clearBtn
      };
    });

    const shot9 = path.join(SCREENSHOT_DIR, '09_jobs_empty_state.png');
    await page.screenshot({ path: shot9, fullPage: true });

    // Nhấp nút "Xóa tất cả bộ lọc" từ Empty State
    await page.evaluate(() => {
      const clearBtn = Array.from(document.querySelectorAll('button')).find((b) =>
        b.innerText.toLowerCase().includes('xóa tất cả bộ lọc')
      );
      if (clearBtn) clearBtn.click();
    });
    await new Promise((r) => setTimeout(r, 1000));

    const restoredCountAfterEmpty = await page.evaluate(() => {
      return document.querySelector('p strong')?.innerText?.trim();
    });

    if (
      emptyStateData.emptyTitle?.includes('Không tìm thấy công việc phù hợp') &&
      emptyStateData.hasClearButton &&
      restoredCountAfterEmpty?.includes('12 việc làm')
    ) {
      logStep('TC9: Hiển thị Empty State khi không có kết quả & Phục hồi qua nút "Xóa tất cả bộ lọc"', 'passed', {
        emptyTitle: emptyStateData.emptyTitle,
        emptySubtitle: emptyStateData.emptySubtitle,
        clearButtonPresent: emptyStateData.hasClearButton,
        restoredAfterClear: restoredCountAfterEmpty,
        screenshot: '09_jobs_empty_state.png'
      });
    } else {
      logStep('TC9: Hiển thị Empty State khi không có kết quả', 'failed', { emptyStateData, restoredCountAfterEmpty });
    }

  } catch (err) {
    console.error('\n[FATAL ERROR]:', err);
    logStep('FATAL_ERROR', 'failed', { error: err.message, stack: err.stack });
    const errShot = path.join(SCREENSHOT_DIR, 'error_jobs_discovery_fatal.png');
    await page.screenshot({ path: errShot, fullPage: true });
  } finally {
    testResults.endTime = new Date().toISOString();
    await browser.close();
    console.log('\n===============================================================');
    console.log('         HOÀN TẤT BỘ TEST AUTOMATED E2E JOBS DISCOVERY         ');
    console.log(`         KẾT QUẢ: ${testResults.summary.passed}/${testResults.summary.total} TEST CASES PASSED!`);
    console.log('===============================================================');

    fs.writeFileSync(
      path.join(BASE_TEST_DIR, 'jobs_discovery_test_run_results.json'),
      JSON.stringify(testResults, null, 2)
    );
  }
}

run();
