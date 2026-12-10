import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { TaskListPage } from './TaskListPage'
import { categoriesApi, tasksApi } from '../../lib/api'
import type { PagedTasks } from '../../lib/types'

vi.mock('../auth/useAuth', () => ({
  useAuth: () => ({
    user: { id: 'u1', email: 'ada@example.com', displayName: 'Ada Lovelace', roles: ['User'] },
    status: 'authenticated',
  }),
}))

vi.mock('../../lib/api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../lib/api')>()
  return {
    ...actual,
    tasksApi: { ...actual.tasksApi, list: vi.fn() },
    categoriesApi: { ...actual.categoriesApi, list: vi.fn() },
  }
})

function page(overrides: Partial<PagedTasks> = {}): PagedTasks {
  return {
    items: [
      {
        id: 't1',
        title: 'Write the report',
        description: null,
        status: 'Todo',
        priority: 'High',
        categoryId: null,
        categoryName: null,
        assigneeId: null,
        assigneeEmail: null,
        assigneeName: null,
        dueDateUtc: '2026-12-01T00:00:00Z',
        completedAtUtc: null,
        createdAtUtc: '2026-11-01T00:00:00Z',
        updatedAtUtc: '2026-11-01T00:00:00Z',
        rowVersion: 'AAAA',
      },
      {
        id: 't2',
        title: 'Book the venue',
        description: null,
        status: 'Done',
        priority: 'Low',
        categoryId: null,
        categoryName: null,
        assigneeId: null,
        assigneeEmail: null,
        assigneeName: null,
        dueDateUtc: null,
        completedAtUtc: null,
        createdAtUtc: '2026-11-02T00:00:00Z',
        updatedAtUtc: '2026-11-02T00:00:00Z',
        rowVersion: 'BBBB',
      },
    ],
    page: 1,
    pageSize: 25,
    totalCount: 2,
    ...overrides,
  }
}

const listMock = vi.mocked(tasksApi.list)

function renderPage() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={client}>
      <MemoryRouter>
        <TaskListPage />
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('TaskListPage', () => {
  beforeEach(() => {
    listMock.mockReset()
    vi.mocked(categoriesApi.list).mockReset().mockResolvedValue([])
    listMock.mockResolvedValue(page())
  })

  it('renders tasks with their fields', async () => {
    renderPage()

    expect(await screen.findByText('Write the report')).toBeInTheDocument()
    expect(screen.getByText('Book the venue')).toBeInTheDocument()
    expect(screen.getByText('High', { selector: 'td span' })).toBeInTheDocument()
  })

  it('filters by status through the API query', async () => {
    const user = userEvent.setup()
    listMock.mockReset().mockResolvedValue(page({ items: [], totalCount: 0 }))
    renderPage()

    await screen.findByText('No tasks match.')
    await user.selectOptions(screen.getByLabelText('Status'), 'Done')

    await waitFor(() => {
      expect(listMock).toHaveBeenLastCalledWith(
        expect.objectContaining({ status: 'Done', page: 1 }),
      )
    })
  })

  it('shows an empty state when nothing matches', async () => {
    listMock.mockReset().mockResolvedValue(page({ items: [], totalCount: 0 }))
    renderPage()

    expect(await screen.findByText('No tasks match.')).toBeInTheDocument()
  })
})
