import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react'
import type { ReactNode } from 'react'
import { translate, type Language } from './messages'
import { pushService } from '../services/pushService'

const STORAGE_KEY = 'fastbip-language'
const RTL_LANGUAGES: Language[] = ['ar']

export interface I18nValue {
  language: Language
  dir: 'ltr' | 'rtl'
  setLanguage: (language: Language) => void
  /** Translate English source text; unknown text is returned unchanged. */
  t: (key: string, vars?: Record<string, string | number>) => string
}

const I18nContext = createContext<I18nValue | null>(null)

function isLanguage(value: string | null): value is Language {
  return value === 'en' || value === 'fr' || value === 'ar'
}

function readInitialLanguage(): Language {
  try {
    const stored = window.localStorage.getItem(STORAGE_KEY)
    if (isLanguage(stored)) return stored
  } catch {
    // Storage can be blocked; fall back to the browser language.
  }

  for (const tag of navigator.languages ?? [navigator.language]) {
    const code = tag.slice(0, 2).toLowerCase()
    if (isLanguage(code)) return code
  }

  return 'en'
}

/**
 * Holds the interface language and keeps `<html lang dir>` in sync, so Arabic
 * lays the whole app out right to left without per-page rules.
 */
export function I18nProvider({ children }: { children: ReactNode }) {
  const [language, setLanguage] = useState<Language>(readInitialLanguage)
  const dir: 'ltr' | 'rtl' = RTL_LANGUAGES.includes(language) ? 'rtl' : 'ltr'

  useEffect(() => {
    const root = document.documentElement
    root.lang = language
    root.dir = dir

    try {
      window.localStorage.setItem(STORAGE_KEY, language)
    } catch {
      // The chosen language still applies for this session.
    }

    // Keep push alerts of this device in the chosen language.
    void pushService.syncLanguage(language)
  }, [language, dir])

  const t = useCallback(
    (key: string, vars?: Record<string, string | number>) => translate(language, key, vars),
    [language],
  )

  const value = useMemo<I18nValue>(
    () => ({ language, dir, setLanguage, t }),
    [language, dir, t],
  )

  return <I18nContext.Provider value={value}>{children}</I18nContext.Provider>
}

export function useI18n(): I18nValue {
  const value = useContext(I18nContext)
  if (!value) throw new Error('useI18n must be used inside I18nProvider')
  return value
}
