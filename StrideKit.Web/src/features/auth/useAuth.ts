import { createContext, useContext } from 'react'
import type { Credentials, Session, UserResponse } from './authTypes'

export const AuthContext = createContext<{
  session: Session
  warning: string
  rechecking: boolean
  retry: () => void
  expire: () => void
  login: (credentials: Credentials) => Promise<void>
  register: (credentials: Credentials) => Promise<UserResponse>
  logout: () => Promise<void>
} | null>(null)

export function useAuth() {
  const auth = useContext(AuthContext)
  if (!auth) throw new Error('useAuth requires AuthProvider')
  return auth
}
