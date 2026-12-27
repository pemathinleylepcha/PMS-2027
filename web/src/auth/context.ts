import { createContext, useContext } from 'react'
import type { CurrentUser } from '../api/client'

export type AuthState =
  | { status: 'loading' }
  | { status: 'signed-out' }
  | { status: 'signed-in'; user: CurrentUser }

export interface AuthValue {
  state: AuthState
  requestLink: (email: string) => Promise<string>
  completeSignIn: (token: string) => Promise<CurrentUser>
  signOut: () => Promise<void>
}

export const AuthContext = createContext<AuthValue | null>(null)

export function useAuth(): AuthValue {
  const value = useContext(AuthContext)

  if (!value) {
    throw new Error('useAuth must be used inside AuthProvider.')
  }

  return value
}
