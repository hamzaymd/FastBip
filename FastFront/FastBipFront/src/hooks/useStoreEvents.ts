import { useEffect, useRef } from 'react'
import { ApiError, refreshSession } from '../services/apiClient'
import { orderService } from '../services/orderService'

const RECONNECT_MS = 3000

/**
 * Keeps a Server-Sent Events stream open for one store while the page is
 * mounted. `onChange` runs for every order change at that store. The stream
 * reconnects after a network drop; the pages also poll every 5 s, so a missed
 * event only means a short delay.
 */
export function useStoreEvents(storeId: string, onChange: () => void) {
  const handler = useRef(onChange)

  useEffect(() => {
    handler.current = onChange
  }, [onChange])

  useEffect(() => {
    if (!storeId) return

    const controller = new AbortController()
    let stopped = false
    let retryTimer: number | undefined

    const wait = () =>
      new Promise<void>((resolve) => {
        retryTimer = window.setTimeout(resolve, RECONNECT_MS)
      })

    async function connect() {
      while (!stopped) {
        try {
          await orderService.subscribeStoreEvents(
            storeId,
            () => handler.current(),
            controller.signal,
          )
        } catch (error) {
          if (controller.signal.aborted) return

          if (error instanceof ApiError && error.status === 401) {
            await refreshSession()
          }
        }

        if (stopped) return
        await wait()
      }
    }

    void connect()

    return () => {
      stopped = true
      controller.abort()
      if (retryTimer !== undefined) window.clearTimeout(retryTimer)
    }
  }, [storeId])
}
