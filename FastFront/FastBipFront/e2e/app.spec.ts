import { expect, test, type Page, type APIRequestContext } from '@playwright/test'

const PASSWORD = 'QaE2ePass!2026'

function uniqueSuffix(): string {
  return `${Date.now().toString(36)}${Math.random().toString(36).slice(2, 6)}`
}

async function registerAccount(request: APIRequestContext, email: string, username: string, businessName: string) {
  const response = await request.post('/api/Auth/register', {
    data: {
      firstName: 'Qa',
      lastName: 'E2e',
      email,
      username,
      password: PASSWORD,
      businessName,
    },
  })
  expect(response.status()).toBe(200)
}

async function loginViaUi(page: Page, email: string, password = PASSWORD, expectedPath = '/') {
  await page.goto('/login')
  await page.locator('#login-identifier').fill(email)
  await page.locator('#login-password').fill(password)
  await page.locator('button[type="submit"]').click()
  await page.waitForURL((url) => url.pathname === expectedPath)
}

test('owner signs in, takes an order, and the customer tracking page updates to Ready', async ({
  page,
  request,
}) => {
  const suffix = uniqueSuffix()
  const email = `qa-e2e-${suffix}@example.test`
  const username = `qae2e${suffix}`

  await registerAccount(request, email, username, `QA E2E ${suffix}`)
  await loginViaUi(page, email)

  const token = await page.evaluate(() => window.localStorage.getItem('fastbip.token'))
  expect(token).toBeTruthy()

  // Create the first store for this fresh trial workspace through the API.
  const storeResponse = await request.post('/api/Stores', {
    headers: { Authorization: `Bearer ${token}` },
    data: { name: 'Counter' },
  })
  expect(storeResponse.status()).toBe(201)
  const store = (await storeResponse.json()) as { id: string }

  // Take order #1 from the real order pad.
  await page.goto('/orders')
  await expect(page.getByText('New order')).toBeVisible()
  const createButton = page.getByRole('button', { name: 'Create order' })
  await expect(createButton).toBeEnabled()
  await createButton.click()
  await expect(page.getByText('Just created')).toBeVisible()

  // Read the customer link created by the API and open it as the customer.
  const ordersResponse = await request.get(`/api/orders?storeId=${store.id}`, {
    headers: { Authorization: `Bearer ${token}` },
  })
  expect(ordersResponse.ok()).toBeTruthy()
  const orders = (await ordersResponse.json()) as Array<{
    id: string
    orderNumber: string
    customerUrl: string
    status: string
  }>
  const order = orders.find((item) => item.orderNumber === '1')
  expect(order).toBeTruthy()

  const trackingPage = await page.context().newPage()
  await trackingPage.goto(new URL(order!.customerUrl).pathname)
  await expect(trackingPage.getByText('Order #1')).toBeVisible()
  await expect(trackingPage.getByText('Pending', { exact: true })).toBeVisible()

  // Staff mark the order ready; the tracking page polls and shows Ready.
  const readyResponse = await request.patch(`/api/orders/${order!.id}/ready`, {
    headers: { Authorization: `Bearer ${token}` },
  })
  expect(readyResponse.status()).toBe(200)

  await expect(trackingPage.getByText('Ready', { exact: true })).toBeVisible({
    timeout: 12_000,
  })

  await trackingPage.close()
})

test('owner onboards an employee; employee takes an order; customer tracking updates through Ready and Completed', async ({
  browser,
  page,
  request,
}) => {
  const suffix = uniqueSuffix()
  const ownerEmail = `qa-e2e-owner-${suffix}@example.test`
  const staffEmail = `qa-e2e-staff-${suffix}@example.test`

  await registerAccount(request, ownerEmail, `qae2eowner${suffix}`, `QA E2E ${suffix} Staff Flow`)
  await loginViaUi(page, ownerEmail)

  const ownerToken = await page.evaluate(() => window.localStorage.getItem('fastbip.token'))
  expect(ownerToken).toBeTruthy()

  const storeResponse = await request.post('/api/Stores', {
    headers: { Authorization: `Bearer ${ownerToken}` },
    data: { name: 'Staff Counter' },
  })
  expect(storeResponse.status()).toBe(201)
  const store = (await storeResponse.json()) as { id: string }

  // The owner onboards a staff account through the same API the Business page uses.
  const addEmployee = await request.post(`/api/Stores/${store.id}/employees`, {
    headers: { Authorization: `Bearer ${ownerToken}` },
    data: {
      email: staffEmail,
      createAccount: true,
      firstName: 'Qa',
      lastName: 'Staff',
    },
  })
  expect(addEmployee.status()).toBe(200)
  const employee = (await addEmployee.json()) as { temporaryPassword?: string; role?: string }
  expect(employee.role).toBe('Employee')
  expect(employee.temporaryPassword).toBeTruthy()

  // The employee signs in with the one-time password in a fresh browser context.
  const staffContext = await browser.newContext()
  const customerContext = await browser.newContext()
  try {
    const staffPage = await staffContext.newPage()
    await loginViaUi(staffPage, staffEmail, employee.temporaryPassword!, '/orders')
    // The Employee role sees the simplified "Order pad" wording.
    await expect(staffPage.getByRole('heading', { name: 'Order pad' })).toBeVisible()
    // Staff have no dashboard: the home path sends them to the order pad.
    await staffPage.goto('/')
    await staffPage.waitForURL((url) => url.pathname === '/orders')
    const createButton = staffPage.getByRole('button', { name: 'Create order' })
    await expect(createButton).toBeEnabled()
    await createButton.click()
    await expect(staffPage.getByText('Just created')).toBeVisible()

    const staffToken = await staffPage.evaluate(() => window.localStorage.getItem('fastbip.token'))
    expect(staffToken).toBeTruthy()
    const ordersResponse = await request.get(`/api/orders?storeId=${store.id}`, {
      headers: { Authorization: `Bearer ${staffToken}` },
    })
    expect(ordersResponse.ok()).toBeTruthy()
    const orders = (await ordersResponse.json()) as Array<{
      orderNumber: string
      customerUrl: string
      status: string
    }>
    const order = orders.find((item) => item.orderNumber === '1')
    expect(order).toBeTruthy()

    // The customer opens the tracking link on a separate session.
    const trackingPage = await customerContext.newPage()
    await trackingPage.goto(new URL(order!.customerUrl).pathname)
    await expect(trackingPage.getByText('Order #1')).toBeVisible()
    await expect(trackingPage.getByText('Pending', { exact: true })).toBeVisible()

    // The order pad shows actions in both the "Just created" card and the
    // orders table, so target the first one (the created-order card).
    await staffPage.getByRole('button', { name: 'Preparing' }).first().click()
    await staffPage.getByRole('button', { name: 'Mark ready' }).first().click()
    await expect(trackingPage.getByText('Ready', { exact: true })).toBeVisible({
      timeout: 12_000,
    })
    await expect(trackingPage.getByText('Ready for pickup', { exact: true })).toBeVisible()

    // The employee completes the order; the customer page stops polling on Completed.
    await staffPage.getByRole('button', { name: 'Completed', exact: true }).first().click()
    await expect(trackingPage.getByText('Completed', { exact: true })).toBeVisible({
      timeout: 12_000,
    })
    await expect(trackingPage.getByText('Collected', { exact: true })).toBeVisible()
  } finally {
    await staffContext.close()
    await customerContext.close()
  }
})

test('visitor creates an account in the signup form and signs in', async ({ page }) => {
  const suffix = uniqueSuffix()
  const email = `qa-e2e-${suffix}@example.test`
  const username = `qae2e${suffix}`

  await page.goto('/register')
  await page.locator('#register-first-name').fill('Qa')
  await page.locator('#register-last-name').fill('E2e')
  await page.locator('#register-business-name').fill(`QA E2E ${suffix}`)
  await page.locator('#register-email').fill(email)
  await page.locator('#register-username').fill(username)
  await page.locator('#register-password').fill(PASSWORD)
  await page.locator('#register-confirm-password').fill(PASSWORD)
  await page.locator('button[type="submit"]').click()

  await expect(page.getByRole('link', { name: 'Go to sign in' })).toBeVisible()
  await page.getByRole('link', { name: 'Go to sign in' }).click()
  await page.waitForURL((url) => url.pathname === '/login')

  await page.locator('#login-identifier').fill(email)
  await page.locator('#login-password').fill(PASSWORD)
  await page.locator('button[type="submit"]').click()
  await page.waitForURL((url) => url.pathname === '/')

  const token = await page.evaluate(() => window.localStorage.getItem('fastbip.token'))
  expect(token).toBeTruthy()
})

test('forgot-password page submits and shows the API error when email is not configured', async ({
  page,
}) => {
  await page.goto('/forgot-password')
  await page.locator('input[type="email"]').fill('nobody@example.test')
  await page.locator('button[type="submit"]').click()

  // The local container has no SMTP settings: the API answers 503 and the page
  // must show that message instead of pretending the mail was sent.
  await expect(page.getByText(/not configured|envoy|غير/i).first()).toBeVisible()
})
