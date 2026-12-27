import { useCallback, useEffect, useRef, useState, type ReactNode } from 'react'
import { unauthorized } from '../../api/apiError'
import * as api from './authApi'
import type { Credentials, Session } from './authTypes'
import { AuthContext } from './useAuth'

export function AuthProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<Session>({ status: 'checking' })
  const [rechecking, setRechecking] = useState(false)
  const [warning, setWarning] = useState('')
  const pending = useRef<AbortController | null>(null)
  const generation = useRef(0)
  const channel = useRef<BroadcastChannel | null>(null)

  function begin() {
    pending.current?.abort()
    pending.current = new AbortController()
    generation.current++
    return pending.current.signal
  }

  const check = useCallback(async () => {
    const signal = begin()
    try {
      const user = await api.me(signal)
      if (!signal.aborted) setSession({ status: 'authenticated', user, generation: generation.current })
    } catch (error) {
      if (signal.aborted) return
      if (unauthorized(error)) {
        setWarning('')
        setSession({ status: 'anonymous' })
      } else {
        setSession({ status: 'failed', message: error instanceof Error ? error.message : 'Unable to check session.' })
      }
    }
  }, [])

  const restore = useCallback(() => {
    setRechecking(false)
    setSession({ status: 'checking' })
    return check()
  }, [check])

  useEffect(() => {
    const events = typeof BroadcastChannel === 'function' ? new BroadcastChannel('stridekit-auth') : null
    channel.current = events
    if (events) events.onmessage = () => void restore()
    void check()
    return () => {
      pending.current?.abort()
      events?.close()
    }
  }, [check, restore])

  useEffect(() => {
    if (session.status !== 'authenticated') return
    let active: AbortController | undefined
    async function revalidate() {
      if (session.status !== 'authenticated' || session.generation !== generation.current) return
      active?.abort()
      active = new AbortController()
      const { signal } = active
      setRechecking(true)
      if (document.visibilityState !== 'visible') return
      try {
        const user = await api.me(signal)
        if (signal.aborted || session.generation !== generation.current) return
        if (user.id !== session.user.id) {
          generation.current++
          setSession({ status: 'authenticated', user, generation: generation.current })
        }
      } catch (error) {
        if (signal.aborted || session.generation !== generation.current) return
        generation.current++
        setSession(unauthorized(error)
          ? { status: 'anonymous', message: 'Your session expired. Log in again.' }
          : { status: 'failed', message: 'Unable to verify your session.' })
      } finally {
        if (!signal.aborted) setRechecking(false)
      }
    }
    document.addEventListener('visibilitychange', revalidate)
    return () => {
      active?.abort()
      document.removeEventListener('visibilitychange', revalidate)
    }
  }, [session])

  const expire = useCallback(() => {
    if (session.status !== 'authenticated' || session.generation !== generation.current) return
    generation.current++
    setRechecking(false)
    setWarning('')
    setSession({ status: 'anonymous', message: 'Your session expired. Log in again.' })
  }, [session])

  async function login(credentials: Credentials) {
    const signal = begin()
    const user = await api.login(credentials, signal)
    signal.throwIfAborted()
    setSession({ status: 'authenticated', user, generation: generation.current })
    channel.current?.postMessage('changed')
  }

  async function register(credentials: Credentials) {
    const signal = begin()
    const user = await api.register(credentials, signal)
    signal.throwIfAborted()
    return user
  }

  async function logout() {
    const signal = begin()
    setWarning('')
    setSession({ status: 'loggingOut' })
    try {
      await api.logout(signal)
    } catch (error) {
      if (signal.aborted) return
      if (!unauthorized(error)) {
        setWarning('Could not confirm logout. Please try again.')
        return restore()
      }
    }
    if (signal.aborted) return
    setSession({ status: 'anonymous' })
    channel.current?.postMessage('changed')
  }

  return (
    <AuthContext value={{ session, rechecking, warning, retry: restore, login, register, logout, expire }}>
      {children}
    </AuthContext>
  )
}
