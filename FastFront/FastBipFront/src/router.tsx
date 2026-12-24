import { createRootRoute, createRoute, createRouter, Outlet, redirect } from '@tanstack/react-router'
import { Alert } from './components/ui/Alert'
import { AppShell } from './components/layout/AppShell'
import { RequireAuth } from './components/auth/RequireAuth'
import { RequireRole } from './components/auth/RequireRole'
import { DashboardPage } from './pages/DashboardPage'
import { ForgotPasswordPage } from './pages/ForgotPasswordPage'
import { LoginPage } from './pages/LoginPage'
import { NotFoundPage } from './pages/NotFoundPage'
import { OrdersPage } from './pages/OrdersPage'
import { ProfilePage } from './pages/ProfilePage'
import { PublicOrderPage } from './pages/PublicOrderPage'
import { RegisterPage } from './pages/RegisterPage'
import { ResetPasswordPage } from './pages/ResetPasswordPage'
import { BusinessPage } from './pages/BusinessPage'
import { AdminTenantsPage } from './pages/admin/AdminTenantsPage'
import { AdminUsersPage } from './pages/admin/AdminUsersPage'
import { useI18n } from './i18n/I18nProvider'
import { getErrorMessage } from './services/apiClient'

function RootLayout() {
  return <Outlet />
}

function RouteError({ error }: { error: unknown }) {
  const { t } = useI18n()

  return (
    <div className="mx-auto max-w-xl p-8">
      <Alert
        messages={[
          error instanceof Error ? getErrorMessage(error) : t('An unexpected error occurred.'),
        ]}
      />
    </div>
  )
}

function AdminOnlyLayout() {
  const { t } = useI18n()
  return <RequireRole roles="Admin" title={t('This page is restricted to administrators.')} />
}

function BusinessOnlyLayout() {
  const { t } = useI18n()
  return (
    <RequireRole
      roles={['Client', 'Admin']}
      title={t('Stores and business settings are managed by the owner (or an administrator).')}
    />
  )
}

const rootRoute = createRootRoute({
  component: RootLayout,
  notFoundComponent: NotFoundPage,
  errorComponent: ({ error }) => <RouteError error={error} />,
})

const loginRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: '/login',
  component: LoginPage,
})

const registerRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: '/register',
  component: RegisterPage,
})

/** Anonymous password recovery: ask for a link, then choose a new password. */
const forgotPasswordRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: '/forgot-password',
  component: ForgotPasswordPage,
})

const resetPasswordRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: '/reset-password',
  component: ResetPasswordPage,
})

/** Anonymous customer tracking page linked from the order QR/customer URL. */
const publicOrderRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: '/order/$token',
  component: PublicOrderPage,
})

/** Pathless layout that blocks anonymous visitors. */
const authenticatedRoute = createRoute({
  getParentRoute: () => rootRoute,
  id: '_authenticated',
  component: RequireAuth,
})

/** Pathless layout providing the navbar and page container. */
const appRoute = createRoute({
  getParentRoute: () => authenticatedRoute,
  id: '_app',
  component: AppShell,
})

const dashboardRoute = createRoute({
  getParentRoute: () => appRoute,
  path: '/',
  component: DashboardPage,
})

const ordersRoute = createRoute({
  getParentRoute: () => appRoute,
  path: '/orders',
  component: OrdersPage,
})

const profileRoute = createRoute({
  getParentRoute: () => appRoute,
  path: '/profile',
  component: ProfilePage,
})

/** Pathless layout for owner-only business management. */
const businessRoute = createRoute({
  getParentRoute: () => appRoute,
  id: '_business',
  component: BusinessOnlyLayout,
})

const storesRoute = createRoute({
  getParentRoute: () => businessRoute,
  path: '/stores',
  component: BusinessPage,
})

/** The business and stores screens were merged; old links still land there. */
const tenantRoute = createRoute({
  getParentRoute: () => businessRoute,
  path: '/tenant',
  beforeLoad: () => {
    throw redirect({ to: '/stores' })
  },
})

/** Pathless layout restricted to the Admin role. */
const adminRoute = createRoute({
  getParentRoute: () => appRoute,
  id: '_admin',
  component: AdminOnlyLayout,
})

const adminUsersRoute = createRoute({
  getParentRoute: () => adminRoute,
  path: '/admin/users',
  component: AdminUsersPage,
})

const adminTenantsRoute = createRoute({
  getParentRoute: () => adminRoute,
  path: '/admin/tenants',
  component: AdminTenantsPage,
})

const routeTree = rootRoute.addChildren([
  loginRoute,
  registerRoute,
  forgotPasswordRoute,
  resetPasswordRoute,
  publicOrderRoute,
  authenticatedRoute.addChildren([
    appRoute.addChildren([
      dashboardRoute,
      ordersRoute,
      profileRoute,
      businessRoute.addChildren([storesRoute, tenantRoute]),
      adminRoute.addChildren([adminUsersRoute, adminTenantsRoute]),
    ]),
  ]),
])

export const router = createRouter({ routeTree, defaultPreload: 'intent' })

declare module '@tanstack/react-router' {
  interface Register {
    router: typeof router
  }
}
