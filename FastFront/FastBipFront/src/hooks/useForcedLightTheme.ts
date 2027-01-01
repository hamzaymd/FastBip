import { useEffect } from 'react'

/**
 * Customer order pages never use dark mode: force the light theme while the
 * page is mounted, then put back whatever theme was active before.
 */
export function useForcedLightTheme() {
  useEffect(() => {
    const root = document.documentElement
    const previous = root.dataset.theme

    root.dataset.theme = 'fastbip-light'

    return () => {
      if (previous) root.dataset.theme = previous
      else delete root.dataset.theme
    }
  }, [])
}
