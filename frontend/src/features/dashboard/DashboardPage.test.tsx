import { render, screen, waitFor } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { DashboardPage } from './DashboardPage'
import { dashboardApi } from '../../lib/api'
import type { DashboardSummary } from '../../lib/types'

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
    dashboardApi: { summary: vi.fn() },
  }
})

const summary: DashboardSummary = { todo: 2, inProgress: 1, done: 3, total: 6 }
const summaryMock = vi.mocked(dashboardApi.summary)

function renderPage() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={client}>
      <MemoryRouter>
        <DashboardPage />
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('DashboardPage', () => {
  beforeEach(() => {
    summaryMock.mockReset()
    summaryMock.mockResolvedValue(summary)
  })

  it('renders the live counts from the summary endpoint', async () => {
    renderPage()

    await waitFor(() => expect(summaryMock).toHaveBeenCalled())
    expect(await screen.findByTestId('count-todo')).toHaveTextContent('2')
    expect(screen.getByTestId('count-inProgress')).toHaveTextContent('1')
    expect(screen.getByTestId('count-done')).toHaveTextContent('3')
  })

  it('shows a retry action when the summary fails', async () => {
    summaryMock.mockRejectedValue(new Error('down'))
    renderPage()

    expect(await screen.findByText(/counts could not load/i)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Retry' })).toBeInTheDocument()
  })
})
