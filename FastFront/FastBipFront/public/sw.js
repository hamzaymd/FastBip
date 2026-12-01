
/* FastBip service worker: app shell caching + Web Push delivery. */

const CACHE_NAME = 'fastbip-shell-v6'

const PRECACHE = [
  '/manifest.webmanifest',
  '/icons/icon-192.png',
  '/icons/icon-512.png',
]

const ORDER_PATH = /^\/order\/([^/?#]+)$/

function safeNotificationUrl(value) {
  try {
    const parsed = new URL(value || '/orders', self.location.origin)

    if (parsed.origin !== self.location.origin) return '/orders'

    return `${parsed.pathname}${parsed.search}${parsed.hash}`
  } catch {
    return '/orders'
  }
}

const isHtml = (response) =>
  (response.headers.get('content-type') || '').includes('text/html')

self.addEventListener('install', (event) => {
  event.waitUntil(
    (async () => {
      const cache = await caches.open(CACHE_NAME)

      // Cache the app shell for offline navigation.
      await cache.add('/').catch(() => undefined)

      // Cache only real assets, never HTML fallback pages.
      await Promise.all(
        PRECACHE.map(async (url) => {
          try {
            const response = await fetch(url, { cache: 'no-cache' })

            if (response.ok && !isHtml(response)) {
              await cache.put(url, response)
            }
          } catch {
            // A later visit can populate the cache.
          }
        }),
      )

      await self.skipWaiting()
    })(),
  )
})

self.addEventListener('activate', (event) => {
  event.waitUntil(
    (async () => {
      const keys = await caches.keys()

      await Promise.all(
        keys
          .filter((key) => key !== CACHE_NAME)
          .map((key) => caches.delete(key)),
      )

      await self.clients.claim()
    })(),
  )
})

self.addEventListener('fetch', (event) => {
  const request = event.request

  if (request.method !== 'GET') return

  const url = new URL(request.url)

  if (url.origin !== self.location.origin) return

  // Navigation: network first, cached app shell as offline fallback.
  if (request.mode === 'navigate') {
    event.respondWith(
      (async () => {
        try {
          const response = await fetch(request)

          // Never replace the offline app shell with an error page.
          if (response.ok && isHtml(response)) {
            const cache = await caches.open(CACHE_NAME)
            await cache.put('/', response.clone())
          }

          return response
        } catch {
          return (await caches.match('/')) ?? Response.error()
        }
      })(),
    )

    return
  }

  // Built assets and icons are cache-first.
  const cacheable =
    url.pathname.startsWith('/assets/') ||
    url.pathname.startsWith('/icons/') ||
    url.pathname === '/manifest.webmanifest'

  if (!cacheable) return

  event.respondWith(
    (async () => {
      const cache = await caches.open(CACHE_NAME)
      const cached = await cache.match(request)

      if (cached && !isHtml(cached)) return cached

      if (cached) {
        await cache.delete(request)
      }

      const response = await fetch(request)

      if (response.ok && !isHtml(response)) {
        await cache.put(request, response.clone())
      }

      return response
    })(),
  )
})

const isIos =
  /iPad|iPhone|iPod/.test(self.navigator.userAgent) ||
  (self.navigator.platform === 'MacIntel' &&
    self.navigator.maxTouchPoints > 1)

self.addEventListener('push', (event) => {
  let payload = {
    title: 'FastBip',
    body: 'You have a new order update.',
    url: '/orders',
    tag: undefined,
  }

  if (event.data) {
    const raw = event.data.text()

    try {
      payload = { ...payload, ...JSON.parse(raw) }
    } catch {
      payload.body = raw
    }
  }

  event.waitUntil(
    (async () => {
      // Forward the push to open windows for the in-app animated banner.
      const windows = await self.clients.matchAll({
        type: 'window',
        includeUncontrolled: true,
      })

      const url = safeNotificationUrl(payload.url)

      // Send only the validated URL to the application.
      const safePayload = { ...payload, url }

      for (const client of windows) {
        client.postMessage({
          type: 'fastbip:push',
          payload: safePayload,
        })
      }

      // iOS needs a unique tag for each repeated alert.
      let tag = payload.tag

      if (isIos && payload.tag) {
        tag = `${payload.tag}-${Date.now()}`

        try {
          const shown = await self.registration.getNotifications()

          shown.forEach((notification) => {
            if (
              notification.tag &&
              notification.tag.startsWith(`${payload.tag}-`)
            ) {
              notification.close()
            }
          })
        } catch {
          // Notification listing is optional.
        }
      }

      // Customer alerts have order-specific actions.
      const actions = ORDER_PATH.test(url)
        ? [
            { action: 'open', title: 'Track order' },
            { action: 'ack', title: 'Got it' },
          ]
        : [{ action: 'open', title: 'Open order pad' }]

      await self.registration.showNotification(
        payload.title || 'FastBip',
        {
          body: payload.body || 'You have a new order update.',
          icon: '/icons/icon-192.png',
          badge: '/icons/icon-192.png',
          tag,
          renotify: Boolean(tag),
          vibrate: [0, 450, 200, 450, 200, 450, 200, 450],
          requireInteraction: true,
          timestamp: Date.now(),
          dir: 'ltr',
          lang: 'en',
          actions,
          data: { url },
        },
      )
    })(),
  )
})

self.addEventListener('notificationclick', (event) => {
  event.notification.close()

  // Revalidate the stored URL before using it.
  const url = safeNotificationUrl(event.notification.data?.url)
  const match = ORDER_PATH.exec(url)

  // Acknowledge customer alerts when the customer interacts with them.
  const acknowledge = match
    ? fetch(
        `/api/public/orders/${encodeURIComponent(
          decodeURIComponent(match[1]),
        )}/ack`,
        { method: 'POST' },
      ).catch(() => undefined)
    : Promise.resolve()

  // "Got it" acknowledges without opening the tracking page.
  if (event.action === 'ack') {
    event.waitUntil(acknowledge)
    return
  }

  const target = new URL(url, self.location.origin).href

  event.waitUntil(
    (async () => {
      await acknowledge

      const windows = await self.clients.matchAll({
        type: 'window',
        includeUncontrolled: true,
      })

      for (const client of windows) {
        if (client.url.startsWith(self.location.origin)) {
          await client.focus()

          if ('navigate' in client) {
            await client.navigate(target)
          }

          return
        }
      }

      await self.clients.openWindow(target)
    })(),
  )
})
