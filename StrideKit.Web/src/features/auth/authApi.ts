import { ApiError, checkSession, validationProblem } from '../../api/apiError'
import type { Credentials, UserResponse } from './authTypes'

async function request(action: 'me' | 'login' | 'register' | 'logout', signal: AbortSignal, credentials?: Credentials) {
  const response = await fetch('/api/auth/' + action, {
    signal, method: action === 'me' ? 'GET' : 'POST',
    headers: credentials && { 'Content-Type': 'application/json' },
    body: credentials && JSON.stringify({ username: credentials.username, password: credentials.password }),
  }).catch(error => {
    signal.throwIfAborted()
    if (error instanceof TypeError) throw new Error('Unable to connect. Check your connection and try again.')
    throw error
  })
  signal.throwIfAborted()
  checkSession(response)
  if (response.status === 400) throw await validationProblem(response)
  if (response.status !== (action === 'logout' ? 204 : 200)) {
    throw new ApiError(response.status, 'The server could not complete the request. Try again.')
  }
  return response
}

async function readUser(response: Response): Promise<UserResponse> {
  const user = await response.json().catch(() => null)
  if (typeof user?.id !== 'string' || !user.id.trim() || typeof user.username !== 'string' || !user.username.trim()) {
    throw new Error('Unexpected account response. Try again.')
  }
  return { id: user.id, username: user.username }
}

export const me = (signal: AbortSignal) => request('me', signal).then(readUser)
export const login = (data: Credentials, signal: AbortSignal) => request('login', signal, data).then(readUser)
export const register = (data: Credentials, signal: AbortSignal) => request('register', signal, data).then(readUser)
export const logout = (signal: AbortSignal) => request('logout', signal)
