import { useCallback } from 'react'
import { useAuth } from '../hooks/useAuth'
import { useAsyncResource } from '../hooks/useAsyncResource'
import { useI18n } from '../i18n/I18nProvider'
import { localizeServerText } from '../i18n/messages'
import { userService } from '../services/userService'
import { Alert } from '../components/ui/Alert'
import { ChangePasswordForm } from '../components/profile/ChangePasswordForm'
import { PageHeader } from '../components/ui/PageHeader'
import { ProfileForm } from '../components/profile/ProfileForm'
import { PushNotificationsCard } from '../components/notifications/PushNotificationsCard'

export function ProfilePage() {
  const { user } = useAuth()
  const { t } = useI18n()

  // GET /api/User/{id} is admin-only, so only administrators see their stored names.
  const loadProfile = useCallback(async () => {
    if (!user?.isAdmin) return null
    return userService.getById(user.id)
  }, [user])

  const profileResource = useAsyncResource(loadProfile)
  const profile = profileResource.data

  return (
    <div className="flex flex-col gap-6">
      <PageHeader title={t('Profile')} description={t('Your account details and password.')} />

      <Alert messages={profileResource.error ? [profileResource.error] : null} />

      <div className="card bg-base-100 shadow-sm">
        <div className="card-body gap-4">
          <h2 className="card-title text-base">{t('Account')}</h2>

          <dl className="grid gap-3 text-sm sm:grid-cols-3">
            <div>
              <dt className="text-xs uppercase tracking-wide text-base-content/60">
                {t('Username')}
              </dt>
              <dd className="font-medium">{user?.username || '—'}</dd>
            </div>
            <div>
              <dt className="text-xs uppercase tracking-wide text-base-content/60">
                {t('Email')}
              </dt>
              <dd className="font-medium">{profile?.email ?? user?.email ?? '—'}</dd>
            </div>
            <div>
              <dt className="text-xs uppercase tracking-wide text-base-content/60">
                {t('Role')}
              </dt>
              <dd className="font-medium">{user?.roles.join(', ') || 'Client'}</dd>
            </div>
          </dl>

          {!user?.isAdmin && (
            <Alert
              variant="info"
              messages={[
                t(
                  'The API only exposes stored profile details to administrators, so your saved first and last name are not shown here. Enter them to update your profile.',
                ),
              ]}
            />
          )}

          <ProfileForm
            key={profile?.id ?? 'session'}
            initialFirstName={profile?.firstName ?? ''}
            initialLastName={profile?.lastName ?? ''}
            initialEmail={profile?.email ?? user?.email ?? ''}
            onSubmit={async (payload) => {
              await userService.updateProfile(payload)
              profileResource.reload()
            }}
          />
        </div>
      </div>

      <PushNotificationsCard />

      <div className="card bg-base-100 shadow-sm">
        <div className="card-body gap-4">
          <h2 className="card-title text-base">{t('Change password')}</h2>
          <ChangePasswordForm
            onSubmit={async (payload) =>
              localizeServerText((await userService.changePassword(payload)).message)
            }
          />
        </div>
      </div>
    </div>
  )
}
