import { useCallback, useEffect, useState } from 'react'

export type ThemeName = 'fastbip' | 'fastbip-dark'

const STORAGE_KEY = 'fastbip-theme'

function readInitialTheme(): ThemeName {
  try {
    const stored = window.localStorage.getItem(STORAGE_KEY)
    if (stored === 'fastbip' || stored === 'fastbip-dark') return stored
  } catch {
    // Storage can be unavailable; fall back to the system preference.
  }

  return window.matchMedia('(prefers-color-scheme: dark)').matches
    ? 'fastbip-dark'
    : 'fastbip'
}

export function useTheme() {
  const [theme, setTheme] = useState<ThemeName>(readInitialTheme)

  useEffect(() => {
    document.documentElement.dataset.theme = theme
    try {
      window.localStorage.setItem(STORAGE_KEY, theme)
    } catch {
      // The theme still applies for this session when storage is blocked.
    }
  }, [theme])

  const toggle = useCallback(
    () => setTheme((current) => (current === 'fastbip' ? 'fastbip-dark' : 'fastbip')),
    [],
  )

  return { theme, toggle, isDark: theme === 'fastbip-dark' }
}
