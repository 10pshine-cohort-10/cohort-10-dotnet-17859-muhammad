import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AdminPage } from './AdminPage'
import { adminApi } from '../../lib/api'
import type { AdminAuditEntry, AdminUser } from '../../lib/types'

vi.mock('../auth/useAuth', () => ({
  useAuth: () => ({
    user: { id: 'admin-1', email: 'admin@docket.local', displayName: 'Ada Admin', roles: ['Admin'] },
    status: 'authenticated',
  }),
}))

vi.mock('../../lib/api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../lib/api')>()
  return {
    ...actual,
    adminApi: {
      users: vi.fn(),
      setRole: vi.fn(),
      setActive: vi.fn(),
      audit: vi.fn(),
    },
  }
})

const users: AdminUser[] = [
  {
    id: 'admin-1',
    email: 'admin@docket.local',
    displayName: 'Ada Admin',
    roles: ['Admin'],
    isActive: true,
    createdAtUtc: '2026-11-01T00:00:00Z',
  },
  {
    id: 'user-1',
    email: 'sam@docket.local',
    displayName: 'Sam User',
    roles: ['User'],
    isActive: true,
    createdAtUtc: '2026-11-02T00:00:00Z',
  },
]

const audit: AdminAuditEntry[] = [
  {
    id: 'a1',
    actorId: 'admin-1',
    actorEmail: 'admin@docket.local',
    actorName: 'Ada Admin',
    action: 'user_promoted',
    targetUserId: 'user-1',
    targetEmail: 'sam@docket.local',
    targetName: 'Sam User',
    createdAtUtc: '2026-12-10T10:00:00Z',
  },
]

const usersMock = vi.mocked(adminApi.users)
const auditMock = vi.mocked(adminApi.audit)
const setRoleMock = vi.mocked(adminApi.setRole)
const setActiveMock = vi.mocked(adminApi.setActive)

function renderPage() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={client}>
      <MemoryRouter>
        <AdminPage />
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('AdminPage', () => {
  beforeEach(() => {
    usersMock.mockReset().mockResolvedValue(users)
    auditMock.mockReset().mockResolvedValue(audit)
    setRoleMock.mockReset().mockResolvedValue(undefined)
    setActiveMock.mockReset().mockResolvedValue(undefined)
  })

  it('lists accounts with role and status', async () => {
    renderPage()

    expect(await screen.findByText('Sam User')).toBeInTheDocument()
    expect(screen.getByText('(you)')).toBeInTheDocument()
    expect(screen.getByLabelText('Role for sam@docket.local')).toHaveValue('User')
  })

  it('changes a role through the API', async () => {
    const user = userEvent.setup()
    renderPage()

    await screen.findByText('Sam User')
    await user.selectOptions(screen.getByLabelText('Role for sam@docket.local'), 'Admin')

    await waitFor(() => expect(setRoleMock).toHaveBeenCalledWith('user-1', 'Admin'))
  })

  it('deactivates another account', async () => {
    const user = userEvent.setup()
    renderPage()

    await screen.findByText('Sam User')
    const buttons = screen.getAllByRole('button', { name: 'Deactivate' })
    await user.click(buttons[1]!)

    await waitFor(() => expect(setActiveMock).toHaveBeenCalledWith('user-1', false))
  })

  it('blocks changes to your own account in the UI', async () => {
    renderPage()

    await screen.findByText('Sam User')
    expect(screen.getByLabelText('Role for admin@docket.local')).toBeDisabled()
    const buttons = screen.getAllByRole('button', { name: 'Deactivate' })
    expect(buttons[0]).toBeDisabled()
  })

  it('renders the audit log', async () => {
    renderPage()

    expect(await screen.findByText(/promoted Sam User to Admin/)).toBeInTheDocument()
  })
})
