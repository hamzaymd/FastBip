import { useRole } from '../../hooks/useRole'
import { useI18n } from '../../i18n/I18nProvider'
import { Icon } from './icons'
import { LanguageSwitcher } from './LanguageSwitcher'
import { ThemeToggle } from './ThemeToggle'

interface TopbarProps {
  title: string
  onOpenMenu: () => void
}

/** Sticky workspace header: menu (mobile), current page, language, role, theme. */
export function Topbar({ title, onOpenMenu }: TopbarProps) {
  const { label } = useRole()
  const { t } = useI18n()

  return (
    <header className="sticky top-0 z-30 flex h-14 items-center gap-2 border-b border-base-300 bg-base-100/85 px-3 backdrop-blur sm:px-6 lg:px-8">
      <button
        type="button"
        className="btn btn-ghost btn-sm btn-square lg:hidden"
        onClick={onOpenMenu}
        aria-label={t('Open navigation')}
      >
        <Icon name="menu" className="h-5 w-5" />
      </button>

      <div className="min-w-0 flex-1">
        <p className="truncate text-sm font-semibold">{t(title)}</p>
      </div>

      <span className="badge badge-outline badge-sm hidden sm:inline-flex">{t(label)}</span>
      <LanguageSwitcher variant="minimal" />
      <ThemeToggle />
    </header>
  )
}
