import { beforeEach, test } from "node:test"
import assert from "node:assert/strict"
import { readFileSync, existsSync } from "node:fs"
import { registerHooks } from "node:module"
import ts from "typescript"

const sourceRoot = new URL("../src/", import.meta.url).href
registerHooks({
  resolve(specifier, context, next) {
    if (context.parentURL?.startsWith(sourceRoot) && specifier.startsWith(".") && !/\.[a-z]+$/i.test(specifier)) {
      const candidate = new URL(specifier + ".ts", context.parentURL)
      if (existsSync(candidate)) return next(candidate.href, context)
    }
    return next(specifier, context)
  },
  load(url, context, next) {
    if (!url.startsWith(sourceRoot) || !url.endsWith(".ts")) return next(url, context)
    return { format: "module", shortCircuit: true, source: ts.transpileModule(
      readFileSync(new URL(url), "utf8").replaceAll("import.meta.env", "({VITE_API_BASE_URL:''})"),
      { compilerOptions: { target: ts.ScriptTarget.ES2022, module: ts.ModuleKind.ESNext } }).outputText }
  },
})
globalThis.localStorage = {getItem:()=>"test-token"}
const { recruitersApi } = await import("../src/api/recruiters.ts")
const { apiClient, getErrorMessage } = await import("../src/api/client.ts")
let calls
beforeEach(()=>{
  calls=[]
  apiClient.defaults.adapter=async config=>{
    calls.push(config)
    return {data:{accessUrl:"https://api.cloudinary.com/signed",expiresAtUtc:"2026-11-10T12:00:00Z"},status:200,statusText:"OK",headers:{},config}
  }
})

for (const download of [false,true]) test(`candidate CV signs a dedicated owned endpoint, download=${download}`,async()=>{
  const controller=new AbortController()
  const result=await recruitersApi.getCandidateCvAccess(10,20,download,controller.signal)
  assert.equal(result.accessUrl,"https://api.cloudinary.com/signed")
  assert.equal(calls[0].url,"/jobs/10/applications/20/cv/access")
  assert.deepEqual(calls[0].params,{download})
  assert.equal(calls[0].headers.Authorization,"Bearer test-token")
  assert.equal(calls[0].signal,controller.signal)
})

test("canceling before dispatch prevents a retired candidate request from being sent",async()=>{
  const controller=new AbortController();controller.abort()
  await assert.rejects(()=>recruitersApi.getCandidateCvAccess(10,20,false,controller.signal))
  assert.equal(calls.length,0)
})

test("storage failures have localized user messages without provider details",()=>{
  for(const [code,message] of [[8201,/chưa được cấu hình/],[8202,/Không thể tải/],[8203,/Chưa thể xóa/]]) {
    const result=getErrorMessage({isAxiosError:true,response:{status:503,data:{code,detail:'provider-secret'}}})
    assert.match(result,message)
    assert.doesNotMatch(result,/provider-secret/)
  }
})
