export type Role = 'Admin' | 'User'

export interface UserProfile {
  id: string
  email: string
  displayName: string
  roles: Role[]
}

export interface AuthResponse {
  accessToken: string
  expiresAtUtc: string
  user: UserProfile
}

export interface ProblemDetails {
  type?: string
  title?: string
  status?: number
  detail?: string
  instance?: string
  code?: string
  errors?: Record<string, string[]>
}

export interface Credentials {
  email: string
  password: string
}

export interface Registration extends Credentials {
  displayName: string
}

export type TaskStatus = 'Todo' | 'InProgress' | 'Done'

export type TaskPriority = 'Low' | 'Medium' | 'High'

export type TaskSortField = 'title' | 'priority' | 'dueDate' | 'status' | 'createdAt'

export interface TaskCategory {
  id: string
  name: string
  taskCount: number
}

export interface Task {
  id: string
  title: string
  description: string | null
  status: TaskStatus
  priority: TaskPriority
  categoryId: string | null
  categoryName: string | null
  assigneeId: string | null
  assigneeEmail: string | null
  assigneeName: string | null
  dueDateUtc: string | null
  completedAtUtc: string | null
  createdAtUtc: string
  updatedAtUtc: string
  rowVersion: string
}

export interface PagedTasks {
  items: Task[]
  page: number
  pageSize: number
  totalCount: number
}

export interface TaskInput {
  title: string
  description: string | null
  status: TaskStatus
  priority: TaskPriority
  categoryId: string | null
  assigneeId: string | null
  dueDateUtc: string | null
  rowVersion?: string
}

export interface TaskListQuery {
  status?: TaskStatus
  priority?: TaskPriority
  categoryId?: string
  assigneeId?: string
  search?: string
  sortBy?: TaskSortField
  sortDir?: 'asc' | 'desc'
  page?: number
  pageSize?: number
}

export interface DashboardSummary {
  todo: number
  inProgress: number
  done: number
  total: number
}

export interface AssignableUser {
  id: string
  email: string
  displayName: string
}

export interface AdminUser {
  id: string
  email: string
  displayName: string
  roles: Role[]
  isActive: boolean
  createdAtUtc: string
}

export interface AdminAuditEntry {
  id: string
  actorId: string
  actorEmail: string
  actorName: string
  action: string
  targetUserId: string
  targetEmail: string
  targetName: string
  createdAtUtc: string
}

export interface AppNotification {
  id: string
  type: string
  title: string
  body: string | null
  taskId: string | null
  isRead: boolean
  createdAtUtc: string
}

export interface NotificationInbox {
  items: AppNotification[]
  unread: number
}

export interface NotificationSummary {
  unread: number
}
