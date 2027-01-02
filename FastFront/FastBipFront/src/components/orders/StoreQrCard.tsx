import { useEffect, useState } from 'react'
import { OrderQrCode } from './OrderQrCode'
import { tenantService } from '../../services/tenantService'
import { useI18n } from '../../i18n/i18nContext'

interface StoreQrCardProps {
  storeId: string
  storeName: string
}

function storeOrderUrl(baseUrl: string, storeId: string): string {
  return `${baseUrl}/order/store/${storeId}`
}

function customerScreenUrl(baseUrl: string, storeId: string): string {
  return `${baseUrl}/screen/${storeId}`
}

/**
 * The permanent QR code for a store. Staff print this and put it on the
 * counter or tables. A customer scans it once and then types the order number
 * on the screen, so staff never have to turn the screen around.
 *
 * It also gives staff the public customer screen link and QR, to show the
 * live order list on a TV or tablet above the counter. Both sit in a closed
 * dropdown so the orders page stays short until staff need them.
 */
export function StoreQrCard({ storeId, storeName }: StoreQrCardProps) {
  const { t } = useI18n()
  const [copied, setCopied] = useState(false)
  const [open, setOpen] = useState(false)
  // Printed QR codes must always use the configured production domain, even
  // when staff opened the app from an old bookmark or the old domain.
  const [baseUrl, setBaseUrl] = useState(() => window.location.origin)

  useEffect(() => {
    let active = true

    tenantService
      .publicConfig()
      .then((config) => {
        if (active && config.baseUrl) setBaseUrl(config.baseUrl.replace(/\/$/, ''))
      })
      .catch(() => undefined)

    return () => {
      active = false
    }
  }, [])

  const url = storeOrderUrl(baseUrl, storeId)
  const screenUrl = customerScreenUrl(baseUrl, storeId)

  async function handleCopy() {
    try {
      await navigator.clipboard.writeText(screenUrl)
      setCopied(true)
      window.setTimeout(() => setCopied(false), 2000)
    } catch {
      // Clipboard access can be denied; the URL stays selectable in the field.
    }
  }

  return (
    <div className="app-print-area card bg-base-100 shadow-sm">
      <div className="card-body gap-3">
        <button
          type="button"
          className="flex w-full items-center justify-between gap-3 text-start print:hidden"
          onClick={() => setOpen((value) => !value)}
          aria-expanded={open}
          aria-controls="store-qr-panel"
        >
          <span className="min-w-0">
            <span className="block text-base font-semibold">
              {t('Counter / table QR')} · {t('Customer screen')}
            </span>
            <span className="block truncate text-xs text-base-content/60">{storeName}</span>
          </span>
          <span
            aria-hidden="true"
            className={`shrink-0 text-base-content/60 transition-transform ${open ? 'rotate-180' : ''}`}
          >
            ▾
          </span>
        </button>

        {open && (
          <div id="store-qr-panel" className="flex flex-col items-center gap-3">
            <div className="flex w-full flex-wrap items-center justify-between gap-2 print:hidden">
              <div>
                <h2 className="card-title text-base">{t('Counter / table QR')}</h2>
                <p className="text-xs text-base-content/60">{storeName}</p>
              </div>
              <button type="button" className="btn btn-sm btn-outline" onClick={() => window.print()}>
                {t('Print')}
              </button>
            </div>

            <p className="hidden text-center print:block">
              <span className="block text-2xl font-semibold">{storeName}</span>
              <span className="block text-sm">{t('Scan, then type your order number.')}</span>
            </p>

            <OrderQrCode
              value={url}
              size={208}
              caption={t('Scan, then type your order number to see where it is.')}
            />

            <p className="text-center text-xs text-base-content/60 print:hidden">
              {t('Put this QR on the counter or tables. One code works for every order.')}
            </p>

            <div className="divider print:hidden" />

            <div className="w-full print:hidden">
              <h2 className="card-title text-base">{t('Customer screen')}</h2>
              <p className="mt-1 text-xs text-base-content/60">
                {t(
                  'Show this screen on a TV or tablet above the counter. Customers see ready orders without tapping.',
                )}
              </p>
            </div>

            <div className="print:hidden">
              <OrderQrCode
                value={screenUrl}
                size={208}
                caption={t('Scan to open the customer screen.')}
              />
            </div>

            <div className="flex w-full gap-2 print:hidden">
              <input
                className="input input-sm w-full"
                readOnly
                value={screenUrl}
                aria-label={t('Customer screen')}
              />
              <button type="button" className="btn btn-sm" onClick={handleCopy}>
                {copied ? t('Copied') : t('Copy')}
              </button>
            </div>

            <a
              href={screenUrl}
              target="_blank"
              rel="noreferrer"
              className="link link-primary text-sm print:hidden"
            >
              {t('Open the customer screen')}
            </a>
          </div>
        )}
      </div>
    </div>
  )
}
