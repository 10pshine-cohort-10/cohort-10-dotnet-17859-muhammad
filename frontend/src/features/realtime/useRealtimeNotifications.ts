import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr'
import { useQueryClient } from '@tanstack/react-query'
import { useEffect } from 'react'
import { API_BASE_URL, getAccessToken } from '../../lib/api'
import { useAuth } from '../auth/useAuth'

/**
 * Keeps the open app in sync with the server. Events only carry identifiers, so
 * the affected queries are invalidated and refetched through the normal API.
 */
export function useRealtimeNotifications(): void {
  const { status } = useAuth()
  const queryClient = useQueryClient()

  useEffect(() => {
    if (status !== 'authenticated') return

    let disposed = false
    let retryTimer: number | undefined

    const connection = new HubConnectionBuilder()
      .withUrl(`${API_BASE_URL}/hubs/notifications`, {
        accessTokenFactory: () => getAccessToken() ?? '',
      })
      .withAutomaticReconnect([0, 2_000, 5_000, 10_000, 30_000])
      .configureLogging(LogLevel.Warning)
      .build()

    const refreshWorkspace = () => {
      void queryClient.invalidateQueries({ queryKey: ['tasks'] })
      void queryClient.invalidateQueries({ queryKey: ['dashboard'] })
      void queryClient.invalidateQueries({ queryKey: ['categories'] })
    }

    const refreshInbox = () => {
      void queryClient.invalidateQueries({ queryKey: ['notifications'] })
    }

    connection.on('task.created', refreshWorkspace)
    connection.on('task.updated', refreshWorkspace)
    connection.on('task.deleted', refreshWorkspace)
    connection.on('notification.created', refreshInbox)
    connection.onreconnected(() => {
      refreshWorkspace()
      refreshInbox()
    })

    function start() {
      if (disposed) return
      connection.start().catch(() => {
        if (disposed) return
        retryTimer = window.setTimeout(start, 5_000)
      })
    }

    start()

    return () => {
      disposed = true
      if (retryTimer !== undefined) window.clearTimeout(retryTimer)
      void connection.stop()
    }
  }, [status, queryClient])
}
