import type {
  AdminAuditEntry,
  AdminUser,
  AssignableUser,
  AuthResponse,
  Credentials,
  DashboardSummary,
  NotificationInbox,
  NotificationSummary,
  PagedTasks,
  ProblemDetails,
  Registration,
  Role,
  Task,
  TaskCategory,
  TaskInput,
  TaskListQuery,
  UserProfile,
} from './types'

export const API_BASE_URL = import.meta.env.VITE_API_BASE_URL ?? 'http://localhost:5003'

let accessToken: string | null = null
let refreshInFlight: Promise<AuthResponse | null> | null = null

export class ApiError extends Error {
  readonly status: number
  readonly code: string | null
  readonly fieldErrors: Record<string, string[]> | null

  constructor(status: number, problem: ProblemDetails | null) {
    super(problem?.title ?? fallbackMessage(status))
    this.name = 'ApiError'
    this.status = status
    this.code = problem?.code ?? null
    this.fieldErrors = problem?.errors ?? null
  }
}

function fallbackMessage(status: number): string {
  if (status === 401) return 'Your session has expired. Sign in again.'
  if (status === 403) return 'You do not have access to that.'
  if (status === 404) return 'That item could not be found.'
  return 'Something went wrong. Try again.'
}

export function setAccessToken(token: string | null): void {
  accessToken = token
}

export function getAccessToken(): string | null {
  return accessToken
}

async function readProblem(response: Response): Promise<ProblemDetails | null> {
  const contentType = response.headers.get('content-type') ?? ''
  if (!contentType.includes('json')) return null
  try {
    return (await response.json()) as ProblemDetails
  } catch {
    return null
  }
}

async function toApiError(response: Response): Promise<ApiError> {
  return new ApiError(response.status, await readProblem(response))
}

let sessionGeneration = 0

/**
 * Invalidates in-flight session refreshes. Call this whenever the identity
 * changes (login, register, logout) so a stale refresh response can never
 * install or restore a token that no longer belongs to the current session.
 */
export function invalidateSession(): void {
  sessionGeneration += 1
}

export async function refreshSession(): Promise<AuthResponse | null> {
  const generation = sessionGeneration
  refreshInFlight ??= fetch(`${API_BASE_URL}/api/v1/auth/refresh`, {
    method: 'POST',
    credentials: 'include',
    headers: { Accept: 'application/json' },
  })
    .then(async (response) => {
      if (response.status === 401 || response.status === 403) return null
      if (!response.ok) throw await toApiError(response)
      if (generation !== sessionGeneration) return null
      return (await response.json()) as AuthResponse
    })
    .finally(() => {
      refreshInFlight = null
    })

  return refreshInFlight
}

interface RequestOptions extends Omit<RequestInit, 'body'> {
  body?: unknown
  skipRefresh?: boolean
}

async function send(path: string, options: RequestOptions): Promise<Response> {
  const headers = new Headers(options.headers)
  headers.set('Accept', 'application/json')

  if (options.body !== undefined) {
    headers.set('Content-Type', 'application/json')
  }

  if (accessToken) {
    headers.set('Authorization', `Bearer ${accessToken}`)
  }

  return fetch(`${API_BASE_URL}${path}`, {
    ...options,
    headers,
    credentials: 'include',
    body: options.body === undefined ? undefined : JSON.stringify(options.body),
  })
}

export async function apiRequest<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const { skipRefresh, ...request } = options
  const requestGeneration = sessionGeneration
  let response = await send(path, request)

  if (response.status === 401 && !skipRefresh) {
    const refreshed = await refreshSession()
    if (refreshed && requestGeneration === sessionGeneration) {
      setAccessToken(refreshed.accessToken)
      response = await send(path, request)
    }
  }

  if (!response.ok) {
    throw await toApiError(response)
  }

  if (response.status === 204) {
    return undefined as T
  }

  return (await response.json()) as T
}

export const authApi = {
  login: (credentials: Credentials) =>
    apiRequest<AuthResponse>('/api/v1/auth/login', {
      method: 'POST',
      body: credentials,
      skipRefresh: true,
    }),

  register: (registration: Registration) =>
    apiRequest<AuthResponse>('/api/v1/auth/register', {
      method: 'POST',
      body: registration,
      skipRefresh: true,
    }),

  logout: () => apiRequest<void>('/api/v1/auth/logout', { method: 'POST', skipRefresh: true }),

  me: () => apiRequest<UserProfile>('/api/v1/auth/me'),
}

function toQueryString(query: Record<string, unknown>): string {
  const params = new URLSearchParams()
  for (const [key, value] of Object.entries(query)) {
    if (value === undefined || value === null || value === '') continue
    params.set(key, String(value))
  }
  const encoded = params.toString()
  return encoded ? `?${encoded}` : ''
}

export const tasksApi = {
  list: (query: TaskListQuery = {}) =>
    apiRequest<PagedTasks>(`/api/v1/tasks${toQueryString(query as Record<string, unknown>)}`),

  get: (id: string) => apiRequest<Task>(`/api/v1/tasks/${id}`),

  create: (input: Omit<TaskInput, 'rowVersion'>) =>
    apiRequest<Task>('/api/v1/tasks', { method: 'POST', body: input }),

  update: (id: string, input: TaskInput) =>
    apiRequest<Task>(`/api/v1/tasks/${id}`, { method: 'PUT', body: input }),

  delete: (id: string) => apiRequest<void>(`/api/v1/tasks/${id}`, { method: 'DELETE' }),
}

export const categoriesApi = {
  list: () => apiRequest<TaskCategory[]>('/api/v1/categories'),

  create: (name: string) =>
    apiRequest<TaskCategory>('/api/v1/categories', { method: 'POST', body: { name } }),

  rename: (id: string, name: string) =>
    apiRequest<TaskCategory>(`/api/v1/categories/${id}`, { method: 'PUT', body: { name } }),

  delete: (id: string) => apiRequest<void>(`/api/v1/categories/${id}`, { method: 'DELETE' }),
}

export const dashboardApi = {
  summary: () => apiRequest<DashboardSummary>('/api/v1/dashboard/summary'),
}

export const usersApi = {
  assignable: () => apiRequest<AssignableUser[]>('/api/v1/users/assignable'),
}

export const adminApi = {
  users: () => apiRequest<AdminUser[]>('/api/v1/admin/users'),

  setRole: (id: string, role: Role) =>
    apiRequest<void>(`/api/v1/admin/users/${id}/role`, { method: 'PUT', body: { role } }),

  setActive: (id: string, isActive: boolean) =>
    apiRequest<void>(`/api/v1/admin/users/${id}/active`, { method: 'PUT', body: { isActive } }),

  audit: (take = 50) => apiRequest<AdminAuditEntry[]>(`/api/v1/admin/audit?take=${take}`),
}

export const notificationsApi = {
  list: (unreadOnly = false) =>
    apiRequest<NotificationInbox>(`/api/v1/notifications?unreadOnly=${unreadOnly}`),

  summary: () => apiRequest<NotificationSummary>('/api/v1/notifications/summary'),

  markRead: (id: string) =>
    apiRequest<void>(`/api/v1/notifications/${id}/read`, { method: 'POST' }),

  markAllRead: () =>
    apiRequest<{ marked: number }>('/api/v1/notifications/read-all', { method: 'POST' }),
}
