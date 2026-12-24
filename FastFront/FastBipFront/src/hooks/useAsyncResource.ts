import { useCallback, useEffect, useState } from 'react'
import { getErrorMessage } from '../services/apiClient'

interface AsyncResourceState<T> {
  data: T | null
  error: string | null
  /** True only while there is nothing to show yet, so refreshes never flash. */
  loading: boolean
  refreshing: boolean
}

export interface AsyncResource<T> extends AsyncResourceState<T> {
  reload: () => void
}

/**
 * Loads data once (and on `key`/reload changes).
 *
 * `loader` must be stable — pass a service function (e.g. `storeService.list`)
 * or wrap it in useCallback, otherwise the effect re-runs on every render.
 */
export function useAsyncResource<T>(
  loader: () => Promise<T>,
  key?: string,
): AsyncResource<T> {
  const [state, setState] = useState<AsyncResourceState<T>>({
    data: null,
    error: null,
    loading: true,
    refreshing: false,
  })
  const [version, setVersion] = useState(0)

  const reload = useCallback(() => setVersion((current) => current + 1), [])

  useEffect(() => {
    let active = true
    // A poll keeps the current content on screen: only the first load, when
    // there is still nothing to show, reports `loading`.
    setState((previous) => ({
      data: previous.data,
      error: null,
      loading: previous.data === null,
      refreshing: previous.data !== null,
    }))

    loader()
      .then((data) => {
        if (active) setState({ data, error: null, loading: false, refreshing: false })
      })
      .catch((error: unknown) => {
        if (!active) return

        setState((previous) => ({
          data: previous.data,
          error: getErrorMessage(error),
          loading: false,
          refreshing: false,
        }))
      })

    return () => {
      active = false
    }
  }, [loader, key, version])

  return { ...state, reload }
}
