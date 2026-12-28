import { OrderQrCode } from './OrderQrCode'

interface StoreQrCardProps {
  storeId: string
  storeName: string
}

function storeOrderUrl(storeId: string): string {
  return `${window.location.origin}/order/store/${storeId}`
}

/**
 * The permanent QR code for a store. Staff print this and put it on the
 * counter or tables. A customer scans it once and then types the order number
 * on the screen, so staff never have to turn the screen around.
 */
export function StoreQrCard({ storeId, storeName }: StoreQrCardProps) {
  const url = storeOrderUrl(storeId)

  return (
    <div className="app-print-area card bg-base-100 shadow-sm">
      <div className="card-body items-center gap-3">
        <div className="flex w-full flex-wrap items-center justify-between gap-2 print:hidden">
          <div>
            <h2 className="card-title text-base">Counter / table QR</h2>
            <p className="text-xs text-base-content/60">{storeName}</p>
          </div>
          <button type="button" className="btn btn-sm btn-outline" onClick={() => window.print()}>
            Print
          </button>
        </div>

        <p className="hidden text-center print:block">
          <span className="block text-2xl font-semibold">{storeName}</span>
          <span className="block text-sm">Scan, then type your order number.</span>
        </p>

        <OrderQrCode
          value={url}
          size={208}
          caption="Scan, then type your order number to see where it is."
        />

        <p className="text-center text-xs text-base-content/60 print:hidden">
          Put this QR on the counter or tables. One code works for every order.
        </p>
      </div>
    </div>
  )
}
