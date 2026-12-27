import { useCallback, useEffect, useMemo, useState } from 'react'
import type { ReactNode } from 'react'
import {
  cookieSignOut,
  getMe,
  logout as apiLogout,
  startEmailLogin,
  verifyEmailLink,
} from '../api/client'
import { AuthContext, type AuthState, type AuthValue } from './context'
import { clearSession, readSession, writeSession } from './session'

export function AuthProvider({ children }: { children: ReactNode }) {
  const [state, setState] = useState<AuthState>({ status: 'loading' })

  useEffect(() => {
    let cancelled = false

    // A stored bearer pair is not the only way in: the sign-in link also sets a cookie, and cookies
    // ignore the port, so a session started on the API origin is visible to the Vite origin too.
    getMe()
      .then((user) => {
        if (!cancelled) {
          setState({ status: 'signed-in', user })
        }
      })
      .catch(() => {
        if (!cancelled) {
          clearSession()
          setState({ status: 'signed-out' })
        }
      })

    return () => {
      cancelled = true
    }
  }, [])

  const requestLink = useCallback(async (email: string) => {
    const response = await startEmailLogin(email)

    return response.message
  }, [])

  const completeSignIn = useCallback(async (token: string) => {
    const result = await verifyEmailLink(token)

    writeSession({ tokens: result.tokens, user: result.user })
    setState({ status: 'signed-in', user: result.user })

    return result.user
  }, [])

  const signOut = useCallback(async () => {
    const session = readSession()

    if (session) {
      try {
        await apiLogout(session.tokens.refreshToken)
      } catch {
        // A revoked or expired refresh token still ends the local session.
      }
    }

    try {
      await cookieSignOut()
    } catch {
      // Clearing the local session is enough if the cookie endpoint is unreachable.
    }

    clearSession()
    setState({ status: 'signed-out' })
  }, [])

  const value = useMemo<AuthValue>(
    () => ({ state, requestLink, completeSignIn, signOut }),
    [state, requestLink, completeSignIn, signOut],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
