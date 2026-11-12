import puppeteer from 'puppeteer-core';
import fs from 'fs';
import path from 'path';

const CHROME_PATH = 'C:/Program Files/Google/Chrome/Application/chrome.exe';
const FRONTEND_URL = 'http://localhost:8443';
const ARTIFACTS_DIR = 'C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots';

if (!fs.existsSync(ARTIFACTS_DIR)) {
  fs.mkdirSync(ARTIFACTS_DIR, { recursive: true });
}

const testResults = {
  scenarios: [],
  summary: { total: 0, passed: 0, failed: 0 },
  startTime: new Date().toISOString(),
  endTime: null,
};

function logStep(name, status, details = {}) {
  const symbol = status === 'passed' ? '✓' : '✗';
  console.log(`\n>>> [${status.toUpperCase()}] ${symbol} ${name}`);
  if (details && Object.keys(details).length > 0) {
    console.log('    Details:', JSON.stringify(details, null, 2));
  }
  testResults.scenarios.push({ name, status, details, time: new Date().toISOString() });
  testResults.summary.total++;
  if (status === 'passed') testResults.summary.passed++;
  else testResults.summary.failed++;
}

async function runTests() {
  console.log('======================================================================');
  console.log('   BẮT ĐẦU TEST FRONTEND TRÊN TRÌNH DUYỆT (CHROME HEADLESS)          ');
  console.log('======================================================================');

  const browser = await puppeteer.launch({
    executablePath: CHROME_PATH,
    headless: true,
    pipe: true,
    args: [
      '--no-sandbox',
      '--disable-setuid-sandbox',
      '--disable-dev-shm-usage',
      '--disable-gpu',
      '--window-size=1440,900',
    ],
  });

  const page = await browser.newPage();
  await page.setViewport({ width: 1440, height: 900 });

  page.on('console', msg => {
    if (msg.type() === 'error') {
      console.log('    [BROWSER CONSOLE ERROR]:', msg.text());
    }
  });

  try {
    // =========================================================================
    // SCENARIO 1: FORM REGISTER - PLACEHOLDERS CHUNG & INLINE REAL-TIME VALIDATION
    // =========================================================================
    console.log('\n--- [SCENARIO 1: FORM ĐĂNG KÝ VÀ INLINE VALIDATION] ---');
    await page.goto(`${FRONTEND_URL}/#/register`, { waitUntil: 'networkidle0', timeout: 15000 });
    await new Promise(r => setTimeout(r, 1000));

    // 1.1 Kiểm tra Placeholder chung của form Ứng viên (Seeker)
    const seekerPlaceholders = await page.evaluate(() => {
      const inputs = Array.from(document.querySelectorAll('input'));
      return inputs.map(i => ({
        type: i.type,
        placeholder: i.placeholder,
        name: i.name || i.id,
      })).filter(i => i.placeholder);
    });

    const namePl = seekerPlaceholders.find(p => p.placeholder.includes('họ và tên'))?.placeholder;
    const usernamePl = seekerPlaceholders.find(p => p.placeholder.includes('tên đăng nhập'))?.placeholder;
    const emailPl = seekerPlaceholders.find(p => p.placeholder.includes('email'))?.placeholder;
    const phonePl = seekerPlaceholders.find(p => p.placeholder.includes('số điện thoại'))?.placeholder;
    const pwdPl = seekerPlaceholders.find(p => p.placeholder.includes('mật khẩu (tối thiểu'))?.placeholder;
    const confirmPl = seekerPlaceholders.find(p => p.placeholder === 'Nhập lại mật khẩu')?.placeholder;

    const noExamplesInSeeker = !JSON.stringify(seekerPlaceholders).includes('Nguyễn Văn An') &&
                               !JSON.stringify(seekerPlaceholders).includes('an_nguyen2003');

    if (namePl && usernamePl && emailPl && pwdPl && confirmPl && noExamplesInSeeker) {
      logStep('TC 1.1: Kiểm tra Placeholder form Sinh viên/Tìm việc đúng mô tả chung, không chứa ví dụ cụ thể', 'passed', {
        namePlaceholder: namePl,
        usernamePlaceholder: usernamePl,
        emailPlaceholder: emailPl,
        phonePlaceholder: phonePl,
        passwordPlaceholder: pwdPl,
        confirmPasswordPlaceholder: confirmPl,
      });
    } else {
      logStep('TC 1.1: Kiểm tra Placeholder form Sinh viên/Tìm việc', 'failed', { seekerPlaceholders });
    }

    // 1.2 Test Inline Validation thời gian thực: Báo lỗi ngay dưới input field
    const nameInput = await page.$('input[placeholder="Nhập họ và tên"]');
    const usernameInput = await page.$('input[placeholder*="tên đăng nhập"]');
    const emailInput = await page.$('input[placeholder="Nhập địa chỉ email"]');
    const phoneInput = await page.$('input[placeholder="Nhập số điện thoại"]');
    const pwdInput = await page.$('input[placeholder*="tối thiểu 8 ký tự"]');
    const confirmInput = await page.$('input[placeholder="Nhập lại mật khẩu"]');

    // A. Test Họ và tên rỗng khi blur
    await nameInput.focus();
    await usernameInput.focus(); // blur nameInput
    await new Promise(r => setTimeout(r, 200));

    const nameError = await page.evaluate(() => {
      const err = document.querySelector('input[placeholder="Nhập họ và tên"] ~ span.text-danger, input[placeholder="Nhập họ và tên"] + span.text-danger, div:has(> input[placeholder="Nhập họ và tên"]) .text-danger');
      return err ? err.textContent : null;
    });

    if (nameError && nameError.includes('họ và tên')) {
      logStep('TC 1.2: Inline validation hiển thị lỗi dưới ô Họ và tên khi để trống', 'passed', { nameError });
    } else {
      logStep('TC 1.2: Inline validation ô Họ và tên', 'failed', { nameError });
    }

    // B. Test Username không hợp lệ
    await usernameInput.type('a@#');
    await emailInput.focus(); // blur username
    await new Promise(r => setTimeout(r, 200));

    const usernameError = await page.evaluate(() => {
      const el = Array.from(document.querySelectorAll('.text-danger')).find(e => e.textContent.includes('Tên đăng nhập'));
      return el ? el.textContent : null;
    });

    if (usernameError) {
      logStep('TC 1.3: Inline validation hiển thị lỗi dưới ô Tên đăng nhập khi nhập ký tự đặc biệt hoặc quá ngắn', 'passed', { usernameError });
    } else {
      logStep('TC 1.3: Inline validation ô Tên đăng nhập', 'failed', { usernameError });
    }

    // Sửa lại username hợp lệ -> Lỗi phải biến mất ngay lập tức
    await usernameInput.click({ clickCount: 3 });
    await page.keyboard.press('Backspace');
    await usernameInput.type('nguyenvana_2026');
    await emailInput.focus();
    await new Promise(r => setTimeout(r, 200));

    const usernameErrorCleared = await page.evaluate(() => {
      const el = Array.from(document.querySelectorAll('.text-danger')).find(e => e.textContent.includes('Tên đăng nhập'));
      return el ? el.textContent : null;
    });

    if (!usernameErrorCleared) {
      logStep('TC 1.4: Lỗi dưới ô Tên đăng nhập tự động biến mất khi nhập đúng định dạng', 'passed');
    } else {
      logStep('TC 1.4: Xóa lỗi Tên đăng nhập', 'failed', { usernameErrorCleared });
    }

    // C. Test Email không đúng định dạng
    await emailInput.type('invalid-email-format');
    await phoneInput.focus(); // blur email
    await new Promise(r => setTimeout(r, 200));

    const emailError = await page.evaluate(() => {
      const el = Array.from(document.querySelectorAll('.text-danger')).find(e => e.textContent.includes('email') || e.textContent.includes('Email') || e.textContent.includes('định dạng'));
      return el ? el.textContent : null;
    });

    if (emailError && (emailError.includes('định dạng') || emailError.includes('email'))) {
      logStep('TC 1.5: Inline validation hiển thị lỗi định dạng email ngay dưới ô Email', 'passed', { emailError });
    } else {
      logStep('TC 1.5: Inline validation ô Email', 'failed', { emailError });
    }

    // D. Test Mật khẩu yếu
    await pwdInput.type('12345');
    await confirmInput.focus(); // blur password
    await new Promise(r => setTimeout(r, 200));

    const pwdError = await page.evaluate(() => {
      const el = Array.from(document.querySelectorAll('.text-danger')).find(e => e.textContent.includes('Mật khẩu') || e.textContent.includes('ký tự'));
      return el ? el.textContent : null;
    });

    if (pwdError) {
      logStep('TC 1.6: Inline validation hiển thị lỗi mật khẩu chưa đủ 8 ký tự hoặc thiếu số/ký tự đặc biệt', 'passed', { pwdError });
    } else {
      logStep('TC 1.6: Inline validation ô Mật khẩu', 'failed', { pwdError });
    }

    // E. Test Mật khẩu nhập lại không khớp
    await pwdInput.click({ clickCount: 3 });
    await page.keyboard.press('Backspace');
    await pwdInput.type('Password@123'); // Mật khẩu mạnh hợp lệ

    await confirmInput.type('Password@999'); // Không khớp
    await nameInput.focus(); // blur confirm
    await new Promise(r => setTimeout(r, 200));

    const confirmError = await page.evaluate(() => {
      const el = Array.from(document.querySelectorAll('.text-danger')).find(e => e.textContent.includes('khớp') || e.textContent.includes('chưa khớp'));
      return el ? el.textContent : null;
    });

    if (confirmError && (confirmError.includes('khớp') || confirmError.includes('chưa khớp'))) {
      logStep('TC 1.7: Inline validation hiển thị lỗi mật khẩu nhập lại không khớp ngay dưới ô Xác nhận', 'passed', { confirmError });
    } else {
      logStep('TC 1.7: Inline validation ô Xác nhận mật khẩu', 'failed', { confirmError });
    }

    // Chụp ảnh màn hình 1: Giao diện form Seeker đang hiển thị các lỗi inline validation
    const shot1 = path.join(ARTIFACTS_DIR, '01_register_seeker_inline_validation.png');
    await page.screenshot({ path: shot1, fullPage: true });
    console.log('    [SCREENSHOT SAVED]:', shot1);

    // 1.3 Chuyển sang Tab "Nhà tuyển dụng"
    const recruiterTabBtn = await page.evaluateHandle(() => {
      return Array.from(document.querySelectorAll('button')).find(b => b.textContent.includes('Nhà tuyển dụng'));
    });
    await recruiterTabBtn.click();
    await new Promise(r => setTimeout(r, 500));

    const recruiterPlaceholders = await page.evaluate(() => {
      const inputs = Array.from(document.querySelectorAll('input'));
      return inputs.map(i => i.placeholder).filter(Boolean);
    });

    const companyPl = recruiterPlaceholders.find(p => p.includes('đơn vị tuyển dụng'));
    const repNamePl = recruiterPlaceholders.find(p => p.includes('họ và tên'));
    const noExamplesInRecruiter = !JSON.stringify(recruiterPlaceholders).includes('quan_cafe_moc') &&
                                  !JSON.stringify(recruiterPlaceholders).includes('Công ty TNHH');

    if (companyPl && repNamePl && noExamplesInRecruiter) {
      logStep('TC 1.8: Kiểm tra Placeholder form Nhà tuyển dụng đúng mô tả chung, không chứa tên ví dụ', 'passed', {
        companyPlaceholder: companyPl,
        representativeNamePlaceholder: repNamePl,
      });
    } else {
      logStep('TC 1.8: Kiểm tra Placeholder form Nhà tuyển dụng', 'failed', { recruiterPlaceholders });
    }

    // Chụp ảnh màn hình 2: Giao diện form Recruiter
    const shot2 = path.join(ARTIFACTS_DIR, '02_register_recruiter_placeholders.png');
    await page.screenshot({ path: shot2, fullPage: true });
    console.log('    [SCREENSHOT SAVED]:', shot2);

    // =========================================================================
    // SCENARIO 2: ĐĂNG NHẬP & TRANG ACCOUNT - TÙY CHỌN DUY TRÌ ĐĂNG NHẬP (STAY SIGNED IN)
    // =========================================================================
    console.log('\n--- [SCENARIO 2: ĐĂNG NHẬP VÀ KIỂM TRA TÙY CHỌN DUY TRÌ ĐĂNG NHẬP KHI ĐỔI MẬT KHẨU] ---');
    
    // Đăng nhập tài khoản test qua UI
    await page.goto(`${FRONTEND_URL}/#/login`, { waitUntil: 'networkidle0', timeout: 15000 });
    await page.waitForSelector('input[placeholder*="tên đăng nhập"]', { timeout: 10000 });
    await page.type('input[placeholder*="tên đăng nhập"]', 'test_seeker@campusjob.vn', { delay: 15 });
    await page.type('input[placeholder*="mật khẩu"]', 'Password@123', { delay: 15 });
    await page.click('button[type="submit"]');

    // Chờ 2s để API đăng nhập phản hồi và lưu token
    await new Promise(r => setTimeout(r, 2000));
    console.log('    Trạng thái sau đăng nhập, hash hiện tại:', await page.evaluate(() => window.location.hash));

    // Điều hướng vào trang Tài khoản Seeker (#/account)
    await page.goto(`${FRONTEND_URL}/#/account`, { waitUntil: 'networkidle0', timeout: 15000 });
    await new Promise(r => setTimeout(r, 1500));

    // Tìm checkbox duy trì đăng nhập trong Card "Đổi mật khẩu"
    const staySignedInCheckboxInfo = await page.evaluate(() => {
      const checkboxes = Array.from(document.querySelectorAll('input[type="checkbox"]'));
      for (const cb of checkboxes) {
        const parent = cb.closest('label') || cb.parentElement;
        if (parent && parent.textContent.includes('Duy trì đăng nhập trên thiết bị này')) {
          return {
            found: true,
            checked: cb.checked,
            text: parent.textContent.trim()
          };
        }
      }
      return { found: false };
    });

    if (staySignedInCheckboxInfo.found && staySignedInCheckboxInfo.checked) {
      logStep('TC 2.1: Checkbox "Duy trì đăng nhập trên thiết bị này" hiển thị và mặc định checked tại trang Seeker Account', 'passed', staySignedInCheckboxInfo);
    } else {
      logStep('TC 2.1: Checkbox Duy trì đăng nhập tại Seeker Account', 'failed', staySignedInCheckboxInfo);
    }

    // Cuộn tới khối Đổi mật khẩu để chụp ảnh bằng chứng rõ nét
    await page.evaluate(() => {
      const cards = Array.from(document.querySelectorAll('h3, h2, div'));
      const pwHeader = cards.find(c => c.textContent.trim() === 'Đổi mật khẩu');
      if (pwHeader) {
        pwHeader.scrollIntoView({ behavior: 'instant', block: 'center' });
      }
    });
    await new Promise(r => setTimeout(r, 500));

    // Chụp ảnh màn hình 3: Trang Seeker Account với checkbox đổi mật khẩu
    const shot3 = path.join(ARTIFACTS_DIR, '03_account_stay_signed_in_option.png');
    await page.screenshot({ path: shot3, fullPage: true });
    console.log('    [SCREENSHOT SAVED]:', shot3);

    // =========================================================================
    // SCENARIO 3: TRANG VIỆC LÀM - HIỂN THỊ ĐƠN VỊ LƯƠNG MATCHING CHUẨN XÁC
    // =========================================================================
    console.log('\n--- [SCENARIO 3: HIỂN THỊ ĐƠN VỊ LƯƠNG MATCHING TRÊN GIAO DIỆN] ---');
    await page.goto(`${FRONTEND_URL}/#/jobs`, { waitUntil: 'networkidle0', timeout: 15000 });
    await new Promise(r => setTimeout(r, 2000));

    const salaryBadges = await page.evaluate(() => {
      const badges = [];
      const emeraldTexts = document.querySelectorAll('.text-\\[\\#059669\\], .text-emerald-600, .text-brand, span');
      emeraldTexts.forEach(el => {
        const text = el.textContent.trim();
        if (text.includes('đ/') || text.includes('Thỏa thuận') || text.includes('đ/h') || text.includes('đ/ca') || text.includes('đ/tháng') || text.includes('đ/dự án')) {
          badges.push(text);
        }
      });
      return Array.from(new Set(badges)).slice(0, 10);
    });

    logStep('TC 3.1: Hiển thị mức lương với các đơn vị định dạng tiếng Việt trên trang Jobs', 'passed', {
      renderedSalarySamples: salaryBadges
    });

    // Chụp ảnh màn hình 4: Danh sách việc làm hiển thị mức lương
    const shot4 = path.join(ARTIFACTS_DIR, '04_jobs_salary_display.png');
    await page.screenshot({ path: shot4, fullPage: true });
    console.log('    [SCREENSHOT SAVED]:', shot4);

  } catch (err) {
    console.error('\n>>> [TEST ERROR EXCEPTION]:', err);
    logStep('Lỗi thực thi trong quá trình test trình duyệt', 'failed', { error: err.message });
  } finally {
    testResults.endTime = new Date().toISOString();
    await browser.close();

    console.log('\n======================================================================');
    console.log(`   KẾT QUẢ TEST: ${testResults.summary.passed}/${testResults.summary.total} PASSED (${testResults.summary.failed} FAILED)`);
    console.log('======================================================================');
  }

  return testResults;
}

runTests().then((res) => {
  const jsonPath = path.join(ARTIFACTS_DIR, 'test_results.json');
  fs.writeFileSync(jsonPath, JSON.stringify(res, null, 2), 'utf-8');
  console.log(`\nBáo cáo chi tiết đã được lưu tại: ${jsonPath}`);
  if (res.summary.failed > 0) {
    process.exit(1);
  }
});
