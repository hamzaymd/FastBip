import { Link } from '@tanstack/react-router'

export function NotFoundPage() {
  return (
    <div className="grid min-h-[60vh] place-items-center p-4">
      <div className="text-center">
        <p className="text-sm font-semibold uppercase tracking-wide text-base-content/60">404</p>
        <h1 className="mt-2 text-2xl font-semibold">Page not found</h1>
        <p className="mt-2 text-sm text-base-content/70">
          The page you are looking for does not exist.
        </p>
        <Link to="/" className="btn btn-primary btn-sm mt-4">
          Back to dashboard
        </Link>
      </div>
    </div>
  )
}
