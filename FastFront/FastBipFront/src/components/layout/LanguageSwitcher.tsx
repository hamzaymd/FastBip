import { useI18n } from '../../i18n/I18nProvider'
import { LANGUAGES } from '../../i18n/messages'

interface LanguageSwitcherProps {
  /** `minimal` drops the visible label, e.g. in the topbar. */
  variant?: 'default' | 'minimal'
  className?: string
}

/** Pick the interface language; the choice is stored on the device. */
export function LanguageSwitcher({ variant = 'default', className = '' }: LanguageSwitcherProps) {
  const { language, setLanguage, t } = useI18n()

  return (
    <label className={`flex items-center gap-2 ${className}`}>
      {variant === 'default' && (
        <span className="text-xs font-medium text-base-content/60">{t('Language')}</span>
      )}
      <select
        className="select select-sm select-bordered"
        aria-label={t('Language')}
        value={language}
        onChange={(event) => setLanguage(event.target.value as typeof language)}
      >
        {LANGUAGES.map((item) => (
          <option key={item.code} value={item.code} lang={item.code}>
            {item.native}
          </option>
        ))}
      </select>
    </label>
  )
}
