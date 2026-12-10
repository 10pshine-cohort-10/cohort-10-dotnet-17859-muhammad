import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { NotificationsPage } from './NotificationsPage'
import { notificationsApi } from '../../lib/api'
import type { NotificationInbox } from '../../lib/types'

vi.mock('../../lib/api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../lib/api')>()
  return {
    ...actual,
    notificationsApi: {
      list: vi.fn(),
      summary: vi.fn(),
      markRead: vi.fn(),
      markAllRead: vi.fn(),
    },
  }
})

const inbox: NotificationInbox = {
  unread: 1,
  items: [
    {
      id: 'n1',
      type: 'task_assigned',
      title: 'Ada assigned you a task',
      body: 'Write the report',
      taskId: 't1',
      isRead: false,
      createdAtUtc: '2026-12-10T09:00:00Z',
    },
    {
      id: 'n2',
      type: 'task_assigned',
      title: 'Grace assigned you a task',
      body: 'Book the venue',
      taskId: null,
      isRead: true,
      createdAtUtc: '2026-12-09T09:00:00Z',
    },
  ],
}

const listMock = vi.mocked(notificationsApi.list)
const markReadMock = vi.mocked(notificationsApi.markRead)
const markAllMock = vi.mocked(notificationsApi.markAllRead)

function renderPage() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={client}>
      <MemoryRouter>
        <NotificationsPage />
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('NotificationsPage', () => {
  beforeEach(() => {
    listMock.mockReset().mockResolvedValue(inbox)
    markReadMock.mockReset().mockResolvedValue(undefined)
    markAllMock.mockReset().mockResolvedValue({ marked: 1 })
  })

  it('renders notifications with unread state', async () => {
    renderPage()

    expect(await screen.findByText('Ada assigned you a task')).toBeInTheDocument()
    expect(screen.getByText('Grace assigned you a task')).toBeInTheDocument()
    expect(screen.getByText('Write the report')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Mark read' })).toBeInTheDocument()
  })

  it('marks a notification read through the API', async () => {
    const user = userEvent.setup()
    renderPage()

    await screen.findByText('Ada assigned you a task')
    await user.click(screen.getByRole('button', { name: 'Mark read' }))

    await waitFor(() => expect(markReadMock).toHaveBeenCalledWith('n1', expect.anything()))
  })

  it('marks every notification read', async () => {
    const user = userEvent.setup()
    renderPage()

    await screen.findByText('Ada assigned you a task')
    await user.click(screen.getByRole('button', { name: 'Mark all read' }))

    await waitFor(() => expect(markAllMock).toHaveBeenCalled())
  })

  it('shows an empty state when the inbox is clear', async () => {
    listMock.mockResolvedValue({ items: [], unread: 0 })
    renderPage()

    expect(await screen.findByText('You are all caught up.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Mark all read' })).toBeDisabled()
  })
})
