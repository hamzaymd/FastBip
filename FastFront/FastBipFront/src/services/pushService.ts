import { apiRequest } from './apiClient'
import { storedLanguage } from '../i18n/messages'

interface PushKeyResponse {
  publicKey: string
  enabled: boolean
}

export interface PushDeviceStatus {
  id: string
  /** Browser/phone name sent by the device; empty for older rows. */
  label: string
  language: string
  lastSuccessAt: string | null
  lastError: string | null
  failedCount: number
  failing: boolean
  thisAccount: boolean
  createdAt: string
}

export interface PushFailure {
  title: string
  error: string | null
  at: string
  /** Null while the server is still retrying this alert. */
  completedAt: string | null
}

export interface PushStatus {
  /** Devices the server can deliver to for this account. */
  devices: number
  /** Last time a push service accepted a notification. */
  lastSuccessAt: string | null
  /** Most recent delivery error, null when every device is healthy. */
  lastError: string | null
  /** Staff devices that can receive this workspace's alerts. */
  deviceList?: PushDeviceStatus[]
  /** Devices in the workspace whose last delivery failed. */
  failingDevices?: number
  /** Consecutive failures after which a device is removed. */
  removeAfterFailures?: number
  /** Alerts the server could not deliver in the last 24 hours. */
  recentFailures?: PushFailure[]
}

export interface PushState {
  /** The browser exposes Service Worker + Push APIs. */
  supported: boolean
  /** Running as an installed app rather than a browser tab. */
  standalone: boolean
  /** iPhone/iPad: push only works from the home-screen app, iOS 16.4+. */
  ios: boolean
  /** iPhone/iPad system version (e.g. 16.4), when the user agent exposes it. */
  iosVersion: number | null
  permission: NotificationPermission | 'unsupported'
  /** This device already has a subscription in the browser. */
  subscribed: boolean
  /** The API has VAPID keys configured. */
  serverEnabled: boolean
}

const ORDER_PUSH_PREFIX = 'fastbip.orderPush.'

/** Fired when this device turns order alerts on or off, in any tab. */
export const ORDER_PUSH_CHANGED_EVENT = 'fastbip:order-push-changed'

function isIos(): boolean {
  return (
    /iPad|iPhone|iPod/.test(navigator.userAgent) ||
    (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1)
  )
}

function iosVersion(): number | null {
  if (!isIos()) return null

  // Safari reports "OS 16_4 like Mac OS X". iPadOS 13+ reports itself as a Mac
  // and exposes no version, so the answer is then simply unknown.
  const match = /OS (\d+)[._](\d+)/.exec(navigator.userAgent)

  return match ? Number(`${match[1]}.${match[2]}`) : null
}

/** Browser running on iPhone/iPad, as far as the user agent tells. */
export type IosBrowser =
  | 'safari'
  | 'chrome'
  | 'firefox'
  | 'edge'
  | 'opera'
  | 'in-app'
  | 'other'

function iosBrowserName(): IosBrowser {
  const ua = navigator.userAgent

  // Social and other apps open links in their own browser: no Home Screen there.
  if (/FBAN|FBAV|Instagram|Messenger|WhatsApp|Line\/|Snapchat|TikTok|Twitter|GSA\//.test(ua))
    return 'in-app'
  if (/CriOS/.test(ua)) return 'chrome'
  if (/FxiOS/.test(ua)) return 'firefox'
  if (/EdgiOS/.test(ua)) return 'edge'
  if (/OPiOS/.test(ua)) return 'opera'
  if (/Safari\//.test(ua)) return 'safari'
  return 'other'
}

const IOS_BROWSER_LABEL: Record<IosBrowser, string> = {
  safari: 'Safari',
  chrome: 'Chrome',
  firefox: 'Firefox',
  edge: 'Edge',
  opera: 'Opera',
  'in-app': 'this app',
  other: 'this browser',
}

function isStandalone(): boolean {
  return (
    window.matchMedia('(display-mode: standalone)').matches ||
    (navigator as Navigator & { standalone?: boolean }).standalone === true
  )
}

function supportsPush(): boolean {
  return 'serviceWorker' in navigator && 'PushManager' in window && 'Notification' in window
}

/** True when a subscription was created with the key the server uses now. */
function usesSameKey(
  subscribedKey: ArrayBuffer | null | undefined,
  currentKey: Uint8Array,
): boolean {
  if (!subscribedKey) return false

  const bytes = new Uint8Array(subscribedKey)
  return (
    bytes.length === currentKey.length &&
    bytes.every((value, index) => value === currentKey[index])
  )
}

/** VAPID keys arrive base64url encoded; PushManager wants raw bytes. */
function urlBase64ToUint8Array(base64Url: string): Uint8Array {
  const padding = '='.repeat((4 - (base64Url.length % 4)) % 4)
  const base64 = (base64Url + padding).replace(/-/g, '+').replace(/_/g, '/')
  const binary = window.atob(base64)
  const bytes = new Uint8Array(binary.length)

  for (let index = 0; index < binary.length; index += 1) {
    bytes[index] = binary.charCodeAt(index)
  }

  return bytes
}

let keyPromise: Promise<PushKeyResponse> | null = null
let registrationPromise: Promise<ServiceWorkerRegistration> | null = null

/** VAPID public key, fetched once and reused for the next subscribe. */
function getPushKey(): Promise<PushKeyResponse> {
  if (!keyPromise) {
    keyPromise = apiRequest<PushKeyResponse>('/api/push/key', { auth: false }).catch(
      (error) => {
        keyPromise = null
        throw error
      },
    )
  }

  return keyPromise
}

function getRegistration(): Promise<ServiceWorkerRegistration> {
  if (!registrationPromise) {
    registrationPromise = (async () => {
      if (!('serviceWorker' in navigator)) {
        throw new Error('This browser does not support service workers.')
      }

      // Always check the server for a newer service worker so a fixed push
      // handler reaches phones without waiting on the HTTP cache.
      const registration = await navigator.serviceWorker.register('/sw.js', {
        updateViaCache: 'none',
      })
      await navigator.serviceWorker.ready
      // Check for a newer worker without holding up the tap that enables push.
      void registration.update().catch(() => undefined)

      return registration
    })().catch((error) => {
      registrationPromise = null
      throw error
    })
  }

  return registrationPromise
}

/**
 * Starts the service worker and downloads the VAPID key before the user taps.
 * iOS drops a tap's activation if too much awaits before subscribe(), so the
 * work is done at page load and the tap path has almost no waits left.
 */
function warmUp(): void {
  if (!supportsPush()) return

  getPushKey().catch(() => undefined)
  getRegistration().catch(() => undefined)
}

/**
 * Asks for permission (from the tap, before any await) and returns a browser
 * subscription bound to the server's current VAPID key.
 */
async function ensureSubscription(): Promise<PushSubscription> {
  if (!supportsPush()) {
    throw new Error('This browser does not support push notifications.')
  }

  if (isIos() && !isStandalone()) {
    throw new Error(
      'On iPhone and iPad, add FastBip to the Home Screen first (Share → Add to Home Screen), open it from there, then enable notifications.',
    )
  }

  // Must run directly from the tap: Safari and iOS reject late permission prompts.
  const permission = await Notification.requestPermission()
  if (permission !== 'granted') {
    throw new Error('Notification permission was not granted.')
  }

  // Both are normally already cached by warmUp(), so subscribe() runs at once.
  const [key, registration] = await Promise.all([getPushKey(), getRegistration()])
  if (!key.enabled || !key.publicKey) {
    throw new Error('Push notifications are not configured on the server.')
  }
  const applicationServerKey = urlBase64ToUint8Array(key.publicKey)
  let subscription = await registration.pushManager.getSubscription()

  // A subscription bound to an older VAPID key is rejected by the push
  // service, so replace it instead of silently reusing it.
  if (
    subscription &&
    !usesSameKey(subscription.options.applicationServerKey, applicationServerKey)
  ) {
    await subscription.unsubscribe()
    subscription = null
  }

  subscription ??= await registration.pushManager.subscribe({
    userVisibleOnly: true,
    applicationServerKey: applicationServerKey as BufferSource,
  })

  return subscription
}

function deviceName(): string {
  const ua = navigator.userAgent
  const platform = navigator.platform || ''

  const os = /Android/i.test(ua)
    ? 'Android'
    : /iPhone|iPad|iPod/.test(ua) ||
        (/Mac/i.test(platform) && navigator.maxTouchPoints > 1)
      ? 'iOS'
      : /Windows/i.test(ua)
        ? 'Windows'
        : /Mac/i.test(platform)
          ? 'macOS'
          : /Linux/i.test(ua)
            ? 'Linux'
            : ''

  const browser = /Edg\//.test(ua)
    ? 'Edge'
    : /OPR\//.test(ua)
      ? 'Opera'
      : /Chrome\//.test(ua)
        ? 'Chrome'
        : /Firefox\//.test(ua)
          ? 'Firefox'
          : /Safari\//.test(ua)
            ? 'Safari'
            : ''

  const app = isStandalone() ? 'FastBip' : browser

  return [app, os].filter(Boolean).join(' · ') || 'Browser'
}

function currentEndpoint(subscription: PushSubscription) {
  const json = subscription.toJSON()

  return {
    endpoint: subscription.endpoint,
    keys: {
      p256dh: json.keys?.p256dh ?? '',
      auth: json.keys?.auth ?? '',
    },
    // The server writes alert title and body in the language of each device.
    language: storedLanguage(),
    // Staff see this name next to the device's delivery state.
    deviceName: deviceName(),
  }
}

/**
 * Which customer page the device subscribed from: the per-order link
 * (/order/<token>) or the permanent store QR page (/order/store/<storeId>),
 * where the customer typed the order number and got its order key.
 */
export type OrderPushRef =
  | { token: string }
  | { storeId: string; orderNumber: string; orderKey: string }

function orderPushStorageKey(ref: OrderPushRef): string {
  return 'token' in ref
    ? ORDER_PUSH_PREFIX + ref.token
    : `${ORDER_PUSH_PREFIX}store.${ref.storeId}.${ref.orderNumber}`
}

function orderPushSubscribeUrl(ref: OrderPushRef): string {
  return 'token' in ref
    ? `/api/public/orders/${encodeURIComponent(ref.token)}/subscribe`
    : `/api/public/stores/${encodeURIComponent(ref.storeId)}/orders/${encodeURIComponent(
        ref.orderNumber,
      )}/subscribe?key=${encodeURIComponent(ref.orderKey)}`
}

function rememberOrderPush(ref: OrderPushRef, on: boolean): void {
  try {
    if (on) window.localStorage.setItem(orderPushStorageKey(ref), '1')
    else window.localStorage.removeItem(orderPushStorageKey(ref))
  } catch {
    // Storage can be unavailable (private mode); the device still subscribes.
  }

  // The order page card and the bottom alert bar both control this setting.
  // Tell them at once so neither keeps showing the old state (or asks again).
  window.dispatchEvent(new Event(ORDER_PUSH_CHANGED_EVENT))
}

export const pushService = {
  isSupported: supportsPush,

  /** True on iPhone and iPad (including iPadOS in desktop mode). */
  isIos,

  /** iPhone/iPad opened as a browser tab: push needs the Home Screen app. */
  needsHomeScreenInstall(): boolean {
    return isIos() && !isStandalone()
  },

  /** Which browser this iPhone/iPad tab is using, to give the right steps. */
  iosBrowser(): { key: IosBrowser; label: string } {
    const key = iosBrowserName()
    return { key, label: IOS_BROWSER_LABEL[key] }
  },

  /** iPhone/iPad tab on iOS 16.4+: offer the Home Screen guide from the menu. */
  shouldOfferInstall(): boolean {
    if (!isIos() || isStandalone()) return false
    const version = iosVersion()
    return version == null || version >= 16.4
  },

  /** iOS system version as a number (16.4), or null when it is unknown. */
  iosSystemVersion(): number | null {
    return iosVersion()
  },

  async getState(): Promise<PushState> {
    const supported = supportsPush()

    if (supported) warmUp()

    let subscribed = false
    if (supported) {
      try {
        const registration = await navigator.serviceWorker.getRegistration()
        subscribed = Boolean(await registration?.pushManager.getSubscription())
      } catch {
        subscribed = false
      }
    }

    let serverEnabled: boolean
    try {
      const key = await getPushKey()
      serverEnabled = key.enabled
    } catch {
      serverEnabled = false
    }

    return {
      supported,
      standalone: isStandalone(),
      ios: isIos(),
      iosVersion: iosVersion(),
      permission: supported ? Notification.permission : 'unsupported',
      subscribed,
      serverEnabled,
    }
  },

  /**
   * Updates the saved alert language of this browser's subscription. Called
   * when the interface language changes, so a subscribed device switches
   * without having to enable notifications again.
   */
  async syncLanguage(language: string): Promise<void> {
    if (!('serviceWorker' in navigator)) return

    try {
      const registration = await navigator.serviceWorker.getRegistration()
      const subscription = await registration?.pushManager.getSubscription()
      if (!subscription) return

      await apiRequest('/api/push/language', {
        method: 'PUT',
        auth: false,
        body: { endpoint: subscription.endpoint, language },
      })
    } catch {
      // Best effort: the next subscribe sends the language again.
    }
  },

  async enable(): Promise<void> {
    const subscription = await ensureSubscription()

    await apiRequest('/api/push/subscribe', {
      method: 'POST',
      body: currentEndpoint(subscription),
    })
  },

  async disable(): Promise<void> {
    const registration = await navigator.serviceWorker.getRegistration()
    const subscription = await registration?.pushManager.getSubscription()

    if (!subscription) return

    await apiRequest('/api/push/subscribe', {
      method: 'DELETE',
      body: { endpoint: subscription.endpoint },
    })

    await subscription.unsubscribe()
  },

  /** Server-side delivery health for this account's devices. */
  async status(): Promise<PushStatus> {
    return apiRequest<PushStatus>('/api/push/status')
  },

  /** Sends a notification to every device subscribed for the signed-in user. */
  async sendTest(): Promise<number> {
    const result = await apiRequest<{ sent: number }>('/api/push/test', {
      method: 'POST',
    })

    return result.sent
  },

  /** True when this device opted in for this order's updates. */
  hasOrderPush(ref: OrderPushRef): boolean {
    try {
      return window.localStorage.getItem(orderPushStorageKey(ref)) === '1'
    } catch {
      return false
    }
  },

  /** No account: the order token or order key authorizes this device for that order. */
  async enableForOrder(ref: OrderPushRef): Promise<void> {
    const subscription = await ensureSubscription()

    await apiRequest(orderPushSubscribeUrl(ref), {
      method: 'POST',
      auth: false,
      body: currentEndpoint(subscription),
    })

    rememberOrderPush(ref, true)
  },

  async disableForOrder(ref: OrderPushRef): Promise<void> {
    const registration = await navigator.serviceWorker.getRegistration()
    const subscription = await registration?.pushManager.getSubscription()

    if (subscription) {
      await apiRequest(orderPushSubscribeUrl(ref), {
        method: 'DELETE',
        auth: false,
        body: { endpoint: subscription.endpoint },
      })

      await subscription.unsubscribe()
    }

    rememberOrderPush(ref, false)
  },
}
