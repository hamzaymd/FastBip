import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { RouterProvider } from '@tanstack/react-router'
import './index.css'
import { AuthProvider } from './hooks/AuthProvider'
import { I18nProvider } from './i18n/I18nProvider'
import { InAppAlert } from './components/notifications/InAppAlert'
import { router } from './router'

// Customer order pages must have NO manifest. iOS derives the Home Screen app's
// launch URL from the manifest start_url ("/" = the staff login), but falls back
// to the current page URL when there is none. Injecting the staff manifest only
// on other routes keeps the tracking app opening on its own order.
if (!/^\/order\/[^/]+/.test(window.location.pathname)) {
  const manifest = document.createElement('link')
  manifest.rel = 'manifest'
  manifest.href = '/manifest.webmanifest'
  document.head.appendChild(manifest)
}

// The service worker serves the app shell offline and receives push messages.
// Registering needs HTTPS or localhost, so a plain HTTP LAN address is ignored.
if ('serviceWorker' in navigator) {
  window.addEventListener('load', () => {
    navigator.serviceWorker.register('/sw.js').catch(() => {
      // Registration is optional: the app works without offline or push support.
    })
  })
}

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <I18nProvider>
      <AuthProvider>
        <RouterProvider router={router} />
        <InAppAlert />
      </AuthProvider>
    </I18nProvider>
  </StrictMode>,
)
