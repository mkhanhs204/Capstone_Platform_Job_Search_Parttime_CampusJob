import test from "node:test"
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
      const index = new URL(specifier + "/index.ts", context.parentURL)
      if (existsSync(index)) return next(index.href, context)
    }
    return next(specifier, context)
  },
  load(url, context, next) {
    if (url.startsWith(sourceRoot) && new URL(url).pathname.endsWith(".ts")) {
      return {
        format: "module",
        shortCircuit: true,
        source: ts.transpileModule(
          readFileSync(new URL(url), "utf8").replaceAll("import.meta.env", "({ VITE_API_BASE_URL: '' })"),
          { compilerOptions: { target: ts.ScriptTarget.ES2022, module: ts.ModuleKind.ESNext } },
        ).outputText,
      }
    }
    return next(url, context)
  },
})

const storage = new Map()
globalThis.localStorage = {
  getItem: (k) => (storage.has(k) ? storage.get(k) : null),
  setItem: (k, v) => storage.set(k, String(v)),
  removeItem: (k) => storage.delete(k),
  clear: () => storage.clear(),
}
globalThis.window = { localStorage: globalThis.localStorage, dispatchEvent: () => true, addEventListener: () => {} }

const { apiClient } = await import("../src/api/client.ts")
const { recruitersApi, recruiterVerificationModerationApi } = await import("../src/api/recruiters.ts")

test("submitVerification sends FormData with EmployerType, fields, and aligned DocumentTypes", async () => {
  let capturedConfig = null
  apiClient.defaults.adapter = async (config) => {
    capturedConfig = config
    return {
      config,
      status: 200,
      statusText: "OK",
      headers: {},
      data: {
        id: 101,
        recruiterId: "rec-1",
        companyName: "Công ty TNHH ABC",
        employerType: "ENTERPRISE",
        status: "PENDING_REVIEW",
        documents: [],
      },
    }
  }

  storage.set("cjs_access_token", "token-rec")
  const fakeFile = new File(["dummy"], "dkdn.pdf", { type: "application/pdf" })

  const res = await recruitersApi.submitVerification({
    employerType: "ENTERPRISE",
    agreePrivacyPolicy: true,
    contactPersonName: "Nguyễn An",
    contactPersonRole: "HR",
    contactPhone: "0912345678",
    contactEmail: "hr@abc.vn",
    workplaceAddress: "100 Hoàng Quốc Việt, Hà Nội",
    legalCompanyName: "Công ty TNHH ABC",
    enterpriseTaxCode: "0109998888",
    registeredHeadquartersAddress: "100 Hoàng Quốc Việt, Hà Nội",
    legalRepresentativeName: "Trần Bình",
    documents: [{ file: fakeFile, documentType: "BUSINESS_LICENSE" }],
  })

  assert.equal(res.id, 101)
  assert.equal(capturedConfig.url, "/recruiters/me/verification")
  assert.equal(capturedConfig.method, "post")
  assert.ok(capturedConfig.data instanceof FormData)
  assert.equal(capturedConfig.data.get("EmployerType"), "ENTERPRISE")
  assert.equal(capturedConfig.data.get("EnterpriseTaxCode"), "0109998888")
  assert.equal(capturedConfig.data.get("DocumentTypes"), "BUSINESS_LICENSE")
})

test("manager moderation API calls queue, review, and signed document access endpoints", async () => {
  const calls = []
  apiClient.defaults.adapter = async (config) => {
    calls.push({ url: config.url, method: config.method, params: config.params, data: config.data })
    if (config.url === "/moderation/recruiter-verifications") {
      return { config, status: 200, statusText: "OK", headers: {}, data: { items: [], totalCount: 0 } }
    }
    if (config.url === "/moderation/recruiter-verifications/101/review") {
      return { config, status: 200, statusText: "OK", headers: {}, data: { id: 101, status: "VERIFIED" } }
    }
    return { config, status: 200, statusText: "OK", headers: {}, data: { url: "https://signed.test/doc", expiresAtUtc: "2026-11-18T00:00:00Z" } }
  }

  storage.set("cjs_access_token", "token-mgr")

  await recruiterVerificationModerationApi.listRequests({ status: "PENDING_REVIEW", employerType: "ENTERPRISE" })
  const reviewed = await recruiterVerificationModerationApi.reviewRequest(101, {
    decision: "APPROVED",
    reviewNotes: "Tra cứu dangkykinhdoanh.gov.vn hợp lệ",
  })
  const access = await recruiterVerificationModerationApi.getDocumentAccess(55, false)

  assert.equal(reviewed.status, "VERIFIED")
  assert.equal(access.url, "https://signed.test/doc")
  assert.equal(calls.length, 3)
  assert.equal(calls[2].url, "/moderation/recruiter-verifications/documents/55/access")
})
