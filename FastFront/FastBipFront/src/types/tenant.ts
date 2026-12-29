/** Mirrors FastBip.DTOs.Tenant.TenantResponseDTO. */
export interface TenantResponse {
  id: string
  name: string
  userCount: number
  storeCount: number
  /** "Trial" | "Starter" | "Pro" — display value from the server. */
  plan?: string
  /** "Trialing" | "Active" | "PastDue" | "Suspended". */
  status?: string
  trialEndsAt?: string | null
  /** Server-enforced limits; the UI only renders them. */
  storeLimit?: number
  employeeLimit?: number
}

/** Mirrors FastBip.DTOs.Tenant.CreateTenantDTO (admin). */
export interface CreateTenantRequest {
  name: string
}

/** Mirrors FastBip.DTOs.Tenant.AddTenantDTO (self-service). */
export interface AddTenantRequest {
  name: string
}

/** Mirrors FastBip.DTOs.Tenant.UpdateTenantDTO (admin). */
export interface UpdateTenantRequest {
  name: string
  /** Optional new plan: "Trial" | "Starter" | "Pro". */
  plan?: string
}
