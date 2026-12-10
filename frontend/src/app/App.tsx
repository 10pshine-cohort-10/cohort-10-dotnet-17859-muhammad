import { lazy, Suspense } from 'react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { createBrowserRouter, Link, RouterProvider } from 'react-router'
import { AppShell } from './AppShell'
import { AuthLoading } from './AuthLoading'
import { ErrorBoundary } from './ErrorBoundary'
import { AdminRoute, ProtectedRoute, PublicOnlyRoute } from './ProtectedRoute'
import { Wordmark } from '../components/Wordmark'
import { buttonStyles } from '../components/ui/button-styles'
import { AuthProvider } from '../features/auth/AuthProvider'
import { LoginPage } from '../features/auth/LoginPage'
import { RegisterPage } from '../features/auth/RegisterPage'




const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      retry: 1,
      staleTime: 30_000,
      refetchOnWindowFocus: false,
    },
  },
})

const DashboardPage = lazy(async () => ({ default: (await import('../features/dashboard/DashboardPage')).DashboardPage }))
const CategoriesPage = lazy(async () => ({ default: (await import('../features/categories/CategoriesPage')).CategoriesPage }))
const ProfilePage = lazy(async () => ({ default: (await import('../features/profile/ProfilePage')).ProfilePage }))
const TaskDetailPage = lazy(async () => ({ default: (await import('../features/tasks/TaskDetailPage')).TaskDetailPage }))
const TaskFormPage = lazy(async () => ({ default: (await import('../features/tasks/TaskFormPage')).TaskFormPage }))
const TaskListPage = lazy(async () => ({ default: (await import('../features/tasks/TaskListPage')).TaskListPage }))
const KanbanPage = lazy(async () => ({ default: (await import('../features/tasks/KanbanPage')).KanbanPage }))
const NotificationsPage = lazy(async () => ({ default: (await import('../features/notifications/NotificationsPage')).NotificationsPage }))
const AdminPage = lazy(async () => ({ default: (await import('../features/admin/AdminPage')).AdminPage }))

function NotFoundPage() {
  return (
    <div className="grid min-h-dvh place-items-center px-6">
      <div className="w-full max-w-[420px]">
        <Wordmark />
        <h1 className="mt-10 text-[26px] font-semibold tracking-[-0.02em]">
          This page does not exist.
        </h1>
        <p className="mt-2 text-sm text-muted">
          The link may be old, or the page has moved.
        </p>
        <Link to="/" className={buttonStyles('secondary', 'mt-6')}>
          Back to today
        </Link>
      </div>
    </div>
  )
}

const router = createBrowserRouter([
  {
    element: <PublicOnlyRoute />,
    children: [
      { path: '/login', element: <LoginPage /> },
      { path: '/register', element: <RegisterPage /> },
    ],
  },
  {
    element: <ProtectedRoute />,
    children: [
      {
        element: <AppShell />,
        children: [
          { index: true, element: <DashboardPage /> },
          { path: 'tasks', element: <TaskListPage /> },
          { path: 'tasks/new', element: <TaskFormPage /> },
          { path: 'tasks/categories', element: <CategoriesPage /> },
          { path: 'tasks/:id', element: <TaskDetailPage /> },
          { path: 'tasks/:id/edit', element: <TaskFormPage /> },
          { path: 'board', element: <KanbanPage /> },
          { path: 'notifications', element: <NotificationsPage /> },
          { path: 'profile', element: <ProfilePage /> },
          {
            element: <AdminRoute />,
            children: [{ path: 'admin', element: <AdminPage /> }],
          },
        ],
      },
    ],
  },
  {
    path: '*',
    element: <NotFoundPage />,
  },
])

export function App() {
  return (
    <QueryClientProvider client={queryClient}>
      <AuthProvider>
        <ErrorBoundary>
          <Suspense fallback={<AuthLoading />}>
            <RouterProvider router={router} />
          </Suspense>
        </ErrorBoundary>
      </AuthProvider>
    </QueryClientProvider>
  )
}
