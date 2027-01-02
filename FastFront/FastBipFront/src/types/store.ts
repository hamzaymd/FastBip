/** Mirrors FastBip.DTOs.Store.StoreResponseDTO. */
export interface StoreResponse {
  id: string
  name: string
  tenantId: string
}

/** Mirrors FastBip.DTOs.Store.CreateStoreDTO. */
export interface CreateStoreRequest {
  name: string
}

/** Mirrors FastBip.DTOs.Store.EmployeeResponseDTO. */
export interface StoreEmployee {
  userId: string
  firstName: string
  lastName: string
  email: string | null
  /** Sign-in name; the API uses the employee's email address. */
  userName: string | null
  role: string
  /** First order number of this employee's block (21, 51, 81, ...). */
  orderRangeStart: number
  /** Last order number of this employee's block. */
  orderRangeEnd: number
  /**
   * Only set by the response that creates the account: the password the owner has to
   * hand over. The list endpoint never returns it.
   */
  temporaryPassword: string | null
}

/**
 * Mirrors FastBip.DTOs.Store.AddStoreEmployeeDTO.
 *
 * With `createAccount: true` the API creates a new Employee account in the owner's
 * workspace; without it, an already registered account is linked to the store.
 */
export interface AddStoreEmployeeRequest {
  email: string
  createAccount?: boolean
  firstName?: string
  lastName?: string
  /** Optional when creating: left out the API generates a strong password. */
  password?: string
}
