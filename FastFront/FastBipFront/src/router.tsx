import { createRootRoute, createRoute, createRouter, Outlet, redirect } from '@tanstack/react-router'
import { DEMO_MODE } from './config/demo'
import { Alert } from './components/ui/Alert'
import { AppShell } from './components/layout/AppShell'
import { RequireAuth } from './components/auth/RequireAuth'
import { RequireRole } from './components/auth/RequireRole'
import { DashboardPage } from './pages/DashboardPage'
import { LoginPage } from './pages/LoginPage'
import { NotFoundPage } from './pages/NotFoundPage'
import { OrdersPage } from './pages/OrdersPage'
import { ProfilePage } from './pages/ProfilePage'
import { PublicOrderPage } from './pages/PublicOrderPage'
import { RegisterPage } from './pages/RegisterPage'
import { StoresPage } from './pages/StoresPage'
import { TenantPage } from './pages/TenantPage'
import { AdminTenantsPage } from './pages/admin/AdminTenantsPage'
import { AdminUsersPage } from './pages/admin/AdminUsersPage'

function RootLayout() {
  return <Outlet />
}

function AdminOnlyLayout() {
  return <RequireRole roles="Admin" title="This page is restricted to administrators." />
}

function BusinessOnlyLayout() {
  return (
    <RequireRole
      roles={['Client', 'Admin']}
      title="Stores and business settings are managed by the owner (or an administrator)."
    />
  )
}

const rootRoute = createRootRoute({
  component: RootLayout,
  notFoundComponent: NotFoundPage,
  errorComponent: ({ error }) => (
    <div className="mx-auto max-w-xl p-8">
      <Alert
        messages={[error instanceof Error ? error.message : 'An unexpected error occurred.']}
      />
    </div>
  ),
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
  component: StoresPage,
})

const tenantRoute = createRoute({
  getParentRoute: () => businessRoute,
  path: '/tenant',
  // The demo hides organisation/billing screens; a direct link lands on the
  // dashboard instead of a page that makes no sense there.
  beforeLoad: () => {
    if (DEMO_MODE) throw redirect({ to: '/' })
  },
  component: TenantPage,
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
