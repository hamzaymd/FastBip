/* Fresh concurrency and load test for FastBip. Run against a local server:
 *   node tools/stress-test.mjs http://127.0.0.1:8099
 */

const base = (process.argv[2] ?? 'http://127.0.0.1:8099').replace(/\/$/, '')
const suffix = Math.random().toString(36).slice(2, 10)
const password = 'StressTest!2026'

async function request(method, path, body, token) {
  const started = performance.now()
  const response = await fetch(base + path, {
    method,
    headers: {
      ...(body ? { 'Content-Type': 'application/json' } : {}),
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
    },
    body: body ? JSON.stringify(body) : undefined,
  })
  const ms = performance.now() - started
  let data = null
  try {
    data = await response.json()
  } catch {
    // empty body
  }
  return { status: response.status, ms, data }
}

function percentile(values, p) {
  if (values.length === 0) return 0
  const sorted = [...values].sort((a, b) => a - b)
  const index = Math.min(sorted.length - 1, Math.ceil((p / 100) * sorted.length) - 1)
  return Math.round(sorted[index] * 10) / 10
}

function summary(results) {
  const ms = results.map((r) => r.ms)
  const errors = results.filter((r) => r.status >= 400 || r.status === 0).length
  return {
    requests: results.length,
    errorRatePct: Math.round((errors / results.length) * 10000) / 100,
    avgMs: Math.round((ms.reduce((a, b) => a + b, 0) / ms.length) * 10) / 10,
    p95Ms: percentile(ms, 95),
    p99Ms: percentile(ms, 99),
  }
}

const register = await request('POST', '/api/Auth/register', {
  firstName: 'Stress',
  lastName: 'Tester',
  email: `stress${suffix}@example.test`,
  username: `stress${suffix}`,
  password,
  businessName: `Stress ${suffix}`,
})
if (register.status !== 200) throw new Error(`register failed: ${register.status}`)

const login = await request('POST', '/api/Auth/login', {
  username: `stress${suffix}`,
  password,
})
if (login.status !== 200) throw new Error(`login failed: ${login.status}`)
const token = login.data.token

const store = await request('POST', '/api/Stores', { name: `Store ${suffix}` }, token)
if (store.status !== 201) throw new Error(`store failed: ${store.status} ${JSON.stringify(store.data)}`)
const storeId = store.data.id

// A. Same FastBip number selected at the same time by 20 employees.
const sameNumber = await Promise.all(
  Array.from({ length: 20 }, () =>
    request('POST', '/api/orders', { storeId, orderNumber: '7' }, token),
  ),
)
const sameNumberWins = sameNumber.filter((r) => r.status === 200).length
const sameNumberConflicts = sameNumber.filter((r) => r.status === 400 || r.status === 409).length

// Clean up the winning order so more numbers are free.
const winner = sameNumber.find((r) => r.status === 200)?.data
if (winner) await request('PATCH', `/api/orders/${winner.id}/cancel`, undefined, token)

// B. Twenty different numbers taken at the same time.
const distinct = await Promise.all(
  Array.from({ length: 20 }, (_, index) =>
    request('POST', '/api/orders', { storeId, orderNumber: String(index + 1) }, token),
  ),
)
const created = distinct.filter((r) => r.status === 200).map((r) => r.data)
const distinctFailures = distinct.filter((r) => r.status !== 200).length

// C. Two employees mark the same orders Ready at the same time.
const statusPairs = await Promise.all(
  created.map(async (order) => {
    const pair = await Promise.all([
      request('PATCH', `/api/orders/${order.id}/ready`, undefined, token),
      request('PATCH', `/api/orders/${order.id}/ready`, undefined, token),
    ])
    return pair.map((r) => r.status)
  }),
)
const crossOrderProblems = statusPairs.filter(
  (pair) => pair.filter((s) => s === 200).length !== 1,
).length

// D. Verify the board: unique active numbers, every status Ready.
const board = await request('GET', `/api/orders?storeId=${storeId}`, undefined, token)
const active = (board.data ?? []).filter((o) =>
  ['Pending', 'Preparing', 'Ready'].includes(o.status),
)
const numbers = active.map((o) => o.orderNumber)
const duplicateActiveNumbers = numbers.length - new Set(numbers).size
const wrongStatus = active.filter((o) => o.status !== 'Ready').length

// E. Burst: authenticated staff order board (no strict rate limit).
const burstCount = 240
const burstConcurrency = 24
const burstResults = []
let cursor = 0
const burstStart = performance.now()
await Promise.all(
  Array.from({ length: burstConcurrency }, async () => {
    while (cursor < burstCount) {
      cursor += 1
      burstResults.push(await request('GET', `/api/orders?storeId=${storeId}`, undefined, token))
    }
  }),
)
const burstDurationSec = (performance.now() - burstStart) / 1000
const burstSummary = summary(burstResults)

// F. Public store board burst (rate limit is 60/min per IP by design).
const publicCount = 100
const publicResults = []
cursor = 0
await Promise.all(
  Array.from({ length: 10 }, async () => {
    while (cursor < publicCount) {
      cursor += 1
      publicResults.push(
        await request('GET', `/api/public/stores/${storeId}/orders`),
      )
    }
  }),
)
const publicSummary = summary(publicResults)
const publicRateLimited = publicResults.filter((r) => r.status === 429).length

console.log(
  JSON.stringify(
    {
      base,
      concurrency: {
        sameNumberRequests: sameNumber.length,
        sameNumberWins,
        sameNumberConflicts,
        duplicateActiveNumbers,
        distinctNumberRequests: distinct.length,
        distinctNumberFailures: distinctFailures,
        duplicateReadyPairs: crossOrderProblems,
        wrongStatusAfterReady: wrongStatus,
      },
      staffBoardLoad: {
        ...burstSummary,
        concurrency: burstConcurrency,
        durationSec: Math.round(burstDurationSec * 100) / 100,
        requestsPerSecond: Math.round((burstCount / burstDurationSec) * 10) / 10,
      },
      publicBoardLoad: {
        ...publicSummary,
        concurrency: 10,
        rateLimited429: publicRateLimited,
      },
    },
    null,
    2,
  ),
)
