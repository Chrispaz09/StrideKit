// @vitest-environment jsdom
import { StrictMode } from 'react'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { act, cleanup, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { AuthProvider } from './features/auth/AuthProvider'
import App from './App'

function deferred() {
  let resolve!: (response: Response) => void
  const promise = new Promise<Response>(done => { resolve = done })
  return { promise, resolve }
}

const fetchMock = vi.fn<typeof fetch>()
const runner = { id: '1', username: 'Runner' }
const denied = () => new Response(null, { status: 401 })
const button = (name: string) => screen.getByRole('button', { name })
const start = () => render(<StrictMode><AuthProvider><App /></AuthProvider></StrictMode>)
const shoes = () => screen.queryByRole('heading', { name: 'My shoes' })

beforeEach(() => {
  vi.stubGlobal('fetch', fetchMock)
  fetchMock.mockImplementation(async url => url === '/api/auth/me' ? denied() : Response.json([]))
  HTMLElement.prototype.scrollIntoView = vi.fn()
})
afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
  fetchMock.mockReset()
})

async function credentials() {
  const user = userEvent.setup()
  await user.type(await screen.findByLabelText('Username'), runner.username)
  await user.type(screen.getByLabelText('Password'), 'Abc12!')
  return user
}

it('gates both collections while checking and restores the cookie session', async () => {
  const check = deferred()
  fetchMock.mockImplementation(async url => url === '/api/auth/me' ? check.promise : Response.json([]))
  start()
  expect(shoes()).toBeNull()
  expect(fetchMock.mock.calls.every(([url]) => url === '/api/auth/me')).toBe(true)
  check.resolve(Response.json(runner))
  expect(await screen.findByText('No shoes in your active rotation.')).toBeTruthy()
  expect(screen.getByText('Runner')).toBeTruthy()
})

it('keeps anonymous users out, shows bad credentials, then logs in by keyboard and logs out', async () => {
  start()
  const user = await credentials()
  expect(fetchMock.mock.calls.every(([url]) => url === '/api/auth/me')).toBe(true)
  fetchMock.mockResolvedValueOnce(Response.json({ detail: 'Invalid username or password.' }, { status: 400 }))
  await user.keyboard('{Enter}')
  await screen.findByRole('alert')
  expect(screen.getByText('Invalid username or password.')).toBeTruthy()
  const login = deferred()
  fetchMock.mockReturnValueOnce(login.promise)
  await user.dblClick(button('Log in'))
  expect(fetchMock.mock.calls.filter(([url]) => url === '/api/auth/login')).toHaveLength(2)
  login.resolve(Response.json(runner))
  await screen.findByText('Runner')
  fetchMock.mockResolvedValueOnce(new Response(null, { status: 204 }))
  await user.click(button('Log out'))
  expect(await screen.findByLabelText('Username')).toBeTruthy()
  expect(shoes()).toBeNull()
  expect(fetchMock).toHaveBeenLastCalledWith('/api/auth/logout', expect.objectContaining({ method: 'POST' }))
})

it('checks confirmation, maps validation errors and registers without signing in', async () => {
  start()
  await userEvent.click(await screen.findByRole('button', { name: 'Create account' }))
  const user = await credentials()
  await user.click(button('Show password'))
  expect(screen.getByLabelText<HTMLInputElement>('Password').type).toBe('text')
  await user.type(screen.getByLabelText('Confirm password'), 'Abc12')
  await user.click(button('Create account'))
  expect(screen.getByText('Passwords do not match.')).toBeTruthy()
  await user.type(screen.getByLabelText('Confirm password'), '!')
  fetchMock.mockResolvedValueOnce(Response.json({ errors: { Username: ['Invalid username.'] } }, { status: 400 }))
  await user.click(button('Create account'))
  expect(await screen.findByText('Invalid username.')).toBeTruthy()
  fetchMock.mockResolvedValueOnce(Response.json(runner))
  await user.click(button('Create account'))
  await screen.findByText(/Account created/)
  expect(fetchMock).toHaveBeenLastCalledWith('/api/auth/register', expect.objectContaining({
    body: JSON.stringify({ username: 'Runner', password: 'Abc12!' }),
  }))
  expect(screen.getByLabelText<HTMLInputElement>('Username').value).toBe('Runner')
  expect(screen.getByLabelText<HTMLInputElement>('Password').value).toBe('')
  expect(shoes()).toBeNull()
})

it.each(['offline', 'server', 'malformed'])('offers retry instead of anonymous access when %s', async failure => {
  fetchMock.mockImplementation(async () => {
    if (failure === 'offline') throw new TypeError()
    return Response.json({}, { status: failure === 'server' ? 500 : 200 })
  })
  start()
  await screen.findByRole('alert')
  expect(screen.queryByLabelText('Username')).toBeNull()
  fetchMock.mockResolvedValueOnce(denied())
  await userEvent.click(button('Retry'))
  await screen.findByLabelText('Username')
})

it('rechecks a failed logout and offers another attempt', async () => {
  fetchMock.mockImplementation(async url => url === '/api/auth/me' ? Response.json(runner) : Response.json([]))
  start()
  await screen.findByText('Runner')
  fetchMock.mockRejectedValueOnce(new TypeError())
  await userEvent.click(button('Log out'))
  await screen.findByText(/Could not confirm logout/)
  expect(await screen.findByText('Runner')).toBeTruthy()
  expect(button('Log out')).toBeTruthy()
})

it('expires once and ignores old requests after a different account signs in', async () => {
  const old = deferred()
  fetchMock.mockImplementation(async url => {
    if (url === '/api/auth/me') return Response.json(runner)
    return String(url).endsWith('true') ? old.promise : denied()
  })
  start()
  await screen.findByText(/session expired/)
  expect(shoes()).toBeNull()
  fetchMock.mockImplementation(async url => url === '/api/auth/login'
    ? Response.json({ id: '2', username: 'Second' }) : Response.json([]))
  const user = userEvent.setup()
  await user.type(screen.getByLabelText('Username'), 'Second')
  await user.type(screen.getByLabelText('Password'), 'Abc12!{Enter}')
  await screen.findByText('Second')
  await act(async () => old.resolve(denied()))
  expect(screen.getByText('Second')).toBeTruthy()
  expect(screen.queryByText('Runner')).toBeNull()
  expect(shoes()).toBeTruthy()
})

it('hides the old rotation on tab return and resets the selected filter only when identity changes', async () => {
  fetchMock.mockImplementation(async url => url === '/api/auth/me' ? Response.json(runner) : Response.json([]))
  start()
  await userEvent.click(await screen.findByText('Retired (0)'))
  await screen.findByText('No retired shoes.')
  const check = deferred()
  fetchMock.mockReturnValueOnce(check.promise)
  act(() => { document.dispatchEvent(new Event('visibilitychange')) })
  expect(shoes()).toBeNull()
  await act(async () => check.resolve(Response.json(runner)))
  expect(shoes()).toBeTruthy()
  expect(screen.getByText('No retired shoes.')).toBeTruthy()
  fetchMock.mockResolvedValueOnce(Response.json({ id: '2', username: 'Second' }))
  act(() => { document.dispatchEvent(new Event('visibilitychange')) })
  await screen.findByText('Second')
  await screen.findByText('No shoes in your active rotation.')
  expect(screen.queryByText('Runner')).toBeNull()
})
