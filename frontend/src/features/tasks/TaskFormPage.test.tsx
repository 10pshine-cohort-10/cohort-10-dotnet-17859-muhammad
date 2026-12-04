import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter, Route, Routes } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { TaskFormPage } from './TaskFormPage'
import { categoriesApi, tasksApi, usersApi } from '../../lib/api'
import type { Task } from '../../lib/types'

vi.mock('../auth/useAuth', () => ({
  useAuth: () => ({
    user: { id: 'u1', email: 'ada@example.com', displayName: 'Ada Lovelace', roles: ['User'] },
    status: 'authenticated',
    login: vi.fn(),
    register: vi.fn(),
    logout: vi.fn(),
    retryRestore: vi.fn(),
  }),
}))

vi.mock('../../lib/api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../lib/api')>()
  return {
    ...actual,
    tasksApi: { ...actual.tasksApi, create: vi.fn(), get: vi.fn(), update: vi.fn() },
    categoriesApi: { ...actual.categoriesApi, list: vi.fn() },
    usersApi: { ...actual.usersApi, assignable: vi.fn() },
  }
})

const created: Task = {
  id: 'task-1',
  title: 'Write the report',
  description: null,
  status: 'Todo',
  priority: 'Medium',
  categoryId: null,
  categoryName: null,
  assigneeId: null,
  assigneeEmail: null,
  assigneeName: null,
  dueDateUtc: null,
  completedAtUtc: null,
  createdAtUtc: '2026-11-01T00:00:00Z',
  updatedAtUtc: '2026-11-01T00:00:00Z',
  rowVersion: 'AAAA',
}

const createMock = vi.mocked(tasksApi.create)

function renderPage() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={['/tasks/new']}>
        <Routes>
          <Route path="/tasks/new" element={<TaskFormPage />} />
          <Route path="/tasks/:id" element={<div>task detail</div>} />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('TaskFormPage (create)', () => {
  beforeEach(() => {
    createMock.mockReset().mockResolvedValue(created)
    vi.mocked(categoriesApi.list).mockReset().mockResolvedValue([])
    vi.mocked(usersApi.assignable).mockReset().mockResolvedValue([])
  })

  it('shows validation errors instead of calling the API', async () => {
    const user = userEvent.setup()
    renderPage()

    await user.click(screen.getByRole('button', { name: 'Create task' }))

    expect(await screen.findByText('Enter a title')).toBeInTheDocument()
    expect(createMock).not.toHaveBeenCalled()
  })

  it('creates the task and moves to its detail page', async () => {
    const user = userEvent.setup()
    renderPage()

    await user.type(screen.getByLabelText('Title'), 'Write the report')
    await user.selectOptions(screen.getByLabelText('Status'), 'Todo')
    await user.selectOptions(screen.getByLabelText('Priority'), 'High')
    await user.click(screen.getByRole('button', { name: 'Create task' }))

    await waitFor(() => {
      expect(createMock).toHaveBeenCalledWith({
        title: 'Write the report',
        description: null,
        status: 'Todo',
        priority: 'High',
        categoryId: null,
        assigneeId: null,
        dueDateUtc: null,
      })
    })
    expect(await screen.findByText('task detail')).toBeInTheDocument()
  })
})
