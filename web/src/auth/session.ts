import type { AuthTokens, CurrentUser } from '../api/client'

const storageKey = 'pms.session.v1'

export interface StoredSession {
  tokens: AuthTokens
  user: CurrentUser
}

export function readSession(): StoredSession | null {
  try {
    const raw = window.localStorage.getItem(storageKey)

    if (!raw) {
      return null
    }

    const parsed = JSON.parse(raw) as Partial<StoredSession>

    if (!parsed.tokens?.accessToken || !parsed.tokens.refreshToken || !parsed.user?.email) {
      return null
    }

    return parsed as StoredSession
  } catch {
    return null
  }
}

export function writeSession(session: StoredSession): void {
  window.localStorage.setItem(storageKey, JSON.stringify(session))
}

export function clearSession(): void {
  window.localStorage.removeItem(storageKey)
}
