using FastBip.DTOs.Dashboard;

namespace FastBip.Services.Interfaces;

public interface IDashboardService
{
    /// <summary>
    /// KPIs for the caller's scope: the whole workspace for an owner, only the
    /// stores they are assigned to for staff. Never wider than the order list
    /// those roles can already read.
    /// </summary>
    Task<DashboardSummaryDTO> GetSummaryAsync(string userId, bool isAdmin);
}
