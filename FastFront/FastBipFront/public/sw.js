/* FastBip service worker: app shell caching + Web Push delivery. */
const CACHE_NAME = 'fastbip-shell-v5'
const PRECACHE = ['/manifest.webmanifest', '/icons/icon-192.png', '/icons/icon-512.png']

const ORDER_PATH = /\/order\/([^/?#]+)/

const isHtml = (response) =>
  (response.headers.get('content-type') || '').includes('text/html')

self.addEventListener('install', (event) => {
  event.waitUntil(
    (async () => {
      const cache = await caches.open(CACHE_NAME)

      // The app shell is HTML; every other asset must be a real binary.
      // A dev server can answer an unknown asset path with index.html,
      // so HTML is never cached under an icon or manifest URL.
      await cache.add('/').catch(() => undefined)

      await Promise.all(
        PRECACHE.map(async (url) => {
          try {
            const response = await fetch(url, { cache: 'no-cache' })
            if (response.ok && !isHtml(response)) await cache.put(url, response)
          } catch {
            // First visit may be offline; the next visit fills the cache.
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
        keys.filter((key) => key !== CACHE_NAME).map((key) => caches.delete(key)),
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

  // Pages: always try the network so a redeploy is picked up, fall back offline.
  if (request.mode === 'navigate') {
    event.respondWith(
      (async () => {
        try {
          const response = await fetch(request)
          const cache = await caches.open(CACHE_NAME)
          cache.put('/', response.clone())
          return response
        } catch {
          return (await caches.match('/')) ?? Response.error()
        }
      })(),
    )
    return
  }

  // Built assets and icons are content-hashed, so cache-first is safe.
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
      if (cached) await cache.delete(request)

      const response = await fetch(request)
      if (response.ok && !isHtml(response)) {
        cache.put(request, response.clone())
      }
      return response
    })(),
  )
})

const isIos =
  /iPad|iPhone|iPod/.test(self.navigator.userAgent) ||
  (self.navigator.platform === 'MacIntel' && self.navigator.maxTouchPoints > 1)

self.addEventListener('push', (event) => {
  let payload = {
    title: 'FastBip',
    body: 'You have a new order update.',
    url: '/orders',
    tag: undefined,
  }

  if (event.data) {
    try {
      payload = { ...payload, ...event.data.json() }
    } catch {
      payload.body = event.data.text()
    }
  }

  event.waitUntil(
    (async () => {
      // Hand the push to every open tab/window so the app can show its own
      // animated banner while it is in the foreground. The system notification
      // below still covers the backgrounded/closed app.
      const windows = await self.clients.matchAll({
        type: 'window',
        includeUncontrolled: true,
      })

      for (const client of windows) {
        client.postMessage({ type: 'fastbip:push', payload })
      }

      // iOS does not re-alert when a notification with the same tag replaces an
      // older one, so every repeated "still not picked up" alert needs its own
      // tag there. Older alerts are cleared so the notification list stays tidy.
      let tag = payload.tag

      if (isIos && payload.tag) {
        tag = `${payload.tag}-${Date.now()}`

        try {
          const shown = await self.registration.getNotifications()
          shown.forEach((notification) => {
            if (notification.tag.startsWith(`${payload.tag}-`)) notification.close()
          })
        } catch {
          // Notification listing is optional; the new alert still shows.
        }
      }

      const url = payload.url || '/orders'

      // Customer alerts can be acknowledged from the notification itself;
      // staff alerts only need to open the queue.
      const actions = ORDER_PATH.test(url)
        ? [
            { action: 'open', title: 'Track order' },
            { action: 'ack', title: 'Got it' },
          ]
        : [{ action: 'open', title: 'Open order pad' }]

      await self.registration.showNotification(payload.title, {
        body: payload.body,
        icon: '/icons/icon-192.png',
        badge: '/icons/icon-192.png',
        tag,
        renotify: Boolean(tag),
        // Android honours the vibration pattern; iOS ignores it and uses the
        // system notification sound/haptic instead. requireInteraction keeps the
        // alert on screen on desktop Chromium until it is dismissed.
        vibrate: [0, 450, 200, 450, 200, 450, 200, 450],
        requireInteraction: true,
        timestamp: Date.now(),
        dir: 'ltr',
        lang: 'en',
        actions,
        data: { url },
      })
    })(),
  )
})

self.addEventListener('notificationclick', (event) => {
  event.notification.close()

  const url = event.notification.data?.url || '/orders'

  // "Got it" only stops the repeats: the customer already saw the order is ready.
  if (event.action === 'ack') {
    const match = ORDER_PATH.exec(url)

    if (match) {
      event.waitUntil(
        fetch(`/api/public/orders/${encodeURIComponent(decodeURIComponent(match[1]))}/ack`, {
          method: 'POST',
        }).catch(() => undefined),
      )
    }

    return
  }

  const target = new URL(url, self.location.origin).href

  event.waitUntil(
    (async () => {
      const windows = await self.clients.matchAll({
        type: 'window',
        includeUncontrolled: true,
      })

      for (const client of windows) {
        if (client.url.startsWith(self.location.origin)) {
          await client.focus()
          if ('navigate' in client) await client.navigate(target)
          return
        }
      }

      await self.clients.openWindow(target)
    })(),
  )
})
