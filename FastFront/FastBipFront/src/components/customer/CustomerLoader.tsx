import { getErrorMessage } from '../../services/apiClient'

interface Props {
  error: string | null
  onRetry: () => void
}

/**
 * Error panel shared by the customer pages. A transient failure (for example
 * a missing deployment or a slow first load) offers a retry instead of a dead
 * end.
 */
export function CustomerLoader({ error, onRetry }: Props) {
  if (!error) return null

  return (
    <div className="alert alert-warning text-sm" role="alert">
      <span>{getErrorMessage(error)}</span>
      <button type="button" className="btn btn-sm" onClick={onRetry}>
        Try again
      </button>
    </div>
  )
}
