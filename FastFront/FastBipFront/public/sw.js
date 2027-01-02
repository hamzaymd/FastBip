
/* FastBip service worker: app shell caching + Web Push delivery. */

const CACHE_NAME = 'fastbip-shell-v11'

const PRECACHE = [
  '/manifest.webmanifest',
  '/icons/icon-192.png',
  '/icons/icon-512.png',
  '/icons/notification-badge.png',
]

// Notification text per language. The server sends lang/dir with every push;
// these cover the fallback text, the action buttons and rows without lang.
const PUSH_TEXT = {
  en: {
    title: 'FastBip',
    body: 'You have a new order update.',
    track: 'Track order',
    ack: 'Got it',
    pad: 'Open order pad',
  },
  fr: {
    title: 'FastBip',
    body: 'Vous avez une nouvelle mise à jour de commande.',
    track: 'Suivre la commande',
    ack: 'Compris',
    pad: 'Ouvrir les commandes',
  },
  ar: {
    title: 'FastBip',
    body: 'لديك تحديث جديد للطلب.',
    track: 'تتبع الطلب',
    ack: 'حسنًا',
    pad: 'فتح لوحة الطلبات',
  },
}

const pushLanguage = (value) => (value === 'fr' || value === 'ar' ? value : 'en')

const ORDER_PATH = /^\/order\/([^/?#]+)$/

// A tenant logo URL must stay on this origin; otherwise use the FastBip icon.
function safeIconUrl(value) {
  if (!value) return null

  try {
    const parsed = new URL(value, self.location.origin)

    if (parsed.origin !== self.location.origin) return null

    return `${parsed.pathname}${parsed.search}`
  } catch {
    return null
  }
}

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
        try {
          client.postMessage({
            type: 'fastbip:push',
            payload: safePayload,
          })
        } catch {
          // A closed or frozen window must never stop the system notification.
        }
      }

      // Every repeated alert gets a unique tag and closes the previous one.
      // Android and iOS then ring and vibrate again for each reminder, instead
      // of silently replacing the notification that is already on screen.
      let tag = payload.tag

      if (payload.tag) {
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

      const lang = pushLanguage(payload.lang)
      const dir = lang === 'ar' ? 'rtl' : 'ltr'
      const text = PUSH_TEXT[lang]

      // Customer alerts have order-specific actions.
      const actions = ORDER_PATH.test(url)
        ? [
            { action: 'open', title: text.track },
            { action: 'ack', title: text.ack },
          ]
        : [{ action: 'open', title: text.pad }]

      await self.registration.showNotification(
        payload.title || text.title,
        {
          body: payload.body || text.body,
          // Colour logo for Android's large icon and desktop; the monochrome
          // silhouette is what Android draws in the status bar and header.
          // The server sends the workspace logo when the tenant has one.
          icon: safeIconUrl(payload.icon) || '/icons/icon-192.png',
          badge: '/icons/notification-badge.png',
          tag,
          renotify: Boolean(tag),
          // iOS uses the phone's system notification sound. Web Push cannot set
          // a custom sound; this flag only makes sure the alert is not silent.
          silent: false,
          vibrate: [0, 450, 200, 450, 200, 450, 200, 450],
          requireInteraction: true,
          timestamp: Date.now(),
          dir,
          lang,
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
