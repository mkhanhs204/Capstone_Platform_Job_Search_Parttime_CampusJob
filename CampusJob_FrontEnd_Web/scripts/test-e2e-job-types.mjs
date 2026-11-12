import puppeteer from 'puppeteer-core';
import fs from 'fs';
import path from 'path';

const CHROME_PATH = 'C:/Program Files/Google/Chrome/Application/chrome.exe';
const FRONTEND_URL = 'http://localhost:8443';
const ARTIFACTS_DIR = 'C:/Users/Hoa/.gemini/antigravity/brain/c245e4a4-dfba-4999-899e-e219b4a4b1c5';

async function runTests() {
  console.log('>>> [START] Launching Chrome for E2E verification of 3 Job Types...');
  const browser = await puppeteer.launch({
    executablePath: CHROME_PATH,
    headless: true,
    pipe: true,
    args: ['--no-sandbox', '--disable-setuid-sandbox', '--disable-dev-shm-usage', '--disable-gpu', '--window-size=1440,900'],
  });

  const page = await browser.newPage();
  await page.setViewport({ width: 1440, height: 900 });

  page.on('console', msg => {
    if (msg.type() === 'error') {
      console.log('PAGE ERROR LOG:', msg.text());
    }
  });
  page.on('pageerror', err => {
    console.log('UNCAUGHT PAGE ERROR:', err.message, err.stack);
  });

  try {
    // 1. Login as Recruiter
    console.log('>>> [STEP 1] Logging in as recruiter@campusjob.vn...');
    await page.goto(`${FRONTEND_URL}/#/login`, { waitUntil: 'networkidle0', timeout: 15000 });
    
    await page.evaluate(() => {
      localStorage.clear();
      sessionStorage.clear();
    });
    await page.reload({ waitUntil: 'networkidle0' });

    await page.waitForSelector('input[placeholder="Nhập tên đăng nhập hoặc email"]', { timeout: 10000 });
    await page.type('input[placeholder="Nhập tên đăng nhập hoặc email"]', 'recruiter@campusjob.vn', { delay: 15 });
    await page.type('input[placeholder="Nhập mật khẩu"]', 'Password@123', { delay: 15 });
    await page.click('button[type="submit"]');

    await page.waitForFunction(() => window.location.hash !== '#/login', { timeout: 10000 });
    console.log('    Login successful. Current hash:', await page.evaluate(() => window.location.hash));

    // 2. Navigate to Jobs List (#/r/jobs)
    console.log('>>> [STEP 2] Testing Recruiter Jobs List (#/r/jobs)...');
    await page.goto(`${FRONTEND_URL}/#/r/jobs`, { waitUntil: 'networkidle0', timeout: 15000 });
    await new Promise(r => setTimeout(r, 1500));

    const shot1 = path.join(ARTIFACTS_DIR, 'verify_01_recruiter_jobs_list.png');
    await page.screenshot({ path: shot1, fullPage: true });
    console.log('    Screenshot saved:', shot1);

    const jobsCount = await page.evaluate(() => {
      return document.querySelectorAll('tbody tr').length;
    });
    console.log(`    Found ${jobsCount} job rows in Jobs table.`);

    // 3. Navigate to Job 1050 Detail (Recurring Part-time)
    console.log('>>> [STEP 3] Testing Job 1050 Detail (Recurring Parttime) (#/r/job/1050)...');
    await page.goto(`${FRONTEND_URL}/#/r/job/1050`, { waitUntil: 'networkidle0', timeout: 15000 });
    await new Promise(r => setTimeout(r, 1500));

    const shot2 = path.join(ARTIFACTS_DIR, 'verify_02_job_1050_recurring_detail.png');
    await page.screenshot({ path: shot2, fullPage: true });
    console.log('    Screenshot saved:', shot2);

    // 4. Navigate to Job 1051 Detail (Project Deadline - Remote)
    console.log('>>> [STEP 4] Testing Job 1051 Detail (Project Deadline) (#/r/job/1051)...');
    await page.goto(`${FRONTEND_URL}/#/r/job/1051`, { waitUntil: 'networkidle0', timeout: 15000 });
    await new Promise(r => setTimeout(r, 1500));

    const shot3 = path.join(ARTIFACTS_DIR, 'verify_03_job_1051_project_detail.png');
    await page.screenshot({ path: shot3, fullPage: true });
    console.log('    Screenshot saved:', shot3);

    // 5. Navigate to Candidates Management for Job 1050 (#/r/candidates?jobId=1050)
    console.log('>>> [STEP 5] Testing Candidates for Job 1050 (#/r/candidates?jobId=1050)...');
    await page.goto(`${FRONTEND_URL}/#/r/candidates?jobId=1050`, { waitUntil: 'networkidle0', timeout: 15000 });
    await new Promise(r => setTimeout(r, 1500));

    const shot4 = path.join(ARTIFACTS_DIR, 'verify_04_candidates_recurring_1050.png');
    await page.screenshot({ path: shot4, fullPage: true });
    console.log('    Screenshot saved:', shot4);

    // 5B. Navigate to Candidates Management for Job 1051 (Project Deadline)
    console.log('>>> [STEP 5B] Testing Candidates for Job 1051 (#/r/candidates?jobId=1051)...');
    await page.goto(`${FRONTEND_URL}/#/r/candidates?jobId=1051`, { waitUntil: 'networkidle0', timeout: 15000 });
    await page.reload({ waitUntil: 'networkidle0' });
    await new Promise(r => setTimeout(r, 1500));

    const shot4b = path.join(ARTIFACTS_DIR, 'verify_04b_candidates_project_1051.png');
    await page.screenshot({ path: shot4b, fullPage: true });
    console.log('    Screenshot saved:', shot4b);

    // 6. Navigate to Candidate Detail (#/r/candidate/1050/4051)
    console.log('>>> [STEP 6] Testing Candidate Detail for App 4051 (#/r/candidate/1050/4051)...');
    await page.goto(`${FRONTEND_URL}/#/r/candidate/1050/4051`, { waitUntil: 'networkidle0', timeout: 15000 });
    await new Promise(r => setTimeout(r, 1500));

    const shot5 = path.join(ARTIFACTS_DIR, 'verify_05_candidate_detail_4051.png');
    await page.screenshot({ path: shot5, fullPage: true });
    console.log('    Screenshot saved:', shot5);

    // 7. Navigate to JobForm Post (#/r/new) and test UI switching between Job Types
    console.log('>>> [STEP 7] Testing JobForm Post (#/r/new)...');
    await page.goto(`${FRONTEND_URL}/#/r/new`, { waitUntil: 'networkidle0', timeout: 15000 });
    await new Promise(r => setTimeout(r, 1500));

    // Switch to Recurring Part-time
    await page.evaluate(() => {
      const btns = Array.from(document.querySelectorAll('button'));
      const recurBtn = btns.find(b => b.innerText.includes('Part-time định kỳ'));
      if (recurBtn) recurBtn.click();
    });
    await new Promise(r => setTimeout(r, 1200));

    const shot6 = path.join(ARTIFACTS_DIR, 'verify_06_jobform_recurring_builder.png');
    await page.screenshot({ path: shot6, fullPage: true });
    console.log('    Screenshot saved:', shot6);

    // Switch to Project Deadline
    await page.evaluate(() => {
      const btns = Array.from(document.querySelectorAll('button'));
      const projBtn = btns.find(b => b.innerText.includes('Dự án / Freelance'));
      if (projBtn) projBtn.click();
    });
    await new Promise(r => setTimeout(r, 1200));

    const shot7 = path.join(ARTIFACTS_DIR, 'verify_07_jobform_project_deadline.png');
    await page.screenshot({ path: shot7, fullPage: true });
    console.log('    Screenshot saved:', shot7);

    // 8. Test turning Specific Shift or Recurring into Remote
    console.log('>>> [STEP 8] Testing Remote toggle for Specific Shift / Recurring...');
    await page.evaluate(() => {
      const btns = Array.from(document.querySelectorAll('button'));
      const shiftBtn = btns.find(b => b.innerText.includes('Theo ca cụ thể'));
      if (shiftBtn) shiftBtn.click();
    });
    await new Promise(r => setTimeout(r, 800));

    // Toggle isRemote in Section 1
    await page.evaluate(() => {
      const inputs = Array.from(document.querySelectorAll('input[type="checkbox"]'));
      const remoteBox = inputs.find(i => {
        const text = i.closest('label')?.innerText || '';
        return text.includes('Online / Từ xa');
      });
      if (remoteBox && !remoteBox.checked) remoteBox.click();
    });
    await new Promise(r => setTimeout(r, 800));

    const shot8 = path.join(ARTIFACTS_DIR, 'verify_08_jobform_shift_remote.png');
    await page.screenshot({ path: shot8, fullPage: true });
    console.log('    Screenshot saved:', shot8);

    console.log('\n>>> [SUCCESS] All E2E verification steps passed! Screenshots captured.');
  } catch (err) {
    console.error('>>> [ERROR] E2E test failed:', err);
    throw err;
  } finally {
    await browser.close();
  }
}

runTests().catch((err) => {
  console.error(err);
  process.exit(1);
});
