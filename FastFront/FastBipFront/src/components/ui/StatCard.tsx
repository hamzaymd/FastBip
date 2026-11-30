interface StatCardProps {
  label: string
  value: string
  hint?: string
}

export function StatCard({ label, value, hint }: StatCardProps) {
  return (
    <div className="card bg-base-100 shadow-sm">
      <div className="card-body gap-1">
        <span className="text-xs font-medium uppercase tracking-wide text-base-content/60">
          {label}
        </span>
        <span className="text-xl font-semibold">{value}</span>
        {hint && <span className="text-xs text-base-content/60">{hint}</span>}
      </div>
    </div>
  )
}
