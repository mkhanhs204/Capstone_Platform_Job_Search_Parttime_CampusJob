import { test } from "node:test"
import assert from "node:assert/strict"
import { existsSync, mkdtempSync, rmSync } from "node:fs"
import { tmpdir } from "node:os"
import { join } from "node:path"
import { fileURLToPath } from "node:url"
import { createServer } from "vite"
import react from "@vitejs/plugin-react"
import puppeteer from "puppeteer-core"

const chrome=process.env.CHROME_PATH || "C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe"
test("candidate CV UI requests fresh signed access, closes failed popups and rejects stale candidate/account responses",{
  skip:process.env.CAMPUSJOB_MEDIA_UI_TEST!=="1"||!existsSync(chrome),timeout:60000,
},async()=>{
  const cacheDir=mkdtempSync(join(tmpdir(),"campusjob-cv-ui-"))
  const entry="/__candidate_cv_entry.js"
  const server=await createServer({root:fileURLToPath(new URL("..",import.meta.url)),configFile:false,envDir:false,cacheDir,
    plugins:[react(),{
      name:"candidate-cv-fixture",enforce:"pre",
      resolveId(source){if(source===entry)return entry},
      load(id){if(id!==entry)return;return `
        import React,{useState} from 'react'; import {createRoot} from 'react-dom/client';
        import {useCandidateCvAccess} from '/src/pages/recruiter/useCandidateCvAccess.ts';
        import {update} from '/src/store.ts';import {apiClient} from '/src/api/client.ts';
        window.cvCalls=[];window.popupCalls=[];window.failCv=false;window.delayCv=false;window.pendingCv=[];
        window.open=()=>{const tab={opener:window,closed:false,location:{replace(url){tab.url=url}},close(){tab.closed=true}};window.popupCalls.push(tab);return tab};
        apiClient.defaults.adapter=async config=>{
          window.cvCalls.push(config.url);
          if(window.delayCv)await new Promise(resolve=>window.pendingCv.push(resolve));
          if(window.failCv)throw new Error('controlled provider failure');
          return {data:{accessUrl:'https://api.cloudinary.com/signed?request='+window.cvCalls.length,expiresAtUtc:'2099-01-01T00:00:00Z'},status:200,statusText:'OK',headers:{},config};
        };
        window.loginCv=(id)=>{localStorage.setItem('cjs_access_token','token-'+id);update(s=>({...s,user:{id,role:'recruiter',name:id,email:id+'@test.local'}}))};
        window.loginCv('a');
        function Harness(){const [candidate,setCandidate]=useState(20);window.changeCandidate=setCandidate;
          const cv=useCandidateCvAccess(10,candidate);window.cvState=cv;
          return React.createElement(React.Fragment,null,
            React.createElement('button',{id:'inline',onClick:cv.toggle},'Inline'),
            React.createElement('button',{id:'newtab',onClick:cv.openInNewTab},'New tab'),
            cv.src&&React.createElement('iframe',{id:'preview',src:cv.src}),
            React.createElement('div',{id:'error'},cv.error));
        }
        createRoot(document.getElementById('root')).render(React.createElement(Harness));
      `},
      configureServer(vite){vite.middlewares.use(async(req,res,next)=>{
        if(req.url?.split('?')[0]!=="/__candidate_cv_test")return next()
        res.setHeader('Content-Type','text/html');res.end(await vite.transformIndexHtml(req.url,`<div id="root"></div><script type="module" src="${entry}"></script>`))
      })},
    }],server:{host:"127.0.0.1",port:0}})
  let browser
  try{
    await server.listen()
    browser=await puppeteer.launch({executablePath:chrome,headless:true})
    const page=await browser.newPage();const errors=[];page.on('pageerror',e=>errors.push(e.message))
    await page.setRequestInterception(true)
    page.on('request',req=>req.url().startsWith('https://api.cloudinary.com/')
      ?req.respond({status:200,contentType:'text/html',body:'Controlled document'}) :req.continue())
    await page.goto(`http://127.0.0.1:${server.httpServer.address().port}/__candidate_cv_test`)
    await page.waitForSelector('#inline')
    await page.click('#inline')
    await page.waitForSelector('#preview')
    assert.equal(await page.$eval('#preview',e=>e.src),'https://api.cloudinary.com/signed?request=1')
    await page.click('#inline');await page.waitForFunction(()=>!document.getElementById('preview'))
    await page.click('#newtab')
    await page.waitForFunction(()=>window.popupCalls[0]?.url)
    assert.equal(await page.evaluate(()=>window.popupCalls[0].url),'https://api.cloudinary.com/signed?request=2')
    await page.evaluate(()=>window.failCv=true)
    await page.click('#newtab')
    await page.waitForFunction(()=>window.popupCalls[1]?.closed)
    assert.ok(await page.$eval('#error',e=>e.textContent))
    await page.evaluate(()=>{window.failCv=false;window.delayCv=true})
    await page.click('#inline');await page.waitForFunction(()=>window.pendingCv.length===1)
    await page.evaluate(()=>window.changeCandidate(21))
    await page.waitForFunction(()=>window.cvState.loading===false)
    await page.evaluate(()=>{window.delayCv=false;window.pendingCv.shift()()})
    await page.waitForFunction(()=>window.cvState.loading===false)
    assert.equal(await page.$('#preview'),null)
    await page.click('#inline');await page.waitForSelector('#preview')
    assert.equal(await page.evaluate(()=>window.cvCalls.at(-1)),'/jobs/10/applications/21/cv/access')
    await page.evaluate(()=>window.loginCv('b'))
    await page.waitForFunction(()=>!document.getElementById('preview'))
    assert.deepEqual(errors,[])
  }finally{await browser?.close();await server.close();rmSync(cacheDir,{recursive:true,force:true})}
})
