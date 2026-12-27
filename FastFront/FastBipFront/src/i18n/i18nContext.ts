import { createContext, useContext } from 'react'
import type { Language } from './messages'

export interface I18nValue {
  language: Language
  dir: 'ltr' | 'rtl'
  setLanguage: (language: Language) => void
  /** Translate English source text; unknown text is returned unchanged. */
  t: (key: string, vars?: Record<string, string | number>) => string
}

export const I18nContext = createContext<I18nValue | null>(null)

export function useI18n(): I18nValue {
  const value = useContext(I18nContext)
  if (!value) throw new Error('useI18n must be used inside I18nProvider')
  return value
}
