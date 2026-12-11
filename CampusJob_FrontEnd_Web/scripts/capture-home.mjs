import puppeteer from 'puppeteer-core';

const CHROME_PATH = 'C:/Program Files/Google/Chrome/Application/chrome.exe';
const FRONTEND_URL = 'http://localhost:8443';

async function capture() {
  console.log('Launching browser...');
  const browser = await puppeteer.launch({
    executablePath: CHROME_PATH,
    headless: true,
    pipe: true,
    args: ['--no-sandbox', '--disable-setuid-sandbox', '--disable-dev-shm-usage', '--disable-gpu'],
  });

  try {
    // Desktop
    console.log('Capturing Desktop...');
    const page = await browser.newPage();
    await page.setViewport({ width: 1440, height: 900 });
    await page.goto(`${FRONTEND_URL}/home`, { waitUntil: 'domcontentloaded', timeout: 15000 });
    await new Promise(r => setTimeout(r, 2000));
    await page.screenshot({
      path: 'C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/home_desktop_full.png',
      fullPage: true,
    });
    console.log('Desktop captured.');

    // Mobile
    console.log('Capturing Mobile...');
    const mobilePage = await browser.newPage();
    await mobilePage.setViewport({ width: 390, height: 844, isMobile: true, hasTouch: true });
    await mobilePage.goto(`${FRONTEND_URL}/home`, { waitUntil: 'domcontentloaded', timeout: 15000 });
    await new Promise(r => setTimeout(r, 2000));
    await mobilePage.screenshot({
      path: 'C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/home_mobile_full.png',
      fullPage: true,
    });
    console.log('Mobile captured.');
  } finally {
    await browser.close();
    console.log('Screenshots captured successfully.');
  }
}

capture().catch(err => {
  console.error('Error during capture:', err);
  process.exit(1);
});
