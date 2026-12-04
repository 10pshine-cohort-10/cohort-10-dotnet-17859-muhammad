import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import type { ReactNode } from 'react'
import {
  authApi,
  invalidateSession,
  refreshSession,
  setAccessToken,
} from '../../lib/api'
import type { Credentials, Registration, UserProfile } from '../../lib/types'
import { AuthContext, type AuthStatus, type AuthContextValue } from './auth-context'

export function AuthProvider({ children }: { children: ReactNode }) {
  const [status, setStatus] = useState<AuthStatus>('loading')
  const [user, setUser] = useState<UserProfile | null>(null)
  const [restoreAttempt, setRestoreAttempt] = useState(0)
  const sessionGeneration = useRef(0)
  const logoutAttempt = useRef(0)

  useEffect(() => {
    let cancelled = false
    const generation = sessionGeneration.current

    refreshSession()
      .then((session) => {
        if (cancelled || sessionGeneration.current !== generation) return
        if (session) {
          setAccessToken(session.accessToken)
          setUser(session.user)
          setStatus('authenticated')
        } else {
          setStatus('anonymous')
        }
      })
      .catch(() => {
        if (!cancelled && sessionGeneration.current === generation) setStatus('error')
      })

    return () => {
      cancelled = true
    }
  }, [restoreAttempt])

  const retryRestore = useCallback(() => {
    setRestoreAttempt((attempt) => attempt + 1)
  }, [])

  const login = useCallback(async (credentials: Credentials) => {
    invalidateSession()
    const session = await authApi.login(credentials)
    sessionGeneration.current += 1
    setAccessToken(session.accessToken)
    setUser(session.user)
    setStatus('authenticated')
  }, [])

  const register = useCallback(async (registration: Registration) => {
    invalidateSession()
    const session = await authApi.register(registration)
    sessionGeneration.current += 1
    setAccessToken(session.accessToken)
    setUser(session.user)
    setStatus('authenticated')
  }, [])

  const logout = useCallback(async () => {
    invalidateSession()
    const attempt = ++logoutAttempt.current
    const generation = sessionGeneration.current

    // Throws on failure so callers can surface the error; the session stays
    // alive because the server never revoked it.
    await authApi.logout()

    // Only the newest sign-out clears state, and only if no newer login or
    // registration has completed meanwhile.
    if (logoutAttempt.current !== attempt || sessionGeneration.current !== generation) return

    setAccessToken(null)
    setUser(null)
    setStatus('anonymous')
  }, [])

  const value = useMemo<AuthContextValue>(
    () => ({ status, user, login, register, logout, retryRestore }),
    [status, user, login, register, logout, retryRestore],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
