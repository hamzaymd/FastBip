import { apiRequest } from './apiClient'
import type { DashboardSummary } from '../types/dashboard'

/** Maps FastBip.Controllers.DashboardController. */
export const dashboardService = {
  /**
   * GET /dashboard/summary — the API decides the scope from the caller's role:
   * the whole workspace for an owner, only assigned stores for staff.
   */
  summary(): Promise<DashboardSummary> {
    return apiRequest<DashboardSummary>('/api/dashboard/summary')
  },
}
