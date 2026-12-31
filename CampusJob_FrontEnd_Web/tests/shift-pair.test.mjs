import assert from "node:assert/strict"
import { readFileSync } from "node:fs"
import test from "node:test"
import ts from "typescript"

const source = readFileSync(new URL("../src/utils/pendingShiftPair.ts", import.meta.url), "utf8")
const compiled = ts.transpileModule(source, {
  compilerOptions: { target: ts.ScriptTarget.ES2022, module: ts.ModuleKind.ESNext },
}).outputText
const pending = await import(`data:text/javascript;base64,${Buffer.from(compiled).toString("base64")}`)

const store = new Map()
globalThis.sessionStorage = {
  getItem: (key) => store.get(key) ?? null,
  setItem: (key, value) => store.set(key, String(value)),
  removeItem: (key) => store.delete(key),
}

const pair = {
  userId: "me", primaryApplicationId: 1, primaryTitle: "Ca 1", secondJobId: 7, secondShiftRef: "slot:12",
  restMinutes: 15, primaryLeaveAtLocal: null, secondaryLeaveAtLocal: "2026-12-29T12:20", savedAt: 1000,
}

test("a pending pair never stores coordinates", () => {
  pending.savePendingShiftPair({ ...pair, latitude: 21.03, longitude: 105.78, origin: { latitude: 1 } })
  const raw = store.get(pending.PENDING_PAIR_KEY)
  assert.doesNotMatch(raw, /latitude|longitude|origin|105\.78/)
  assert.deepEqual(pending.readPendingShiftPair("me", 1000), pair)
})

test("another account or an old entry is dropped", () => {
  for (const [userId, now] of [["someone-else", 1000], ["me", 1000 + pending.PENDING_PAIR_MAX_AGE_MS + 1]]) {
    pending.savePendingShiftPair(pair)
    assert.equal(pending.readPendingShiftPair(userId, now), null)
    assert.equal(store.size, 0)
  }
  pending.savePendingShiftPair(pair)
  assert.equal(pending.readPendingShiftPair(undefined, 1000), null)
  assert.equal(store.size, 1)
})

test("a shift reference matches only its own kind of application", () => {
  assert.ok(pending.matchesShiftRef({ jobTimeSlotId: 12 }, "slot:12"))
  assert.ok(!pending.matchesShiftRef({ jobTimeSlotId: 12 }, "recurring:12"))
  assert.ok(pending.matchesShiftRef({ jobRecurringShiftId: 12 }, "recurring:12"))
  assert.equal(pending.shiftIdFromRef("recurring:30"), 30)
})
