import QRCode from 'react-qr-code'

interface OrderQrCodeProps {
  value: string
  size?: number
  caption?: string
}

/**
 * Renders a scannable QR for the customer tracking URL.
 *
 * The QR is always drawn dark-on-white inside its own box: daisyUI's dark theme
 * would otherwise put light modules on a dark surface, which phones cannot read.
 */
export function OrderQrCode({
  value,
  size = 208,
  caption = 'Customer scans this to follow the order',
}: OrderQrCodeProps) {
  return (
    <div className="flex flex-col items-center gap-2">
      <div
        className="max-w-full rounded-box bg-white p-3 shadow-md ring-1 ring-base-300"
        role="img"
        aria-label="QR code that opens the customer order tracking page"
      >
        <QRCode value={value} size={size} level="M" bgColor="#ffffff" fgColor="#111827" />
      </div>
      <span className="max-w-44 text-center text-xs text-base-content/60">{caption}</span>
    </div>
  )
}
