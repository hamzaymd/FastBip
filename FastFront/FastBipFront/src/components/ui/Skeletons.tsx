/** Placeholder blocks shown while a page's data is still on its way. */
export function Skeleton({ className = '' }: { className?: string }) {
  return <div aria-hidden="true" className={`skeleton ${className}`} />
}

/** Headline metric tiles, matching the dashboard KPI row. */
export function StatGridSkeleton({ count = 6 }: { count?: number }) {
  return (
    <div
      className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-6"
      role="status"
      aria-label="Loading"
    >
      {Array.from({ length: count }, (_, index) => (
        <div key={index} className="card bg-base-100 shadow-sm">
          <div className="card-body gap-3 p-4">
            <Skeleton className="h-3 w-2/3" />
            <Skeleton className="h-7 w-1/2" />
            <Skeleton className="h-3 w-4/5" />
          </div>
        </div>
      ))}
    </div>
  )
}

/** A single placeholder card, for panels whose shape replaces a spinner. */
export function CardSkeleton({
  lines = 3,
  className = '',
}: {
  lines?: number
  className?: string
}) {
  return (
    <div className={`card bg-base-100 shadow-sm ${className}`} aria-hidden="true">
      <div className="card-body gap-3">
        <Skeleton className="h-5 w-1/2" />
        {Array.from({ length: lines }, (_, index) => (
          <Skeleton key={index} className="h-3 w-full" />
        ))}
      </div>
    </div>
  )
}

/** Card grid placeholder: stores, tenants and other tile lists. */
export function CardGridSkeleton({
  count = 3,
  lines = 3,
  className = 'sm:grid-cols-2 xl:grid-cols-3',
}: {
  count?: number
  lines?: number
  className?: string
}) {
  return (
    <div
      className={`grid gap-4 ${className}`}
      role="status"
      aria-label="Loading"
    >
      {Array.from({ length: count }, (_, index) => (
        <CardSkeleton key={index} lines={lines} />
      ))}
    </div>
  )
}

/** Table placeholder with a header row and skeleton body rows. */
export function TableSkeleton({
  rows = 6,
  columns = 5,
}: {
  rows?: number
  columns?: number
}) {
  return (
    <div
      className="overflow-hidden rounded-box border border-base-300 bg-base-100"
      role="status"
      aria-label="Loading"
    >
      <div className="flex gap-4 border-b border-base-300 bg-base-200/60 px-4 py-3">
        {Array.from({ length: columns }, (_, index) => (
          <Skeleton key={index} className="h-3 flex-1" />
        ))}
      </div>
      <div className="flex flex-col gap-3 px-4 py-4">
        {Array.from({ length: rows }, (_, row) => (
          <div key={row} className="flex gap-4">
            {Array.from({ length: columns }, (_, column) => (
              <Skeleton key={column} className="h-4 flex-1" />
            ))}
          </div>
        ))}
      </div>
    </div>
  )
}

/** A short stack of lines, for text-only cards and modals. */
export function TextSkeleton({ lines = 3 }: { lines?: number }) {
  return (
    <div className="flex flex-col gap-2" role="status" aria-label="Loading">
      {Array.from({ length: lines }, (_, index) => (
        <Skeleton
          key={index}
          className={`h-3 ${index === lines - 1 ? 'w-2/3' : 'w-full'}`}
        />
      ))}
    </div>
  )
}
