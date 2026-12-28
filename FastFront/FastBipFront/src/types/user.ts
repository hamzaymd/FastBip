/** Mirrors FastBip.DTOs.Users.UserResponseDTO. */
export interface UserResponse {
  id: string
  firstName: string
  lastName: string
  email: string | null
  tenantId: string | null
  /** Always empty today: UserService never populates it. */
  employeeIds: string[] | null
}

/** Mirrors FastBip.DTOs.Users.CreateUserDTO. */
export interface CreateUserRequest {
  firstName: string
  lastName: string
  email: string
  username: string
  password: string
  role: string
  tenantId?: string | null
}

/** Mirrors FastBip.DTOs.Users.UpdateProfileDTO. */
export interface UpdateProfileRequest {
  firstName: string
  lastName: string
  email?: string | null
}

/** Mirrors FastBip.DTOs.Users.ChangePasswordDTO. */
export interface ChangePasswordRequest {
  currentPassword: string
  newPassword: string
  confirmNewPassword: string
}

/** Mirrors FastBip.DTOs.Users.ChangeUserRoleDTO. */
export interface ChangeUserRoleRequest {
  role: string
}

/** GET /api/User/{id}/role response. */
export interface UserRoleResponse {
  userId: string
  role: string
}
