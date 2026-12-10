import { act, renderHook, waitFor } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import type { ReactNode } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { useRealtimeNotifications } from './useRealtimeNotifications'

const signalr = vi.hoisted(() => {
  const handlers = new Map<string, (...args: unknown[]) => void>()
  let reconnected: (() => void) | null = null

  const connection = {
    on: vi.fn((name: string, handler: (...args: unknown[]) => void) => {
      handlers.set(name, handler)
    }),
    onreconnected: vi.fn((handler: () => void) => {
      reconnected = handler
    }),
    start: vi.fn().mockResolvedValue(undefined),
    stop: vi.fn().mockResolvedValue(undefined),
  }

  class HubConnectionBuilder {
    withUrl() {
      return this
    }

    withAutomaticReconnect() {
      return this
    }

    configureLogging() {
      return this
    }

    build() {
      return connection
    }
  }

  return {
    handlers,
    connection,
    HubConnectionBuilder,
    reconnected: () => reconnected,
  }
})

vi.mock('@microsoft/signalr', () => ({
  HubConnectionBuilder: signalr.HubConnectionBuilder,
  LogLevel: { Warning: 4 },
}))

vi.mock('../auth/useAuth', () => ({
  useAuth: () => ({ status: 'authenticated' }),
}))

vi.mock('../../lib/api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../lib/api')>()
  return { ...actual, getAccessToken: () => 'token' }
})

function renderHookWithClient() {
  const client = new QueryClient()
  const invalidate = vi.spyOn(client, 'invalidateQueries')
  const wrapper = ({ children }: { children: ReactNode }) => (
    <QueryClientProvider client={client}>{children}</QueryClientProvider>
  )

  return { invalidate, ...renderHook(() => useRealtimeNotifications(), { wrapper }) }
}

describe('useRealtimeNotifications', () => {
  beforeEach(() => {
    signalr.handlers.clear()
    signalr.connection.on.mockClear()
    signalr.connection.onreconnected.mockClear()
    signalr.connection.start.mockClear().mockResolvedValue(undefined)
    signalr.connection.stop.mockClear().mockResolvedValue(undefined)
  })

  it('connects and refreshes the workspace on task events', async () => {
    const { invalidate } = renderHookWithClient()

    await waitFor(() => expect(signalr.connection.start).toHaveBeenCalled())

    act(() => {
      signalr.handlers.get('task.created')?.()
    })

    expect(invalidate).toHaveBeenCalledWith({ queryKey: ['tasks'] })
    expect(invalidate).toHaveBeenCalledWith({ queryKey: ['dashboard'] })
    expect(invalidate).toHaveBeenCalledWith({ queryKey: ['categories'] })
  })

  it('refreshes the inbox when a notification arrives', async () => {
    const { invalidate } = renderHookWithClient()

    await waitFor(() => expect(signalr.connection.start).toHaveBeenCalled())

    act(() => {
      signalr.handlers.get('notification.created')?.()
    })

    expect(invalidate).toHaveBeenCalledWith({ queryKey: ['notifications'] })
  })

  it('stops the connection when the shell unmounts', async () => {
    const { unmount } = renderHookWithClient()

    await waitFor(() => expect(signalr.connection.start).toHaveBeenCalled())
    unmount()

    expect(signalr.connection.stop).toHaveBeenCalled()
  })
})
