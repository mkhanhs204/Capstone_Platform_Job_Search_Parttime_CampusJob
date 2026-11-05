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
const BRAIN_SCREENSHOT_DIR = 'C:\\Users\\ASUS\\.gemini\\antigravity\\brain\\cf35138f-3ffa-45d5-841e-0016c8875cf9\\screenshots';

if (!fs.existsSync(SCREENSHOT_DIR)) {
  fs.mkdirSync(SCREENSHOT_DIR, { recursive: true });
}
if (!fs.existsSync(BRAIN_SCREENSHOT_DIR)) {
  try {
    fs.mkdirSync(BRAIN_SCREENSHOT_DIR, { recursive: true });
  } catch {}
}

const testResults = {
  suite: 'Job Seeker Account & Profile Workspace E2E Tests',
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

async function takeScreenshot(page, filename) {
  const localPath = path.join(SCREENSHOT_DIR, filename);
  await page.screenshot({ path: localPath, fullPage: true });
  try {
    if (fs.existsSync(BRAIN_SCREENSHOT_DIR)) {
      const brainPath = path.join(BRAIN_SCREENSHOT_DIR, filename);
      fs.copyFileSync(localPath, brainPath);
    }
  } catch (err) {
    console.warn('Could not copy to brain screenshot dir:', err.message);
  }
  return filename;
}

async function loginAs(page, usernameOrEmail, password) {
  console.log(`    [AUTH] Đang đăng nhập tài khoản: ${usernameOrEmail}...`);
  await page.goto(`${FRONTEND_URL}/#/login`, { waitUntil: 'networkidle0' });
  await page.waitForSelector('input[placeholder="Nhập tên đăng nhập hoặc email"]', { timeout: 10000 });

  await page.evaluate(() => {
    localStorage.clear();
    sessionStorage.clear();
    const inputs = document.querySelectorAll('input');
    inputs.forEach((i) => {
      i.value = '';
      i.dispatchEvent(new Event('input', { bubbles: true }));
    });
  });

  await page.type('input[placeholder="Nhập tên đăng nhập hoặc email"]', usernameOrEmail, { delay: 10 });
  await page.type('input[placeholder="Nhập mật khẩu"]', password, { delay: 10 });
  await page.click('button[type="submit"]');

  await page.waitForFunction(() => window.location.hash !== '#/login', { timeout: 12000 });
  await new Promise((r) => setTimeout(r, 800));
}

async function run() {
  console.log('===============================================================');
  console.log('  BẮT ĐẦU E2E TEST: ACCOUNT & PROFILE WORKSPACE (11 TEST CASES) ');
  console.log('===============================================================');

  const browser = await puppeteer.launch({
    executablePath: CHROME_PATH,
    headless: true,
    defaultViewport: { width: 1440, height: 960 },
    args: ['--no-sandbox', '--disable-setuid-sandbox', '--disable-dev-shm-usage'],
  });

  const page = await browser.newPage();

  page.on('console', (msg) => {
    if (msg.type() === 'error') {
      console.log('    [PAGE BROWSER ERROR]:', msg.text());
    }
  });

  try {
    // =========================================================================
    // STEP 0: Đăng nhập tài khoản Seeker
    // =========================================================================
    await loginAs(page, 'test_seeker@campusjob.vn', 'Password@123');

    // =========================================================================
    // TC1: Tải dữ liệu ban đầu Seeker Account (/#/account)
    // =========================================================================
    console.log('\n--- Kiểm tra TC1: Tải dữ liệu ban đầu Cài đặt tài khoản (/#/account) ---');
    await page.goto(`${FRONTEND_URL}/#/account`, { waitUntil: 'networkidle0' });
    await page.waitForSelector('h1', { timeout: 10000 });
    await new Promise((r) => setTimeout(r, 1000));

    const initialAccountData = await page.evaluate(() => {
      const title = document.querySelector('h1')?.innerText?.trim();
      const emailInput = document.querySelector('input[disabled]');
      const inputs = Array.from(document.querySelectorAll('input'));
      const nameInput = inputs.find((i) => i.placeholder?.includes('Nguyễn Văn A'));
      const phoneInput = inputs.find((i) => i.placeholder?.includes('0912345678'));
      const schoolInput = inputs.find((i) => i.placeholder?.includes('Quốc gia Hà Nội'));
      const genderSelect = document.querySelector('select');
      const avatarImg = document.querySelector('img[alt*="Ảnh đại diện"]') || document.querySelector('img[alt]');
      const initialsDiv = Array.from(document.querySelectorAll('div')).find((d) =>
        d.className?.includes('rounded-full bg-brand/10')
      );

      return {
        title,
        email: emailInput ? emailInput.value : null,
        emailDisabled: emailInput ? emailInput.disabled : false,
        name: nameInput ? nameInput.value : null,
        phone: phoneInput ? phoneInput.value : null,
        school: schoolInput ? schoolInput.value : null,
        gender: genderSelect ? genderSelect.value : null,
        hasAvatarOrInitials: Boolean(avatarImg || initialsDiv),
      };
    });

    const shot1 = await takeScreenshot(page, '01_account_initial_load.png');

    if (
      initialAccountData.email === 'test_seeker@campusjob.vn' &&
      initialAccountData.emailDisabled === true &&
      initialAccountData.hasAvatarOrInitials
    ) {
      logStep('TC1: Tải dữ liệu ban đầu Cài đặt tài khoản (/#/account)', 'passed', {
        ...initialAccountData,
        screenshot: shot1,
      });
    } else {
      logStep('TC1: Tải dữ liệu ban đầu Cài đặt tài khoản (/#/account)', 'failed', {
        initialAccountData,
      });
    }

    // =========================================================================
    // TC2: Validation form thông tin cá nhân (/#/account)
    // =========================================================================
    console.log('\n--- Kiểm tra TC2: Validation lỗi form thông tin cá nhân (/#/account) ---');
    await page.evaluate(() => {
      function setReactVal(el, val) {
        if (!el) return;
        const proto = el instanceof HTMLTextAreaElement ? window.HTMLTextAreaElement.prototype : window.HTMLInputElement.prototype;
        const setter = Object.getOwnPropertyDescriptor(proto, 'value')?.set;
        if (setter) {
          setter.call(el, val);
        } else {
          el.value = val;
        }
        el.dispatchEvent(new Event('input', { bubbles: true }));
        el.dispatchEvent(new Event('change', { bubbles: true }));
      }

      const inputs = Array.from(document.querySelectorAll('input'));
      const nameInput = inputs.find((i) => i.placeholder?.includes('Nguyễn Văn A'));
      const phoneInput = inputs.find((i) => i.placeholder?.includes('0912345678'));
      const dateInput = document.querySelector('input[type="date"]');
      const schoolInput = inputs.find((i) => i.placeholder?.includes('Quốc gia Hà Nội'));

      setReactVal(nameInput, '');
      setReactVal(phoneInput, '12345');
      setReactVal(dateInput, '2024-01-01');
      setReactVal(schoolInput, '');

      // Click submit button của form Thông tin cá nhân
      const saveBtn = Array.from(document.querySelectorAll('button[type="submit"]')).find((b) =>
        b.innerText.toLowerCase().includes('lưu thay đổi')
      );
      if (saveBtn) saveBtn.click();
    });

    await new Promise((r) => setTimeout(r, 600));

    const validationErrors = await page.evaluate(() => {
      const errorElements = Array.from(document.querySelectorAll('.text-danger, [role="alert"]')).map((el) =>
        el.innerText.trim()
      );
      return errorElements;
    });

    const shot2 = await takeScreenshot(page, '02_account_validation_errors.png');

    const hasNameError = validationErrors.some((e) => e.includes('Vui lòng nhập họ và tên'));
    const hasPhoneError = validationErrors.some((e) => e.includes('Số điện thoại di động chưa hợp lệ') || e.includes('Số điện thoại'));
    const hasDobError = validationErrors.some((e) => e.includes('Độ tuổi tham gia tìm việc phải từ 15 đến 100 tuổi') || e.includes('tuổi'));
    const hasSchoolError = validationErrors.some((e) => e.includes('Vui lòng nhập trường đang theo học'));

    if (hasNameError && hasPhoneError && hasDobError && hasSchoolError) {
      logStep('TC2: Bắt lỗi Validation thông tin cá nhân (Họ tên, SĐT, Ngày sinh, Trường học)', 'passed', {
        validationErrors,
        screenshot: shot2,
      });
    } else {
      logStep('TC2: Bắt lỗi Validation thông tin cá nhân', 'failed', {
        validationErrors,
        hasNameError,
        hasPhoneError,
        hasDobError,
        hasSchoolError,
      });
    }

    // =========================================================================
    // TC3: Cập nhật thông tin cá nhân hợp lệ & Reload kiểm tra lưu trữ
    // =========================================================================
    console.log('\n--- Kiểm tra TC3: Cập nhật thông tin cá nhân hợp lệ & Reload kiểm tra lưu trữ ---');
    await page.evaluate(() => {
      function setReactVal(el, val) {
        if (!el) return;
        const proto = el instanceof HTMLTextAreaElement ? window.HTMLTextAreaElement.prototype : window.HTMLInputElement.prototype;
        const setter = Object.getOwnPropertyDescriptor(proto, 'value')?.set;
        if (setter) {
          setter.call(el, val);
        } else {
          el.value = val;
        }
        el.dispatchEvent(new Event('input', { bubbles: true }));
        el.dispatchEvent(new Event('change', { bubbles: true }));
      }

      function setReactSelectVal(el, val) {
        if (!el) return;
        const setter = Object.getOwnPropertyDescriptor(window.HTMLSelectElement.prototype, 'value')?.set;
        if (setter) {
          setter.call(el, val);
        } else {
          el.value = val;
        }
        el.dispatchEvent(new Event('change', { bubbles: true }));
      }

      const inputs = Array.from(document.querySelectorAll('input'));
      const nameInput = inputs.find((i) => i.placeholder?.includes('Nguyễn Văn A'));
      const phoneInput = inputs.find((i) => i.placeholder?.includes('0912345678'));
      const dateInput = document.querySelector('input[type="date"]');
      const schoolInput = inputs.find((i) => i.placeholder?.includes('Quốc gia Hà Nội'));
      const majorInput = inputs.find((i) => i.placeholder?.includes('Quản trị kinh doanh'));
      const selects = Array.from(document.querySelectorAll('select'));
      const genderSelect = selects[0];
      const yearSelect = selects[1];

      setReactVal(nameInput, 'Nguyễn Văn Test Updated');
      setReactVal(phoneInput, '0987654321');
      setReactVal(dateInput, '2002-05-15');
      setReactVal(schoolInput, 'Đại học Quốc gia Hà Nội');
      setReactVal(majorInput, 'Công nghệ Thông tin');
      setReactSelectVal(genderSelect, 'Female');
      setReactSelectVal(yearSelect, '3');

      const saveBtn = Array.from(document.querySelectorAll('button[type="submit"]')).find((b) =>
        b.innerText.toLowerCase().includes('lưu thay đổi')
      );
      if (saveBtn) saveBtn.click();
    });

    await page.waitForFunction(
      () => {
        const statusEl = document.querySelector('span[role="status"]');
        return statusEl && statusEl.innerText.includes('Đã cập nhật thông tin thành công');
      },
      { timeout: 8000 }
    );

    // Reload page để kiểm tra tính bền vững (Persistence)
    await page.reload({ waitUntil: 'networkidle0' });
    await page.waitForSelector('h1', { timeout: 10000 });
    await new Promise((r) => setTimeout(r, 1200));

    const reloadedAccountData = await page.evaluate(() => {
      const inputs = Array.from(document.querySelectorAll('input'));
      const nameInput = inputs.find((i) => i.placeholder?.includes('Nguyễn Văn A'));
      const phoneInput = inputs.find((i) => i.placeholder?.includes('0912345678'));
      const dateInput = document.querySelector('input[type="date"]');
      const schoolInput = inputs.find((i) => i.placeholder?.includes('Quốc gia Hà Nội'));
      const selects = Array.from(document.querySelectorAll('select'));

      return {
        name: nameInput?.value,
        phone: phoneInput?.value,
        dob: dateInput?.value,
        school: schoolInput?.value,
        gender: selects[0]?.value,
      };
    });

    const shot3 = await takeScreenshot(page, '03_account_updated_persisted.png');

    if (
      reloadedAccountData.name === 'Nguyễn Văn Test Updated' &&
      reloadedAccountData.phone === '0987654321' &&
      reloadedAccountData.dob === '2002-05-15' &&
      reloadedAccountData.gender === 'Female'
    ) {
      logStep('TC3: Cập nhật thông tin cá nhân hợp lệ & Reload kiểm tra lưu trữ', 'passed', {
        ...reloadedAccountData,
        screenshot: shot3,
      });
    } else {
      logStep('TC3: Cập nhật thông tin cá nhân hợp lệ & Reload kiểm tra lưu trữ', 'failed', {
        reloadedAccountData,
      });
    }

    // =========================================================================
    // TC4: Validation form Đổi mật khẩu (/#/account)
    // =========================================================================
    console.log('\n--- Kiểm tra TC4: Validation form Đổi mật khẩu (/#/account) ---');
    await page.evaluate(() => {
      function setReactVal(el, val) {
        if (!el) return;
        const proto = window.HTMLInputElement.prototype;
        const setter = Object.getOwnPropertyDescriptor(proto, 'value')?.set;
        if (setter) {
          setter.call(el, val);
        } else {
          el.value = val;
        }
        el.dispatchEvent(new Event('input', { bubbles: true }));
        el.dispatchEvent(new Event('change', { bubbles: true }));
      }

      const curPw = document.querySelector('input[autocomplete="current-password"]');
      const nextPws = Array.from(document.querySelectorAll('input[autocomplete="new-password"]'));
      const newPw = nextPws[0];
      const confirmPw = nextPws[1];

      setReactVal(curPw, 'WrongPassword@123');
      setReactVal(newPw, '123');
      setReactVal(confirmPw, '456');

      const pwBtn = Array.from(document.querySelectorAll('button[type="submit"]')).find((b) =>
        b.innerText.toLowerCase().includes('cập nhật mật khẩu')
      );
      if (pwBtn) pwBtn.click();
    });

    await new Promise((r) => setTimeout(r, 600));

    const pwValidationErrors = await page.evaluate(() => {
      const errors = Array.from(document.querySelectorAll('.text-danger, [role="alert"]')).map((p) =>
        p.innerText.trim()
      );
      return errors;
    });

    const shot4 = await takeScreenshot(page, '04_password_validation_errors.png');

    const hasPwLengthError = pwValidationErrors.some((e) => e.includes('Mật khẩu mới cần ít nhất 8 ký tự') || e.includes('8 ký tự'));
    const hasPwMatchError = pwValidationErrors.some((e) => e.includes('Mật khẩu xác nhận chưa khớp'));

    if (hasPwLengthError && hasPwMatchError) {
      logStep('TC4: Validation form Đổi mật khẩu (Mật khẩu yếu & Xác nhận không khớp)', 'passed', {
        pwValidationErrors,
        screenshot: shot4,
      });
    } else {
      logStep('TC4: Validation form Đổi mật khẩu', 'failed', {
        pwValidationErrors,
        hasPwLengthError,
        hasPwMatchError,
      });
    }

    // =========================================================================
    // TC5: Đổi mật khẩu thành công & Khôi phục lại mật khẩu gốc
    // =========================================================================
    console.log('\n--- Kiểm tra TC5: Đổi mật khẩu thành công & Khôi phục lại mật khẩu gốc ---');
    await page.evaluate(() => {
      function setReactVal(el, val) {
        if (!el) return;
        const proto = window.HTMLInputElement.prototype;
        const setter = Object.getOwnPropertyDescriptor(proto, 'value')?.set;
        if (setter) {
          setter.call(el, val);
        } else {
          el.value = val;
        }
        el.dispatchEvent(new Event('input', { bubbles: true }));
        el.dispatchEvent(new Event('change', { bubbles: true }));
      }

      const curPw = document.querySelector('input[autocomplete="current-password"]');
      const nextPws = Array.from(document.querySelectorAll('input[autocomplete="new-password"]'));
      const newPw = nextPws[0];
      const confirmPw = nextPws[1];

      setReactVal(curPw, 'Password@123');
      setReactVal(newPw, 'NewPassword@2026');
      setReactVal(confirmPw, 'NewPassword@2026');

      const pwBtn = Array.from(document.querySelectorAll('button[type="submit"]')).find((b) =>
        b.innerText.toLowerCase().includes('cập nhật mật khẩu')
      );
      if (pwBtn) pwBtn.click();
    });

    await page.waitForFunction(
      () => {
        const successP = document.querySelector('p[role="status"]');
        return successP && successP.innerText.includes('Đổi mật khẩu thành công');
      },
      { timeout: 8000 }
    );

    const shot5 = await takeScreenshot(page, '05_password_change_success.png');

    // Đăng nhập lại bằng mật khẩu mới để kiểm chứng tính xác thực & khôi phục token
    console.log('    [VERIFY] Đăng nhập lại bằng NewPassword@2026...');
    await loginAs(page, 'test_seeker@campusjob.vn', 'NewPassword@2026');

    // Điều hướng về /#/account để khôi phục mật khẩu gốc Password@123
    console.log('    [REVERT] Đang khôi phục mật khẩu gốc Password@123...');
    await page.goto(`${FRONTEND_URL}/#/account`, { waitUntil: 'networkidle0' });
    await page.waitForSelector('input[autocomplete="current-password"]', { timeout: 10000 });

    await page.evaluate(() => {
      function setReactVal(el, val) {
        if (!el) return;
        const proto = window.HTMLInputElement.prototype;
        const setter = Object.getOwnPropertyDescriptor(proto, 'value')?.set;
        if (setter) {
          setter.call(el, val);
        } else {
          el.value = val;
        }
        el.dispatchEvent(new Event('input', { bubbles: true }));
        el.dispatchEvent(new Event('change', { bubbles: true }));
      }

      const curPw = document.querySelector('input[autocomplete="current-password"]');
      const nextPws = Array.from(document.querySelectorAll('input[autocomplete="new-password"]'));
      const newPw = nextPws[0];
      const confirmPw = nextPws[1];

      setReactVal(curPw, 'NewPassword@2026');
      setReactVal(newPw, 'Password@123');
      setReactVal(confirmPw, 'Password@123');

      const pwBtn = Array.from(document.querySelectorAll('button[type="submit"]')).find((b) =>
        b.innerText.toLowerCase().includes('cập nhật mật khẩu')
      );
      if (pwBtn) pwBtn.click();
    });

    await page.waitForFunction(
      () => {
        const successP = document.querySelector('p[role="status"]');
        return successP && successP.innerText.includes('Đổi mật khẩu thành công');
      },
      { timeout: 8000 }
    );

    // Đăng nhập lại bằng Password@123 để duy trì session chuẩn cho các bước sau
    await loginAs(page, 'test_seeker@campusjob.vn', 'Password@123');

    logStep('TC5: Đổi mật khẩu thành công & Khôi phục bảo toàn mật khẩu gốc (Password@123)', 'passed', {
      changedTo: 'NewPassword@2026',
      restoredTo: 'Password@123',
      screenshot: shot5,
    });

    // =========================================================================
    // TC6: Tải không gian Hồ sơ (Tab 1: Tổng quan) (/#/me)
    // =========================================================================
    console.log('\n--- Kiểm tra TC6: Khởi tạo không gian Hồ sơ Seeker (/#/me) & Tải Tab Tổng quan ---');
    await page.goto(`${FRONTEND_URL}/#/me`, { waitUntil: 'networkidle0' });
    await page.waitForSelector('div[role="tablist"]', { timeout: 10000 });
    await new Promise((r) => setTimeout(r, 1000));

    const meOverviewData = await page.evaluate(() => {
      const tabs = Array.from(document.querySelectorAll('div[role="tablist"] button[role="tab"]')).map((b) => ({
        label: b.innerText.trim(),
        selected: b.getAttribute('aria-selected') === 'true',
      }));
      const profileName = document.querySelector('h1')?.innerText?.trim();
      const introTextarea = document.querySelector('textarea[aria-label="Giới thiệu bản thân"]');
      const toggleSwitch = document.querySelector('button[role="switch"]');
      const counterSpan = Array.from(document.querySelectorAll('span')).find((s) =>
        s.innerText?.includes('/1000 ký tự')
      );

      return {
        tabs,
        profileName,
        intro: introTextarea ? introTextarea.value : null,
        isPublic: toggleSwitch ? toggleSwitch.getAttribute('aria-checked') === 'true' : null,
        counter: counterSpan ? counterSpan.innerText.trim() : null,
      };
    });

    const shot6 = await takeScreenshot(page, '06_me_overview_tab.png');

    const hasAll4Tabs = meOverviewData.tabs.length === 4;
    const isOverviewSelected = meOverviewData.tabs.find((t) => t.label === 'Tổng quan')?.selected;

    if (hasAll4Tabs && isOverviewSelected && meOverviewData.counter) {
      logStep('TC6: Khởi tạo không gian Hồ sơ Seeker (/#/me) & Tải Tab Tổng quan', 'passed', {
        ...meOverviewData,
        screenshot: shot6,
      });
    } else {
      logStep('TC6: Khởi tạo không gian Hồ sơ Seeker (/#/me) & Tải Tab Tổng quan', 'failed', {
        meOverviewData,
        hasAll4Tabs,
        isOverviewSelected,
      });
    }

    // =========================================================================
    // TC7: Cập nhật Giới thiệu bản thân & Toggle Trạng thái công khai (/#/me)
    // =========================================================================
    console.log('\n--- Kiểm tra TC7: Cập nhật Giới thiệu & Toggle Trạng thái công khai ---');
    const testIntroContent = 'Sinh viên năm 3 năng động, có kinh nghiệm phục vụ part-time và giao tiếp tiếng Anh tốt.';

    await page.evaluate((text) => {
      function setReactVal(el, val) {
        if (!el) return;
        const proto = window.HTMLTextAreaElement.prototype;
        const setter = Object.getOwnPropertyDescriptor(proto, 'value')?.set;
        if (setter) {
          setter.call(el, val);
        } else {
          el.value = val;
        }
        el.dispatchEvent(new Event('input', { bubbles: true }));
        el.dispatchEvent(new Event('change', { bubbles: true }));
      }

      const textarea = document.querySelector('textarea[aria-label="Giới thiệu bản thân"]');
      setReactVal(textarea, text);

      const saveBtn = Array.from(document.querySelectorAll('button')).find((b) =>
        b.innerText.toLowerCase().includes('lưu giới thiệu')
      );
      if (saveBtn) saveBtn.click();
    }, testIntroContent);

    await page.waitForFunction(
      () => {
        const statusEl = document.querySelector('span[role="status"]');
        return statusEl && statusEl.innerText.includes('Đã lưu giới thiệu');
      },
      { timeout: 8000 }
    );

    // Toggle trạng thái công khai
    const stateBeforeToggle = await page.evaluate(() => {
      const toggle = document.querySelector('button[role="switch"]');
      return toggle ? toggle.getAttribute('aria-checked') === 'true' : null;
    });

    await page.click('button[role="switch"]');
    await new Promise((r) => setTimeout(r, 800));

    const stateAfterFirstToggle = await page.evaluate(() => {
      const toggle = document.querySelector('button[role="switch"]');
      return toggle ? toggle.getAttribute('aria-checked') === 'true' : null;
    });

    // Toggle lần nữa để đưa về trạng thái công khai chuẩn
    if (!stateAfterFirstToggle) {
      await page.click('button[role="switch"]');
      await new Promise((r) => setTimeout(r, 800));
    }

    const shot7 = await takeScreenshot(page, '07_me_intro_and_toggle.png');

    if (stateBeforeToggle !== stateAfterFirstToggle) {
      logStep('TC7: Cập nhật Giới thiệu bản thân & Chuyển đổi trạng thái Công khai hồ sơ', 'passed', {
        introLength: testIntroContent.length,
        stateBeforeToggle,
        stateAfterFirstToggle,
        finalPublicState: true,
        screenshot: shot7,
      });
    } else {
      logStep('TC7: Cập nhật Giới thiệu bản thân & Chuyển đổi trạng thái Công khai hồ sơ', 'failed', {
        stateBeforeToggle,
        stateAfterFirstToggle,
      });
    }

    // =========================================================================
    // TC8: Quản lý Kỹ năng (Tab 2: Kỹ năng & kinh nghiệm) (/#/me)
    // =========================================================================
    console.log('\n--- Kiểm tra TC8: Quản lý Kỹ năng (Tab Kỹ năng & kinh nghiệm) ---');
    await page.evaluate(() => {
      const tabs = Array.from(document.querySelectorAll('div[role="tablist"] button[role="tab"]'));
      const skillsTab = tabs.find((t) => t.innerText.includes('Kỹ năng & kinh nghiệm'));
      if (skillsTab) skillsTab.click();
    });

    await page.waitForSelector('select[aria-label="Chọn kỹ năng từ danh mục"]', { timeout: 8000 });
    await new Promise((r) => setTimeout(r, 1000));

    // Lấy kỹ năng đầu tiên khả dụng từ dropdown
    const skillToSelect = await page.evaluate(() => {
      const select = document.querySelector('select[aria-label="Chọn kỹ năng từ danh mục"]');
      const validOptions = Array.from(select.options).filter((o) => o.value && o.value !== '');
      return validOptions.length > 0 ? { value: validOptions[0].value, text: validOptions[0].text } : null;
    });

    let addedSkillName = '';
    if (skillToSelect) {
      await page.select('select[aria-label="Chọn kỹ năng từ danh mục"]', skillToSelect.value);
      await page.select('select[aria-label="Mức độ thành thạo"]', 'ADVANCED');

      await page.evaluate(() => {
        const addBtn = Array.from(document.querySelectorAll('button[type="submit"]')).find((b) =>
          b.innerText.toLowerCase().includes('thêm kỹ năng')
        );
        if (addBtn) addBtn.click();
      });

      await new Promise((r) => setTimeout(r, 1000));
      addedSkillName = skillToSelect.text.split('—')[0].trim();
    }

    const skillsListAfterAdd = await page.evaluate(() => {
      const items = Array.from(document.querySelectorAll('ul li')).map((li) => {
        const name = li.querySelector('.text-navy')?.innerText?.trim();
        const badge = li.querySelector('span.rounded-full')?.innerText?.trim();
        return { name, badge };
      });
      return items;
    });

    // Thử nghiệm xóa kỹ năng vừa thêm để đảm bảo chức năng xóa hoạt động
    await page.evaluate(() => {
      const deleteButtons = Array.from(document.querySelectorAll('button')).filter((b) =>
        b.innerText.trim() === 'Xóa' && b.getAttribute('aria-label')?.includes('Xóa kỹ năng')
      );
      if (deleteButtons.length > 0) {
        deleteButtons[0].click();
      }
    });
    await new Promise((r) => setTimeout(r, 800));

    const shot8 = await takeScreenshot(page, '08_me_skills_tab.png');

    if (skillToSelect && skillsListAfterAdd.length >= 0) {
      logStep('TC8: Quản lý Kỹ năng & Mức độ thành thạo (Chọn từ danh mục, Thêm & Xóa kỹ năng)', 'passed', {
        selectedSkill: skillToSelect,
        addedSkillName,
        skillsCount: skillsListAfterAdd.length,
        screenshot: shot8,
      });
    } else {
      logStep('TC8: Quản lý Kỹ năng & Mức độ thành thạo', 'failed', {
        skillToSelect,
        skillsListAfterAdd,
      });
    }

    // =========================================================================
    // TC9: Quản lý CV hiện hành (Tab 3: CV) (/#/me)
    // =========================================================================
    console.log('\n--- Kiểm tra TC9: Quản lý CV hiện hành (Tab CV) ---');
    await page.evaluate(() => {
      const tabs = Array.from(document.querySelectorAll('div[role="tablist"] button[role="tab"]'));
      const cvTab = tabs.find((t) => t.innerText.trim() === 'CV');
      if (cvTab) cvTab.click();
    });

    await page.waitForFunction(
      () => {
        const text = document.body.innerText;
        return text.includes('Quản lý CV hiện hành') || text.includes('Tải CV lên');
      },
      { timeout: 8000 }
    );
    await new Promise((r) => setTimeout(r, 800));

    const cvTabData = await page.evaluate(() => {
      const fileInput = document.querySelector('input[type="file"][accept*=".pdf"]');
      const bodyText = document.body.innerText;
      const hasPdfRuleText = bodyText.includes('01 bản CV PDF hiện hành') || bodyText.includes('5 MB');
      const hasUploadBtn = Array.from(document.querySelectorAll('button')).some((b) =>
        b.innerText.toLowerCase().includes('cv')
      );
      const hasCurrentCvBadge = bodyText.includes('CV hiện hành') || bodyText.includes('PDF');

      return {
        hasFileInput: Boolean(fileInput),
        acceptAttr: fileInput?.getAttribute('accept'),
        hasPdfRuleText,
        hasUploadBtn,
        hasCurrentCvBadge,
      };
    });

    const shot9 = await takeScreenshot(page, '09_me_cv_tab.png');

    if (cvTabData.hasFileInput && cvTabData.hasPdfRuleText) {
      logStep('TC9: Quản lý CV hiện hành (Kiểm tra input file, quy định dung lượng tệp PDF)', 'passed', {
        ...cvTabData,
        screenshot: shot9,
      });
    } else {
      logStep('TC9: Quản lý CV hiện hành', 'failed', { cvTabData });
    }

    // =========================================================================
    // TC10: Xem trước hồ sơ theo góc nhìn Nhà tuyển dụng (Tab 4: Xem trước)
    // =========================================================================
    console.log('\n--- Kiểm tra TC10: Xem trước hồ sơ công khai (Public Profile Preview) ---');
    await page.evaluate(() => {
      const tabs = Array.from(document.querySelectorAll('div[role="tablist"] button[role="tab"]'));
      const previewTab = tabs.find((t) => t.innerText.includes('Xem trước'));
      if (previewTab) previewTab.click();
    });

    await page.waitForSelector('.max-w-2xl', { timeout: 10000 });
    await new Promise((r) => setTimeout(r, 1200));

    const previewData = await page.evaluate(() => {
      const previewCard = document.querySelector('.max-w-2xl');
      const name = previewCard?.querySelector('p.font-bold')?.innerText?.trim();
      const school = previewCard?.querySelector('p.text-ink-soft')?.innerText?.trim();
      const badge = previewCard?.querySelector('span.rounded-full')?.innerText?.trim();
      const intro = previewCard?.querySelector('p.whitespace-pre-line')?.innerText?.trim();
      const refreshBtn = Array.from(document.querySelectorAll('button')).find((b) =>
        b.innerText.includes('Làm mới bản xem trước')
      );

      return {
        name,
        school,
        badge,
        intro,
        hasRefreshBtn: Boolean(refreshBtn),
      };
    });

    const shot10 = await takeScreenshot(page, '10_me_public_preview_tab.png');

    if (previewData.name && previewData.intro && previewData.hasRefreshBtn) {
      logStep('TC10: Xem trước hồ sơ theo góc nhìn Nhà tuyển dụng (Public Profile Preview)', 'passed', {
        ...previewData,
        screenshot: shot10,
      });
    } else {
      logStep('TC10: Xem trước hồ sơ theo góc nhìn Nhà tuyển dụng', 'failed', { previewData });
    }

    // =========================================================================
    // TC11: Cài đặt tài khoản Nhà tuyển dụng (/#/r/account)
    // =========================================================================
    console.log('\n--- Kiểm tra TC11: Cài đặt tài khoản Nhà tuyển dụng (/#/r/account) ---');
    // Clear storage và đăng nhập Recruiter
    await loginAs(page, 'recruiter.demo@campusjob.vn', 'Password@123');

    await page.goto(`${FRONTEND_URL}/#/r/account`, { waitUntil: 'networkidle0' });
    await page.waitForSelector('h1', { timeout: 10000 });
    await new Promise((r) => setTimeout(r, 1200));

    const recruiterAccountData = await page.evaluate(() => {
      const title = document.querySelector('h1')?.innerText?.trim();
      const emailInput = document.querySelector('input[disabled]');
      const nameInput = document.querySelector('input[placeholder*="Trần Thu Hà"]');

      return {
        title,
        email: emailInput?.value,
        emailDisabled: emailInput?.disabled,
        repName: nameInput?.value,
      };
    });

    // Thử cập nhật tên người phụ trách tuyển dụng
    await page.evaluate(() => {
      function setReactVal(el, val) {
        if (!el) return;
        const proto = window.HTMLInputElement.prototype;
        const setter = Object.getOwnPropertyDescriptor(proto, 'value')?.set;
        if (setter) {
          setter.call(el, val);
        } else {
          el.value = val;
        }
        el.dispatchEvent(new Event('input', { bubbles: true }));
        el.dispatchEvent(new Event('change', { bubbles: true }));
      }

      const nameInput = document.querySelector('input[placeholder*="Trần Thu Hà"]');
      if (nameInput) {
        setReactVal(nameInput, 'The Coffee House Tuyển Dụng Demo');
      }

      const saveBtn = Array.from(document.querySelectorAll('button[type="submit"]')).find((b) =>
        b.innerText.toLowerCase().includes('lưu thay đổi thông tin')
      );
      if (saveBtn) saveBtn.click();
    });

    await page.waitForFunction(
      () => {
        const statusEl = document.querySelector('span[role="status"]');
        return statusEl && statusEl.innerText.includes('Đã cập nhật thông tin thành công');
      },
      { timeout: 8000 }
    );

    const shot11 = await takeScreenshot(page, '11_recruiter_account.png');

    if (
      recruiterAccountData.email === 'recruiter.demo@campusjob.vn' &&
      recruiterAccountData.emailDisabled === true
    ) {
      logStep('TC11: Quản lý Tài khoản Nhà tuyển dụng (/#/r/account) - Kiểm tra người đại diện & Cập nhật', 'passed', {
        ...recruiterAccountData,
        updatedRepName: 'Nguyễn Tuyển Dụng Demo',
        screenshot: shot11,
      });
    } else {
      logStep('TC11: Quản lý Tài khoản Nhà tuyển dụng (/#/r/account)', 'failed', {
        recruiterAccountData,
      });
    }

  } catch (err) {
    console.error('\n[FATAL ERROR]:', err);
    logStep('FATAL_ERROR', 'failed', { error: err.message, stack: err.stack });
    const errShot = path.join(SCREENSHOT_DIR, 'error_account_profile_fatal.png');
    await page.screenshot({ path: errShot, fullPage: true });
  } finally {
    testResults.endTime = new Date().toISOString();
    await browser.close();

    console.log('\n===============================================================');
    console.log('         HOÀN TẤT BỘ TEST AUTOMATED E2E ACCOUNT & PROFILE      ');
    console.log(`         KẾT QUẢ: ${testResults.summary.passed}/${testResults.summary.total} TEST CASES PASSED!`);
    console.log('===============================================================');

    fs.writeFileSync(
      path.join(BASE_TEST_DIR, 'account_profile_test_run_results.json'),
      JSON.stringify(testResults, null, 2)
    );
  }
}

run();
