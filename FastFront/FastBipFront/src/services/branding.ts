import type { TenantBranding } from '../types/tenant'

/**
 * Current workspace branding for the page. A tenant logo replaces the FastBip
 * icon on the Home Screen (manifest + apple-touch-icon), in the browser tab, in
 * the sidebar and on the ringing alert banner.
 */
let current: TenantBranding | null = null
let appliedKey = ''

const listeners = new Set<() => void>()

export function getBranding(): TenantBranding | null {
  return current
}

export function subscribeBranding(listener: () => void): () => void {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}

function notify() {
  for (const listener of listeners) listener()
}

function setLink(rel: string, href: string, type?: string) {
  let link = document.head.querySelector<HTMLLinkElement>(`link[rel="${rel}"]`)

  if (!link) {
    link = document.createElement('link')
    link.rel = rel
    document.head.appendChild(link)
  }

  link.href = href

  if (type) {
    link.type = type
  } else {
    link.removeAttribute('type')
  }
}

/**
 * Applies a tenant logo to the page head, or resets to the FastBip icons when
 * `branding` is null or has no logo. `startPath` is the page the installed
 * Home Screen app must open (customer order pages use their own path).
 */
export function applyBranding(branding: TenantBranding | null, startPath?: string) {
  const logoUrl = branding?.logoUrl || null
  const key = logoUrl ? `${branding?.tenantId}|${logoUrl}|${startPath ?? ''}` : ''

  current = logoUrl && branding ? branding : null

  if (key !== appliedKey) {
    appliedKey = key

    if (current && logoUrl) {
      setLink('apple-touch-icon', logoUrl, 'image/png')
      setLink('icon', logoUrl, 'image/png')

      const manifestPath = `/api/public/tenants/${encodeURIComponent(current.tenantId)}/manifest.webmanifest`
      const manifestHref = startPath
        ? `${manifestPath}?start=${encodeURIComponent(startPath)}`
        : manifestPath

      setLink('manifest', manifestHref)
    } else {
      setLink('apple-touch-icon', '/icons/apple-touch-icon.png', 'image/png')
      setLink('icon', '/favicon.svg', 'image/svg+xml')

      // Customer order pages have no staff manifest: remove the tenant manifest
      // that was added while the order was open. Staff pages get the default back.
      const manifest = document.head.querySelector<HTMLLinkElement>('link[rel="manifest"]')

      if (/^\/order\//.test(window.location.pathname)) {
        manifest?.remove()
      } else {
        setLink('manifest', '/manifest.webmanifest')
      }
    }
  }

  notify()
}
