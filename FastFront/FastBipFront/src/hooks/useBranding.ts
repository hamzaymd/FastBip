import { useSyncExternalStore } from 'react'
import { getBranding, subscribeBranding } from '../services/branding'

/** Current workspace logo/name for the page, or null for the FastBip default. */
export function useBranding() {
  return useSyncExternalStore(subscribeBranding, getBranding, getBranding)
}
