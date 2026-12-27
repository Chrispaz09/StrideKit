// @vitest-environment jsdom
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { act, cleanup, fireEvent, render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { ShoesPage } from './ShoesPage'
import { initialDraft, toRequest, validate } from './shoeFormFields'
import { RunType } from './shoeConstants'
import type { ShoeResponse } from './shoeTypes'

const first: ShoeResponse = {
  id: 1, brand: 'Fixture', model: 'First', nickname: 'Blue', colorway: 'Sky', image: null,
  startingMileage: 2.5, suggestedReplacementMileage: 300, notes: 'Race', purchaseDate: '2025-02-03',
  status: 0, runTypes: [RunType.Workout], isArchived: false, dateAdded: '2026-01-01T00:00:00Z',
  dateRetired: null, dateArchived: null,
}
const second = { ...first, id: 2, model: 'Second' }
const retired = { ...first, status: 1, dateRetired: '2026-02-02T00:00:00Z' }
const fetchMock = vi.fn<typeof fetch>()
const archiveFetch = vi.fn<typeof fetch>()
const user = () => userEvent.setup()
const dialog = () => within(screen.getByRole('dialog'))
const save = () => dialog().getByRole('button', { name: 'Save changes' })

beforeEach(() => {
  archiveFetch.mockImplementation(async () => Response.json([]))
  vi.stubGlobal('fetch', (url: string, options: RequestInit) =>
    url === '/api/shoes?archived=true' ? archiveFetch(url, options) : fetchMock(url, options))
  HTMLDialogElement.prototype.showModal = function () { this.open = true }
  HTMLDialogElement.prototype.close = function () { this.open = false }
  HTMLElement.prototype.scrollIntoView = vi.fn()
  HTMLElement.prototype.scrollTo = vi.fn()
})

afterEach(() => {
  cleanup()
  vi.useRealTimers()
  fetchMock.mockReset()
  archiveFetch.mockReset()
  vi.unstubAllGlobals()
})

it('keeps Add visible and recovers when the API starts after Vite', async () => {
  vi.useFakeTimers()
  fetchMock.mockResolvedValueOnce(new Response(null, { status: 502 }))
    .mockRejectedValueOnce(new TypeError('Network failure'))
    .mockResolvedValueOnce(Response.json([]))
  render(<ShoesPage />)
  const add = screen.getByRole<HTMLButtonElement>('button', { name: 'Add shoe' })
  expect(add.disabled).toBe(true)
  expect(screen.queryByText('Active (0)')).toBeNull()
  await act(() => vi.advanceTimersByTimeAsync(1500))
  expect(fetchMock).toHaveBeenCalledTimes(3)
  expect(add.disabled).toBe(false)
  expect(screen.getByText('Active (0)')).toBeTruthy()
  expect(screen.getByText('Retired (0)')).toBeTruthy()
  expect(screen.getByText('Archived (0)')).toBeTruthy()
  expect(screen.queryByText('Try again')).toBeNull()
})

it('limits automatic retries and allows manual recovery', async () => {
  vi.useFakeTimers()
  fetchMock.mockResolvedValue(new Response(null, { status: 503 }))
  render(<ShoesPage />)
  await act(() => vi.advanceTimersByTimeAsync(10000))
  expect(fetchMock).toHaveBeenCalledTimes(5)
  fetchMock.mockResolvedValueOnce(Response.json([first]))
  await act(async () => { fireEvent.click(screen.getByText('Try again')) })
  expect(screen.getByText('First')).toBeTruthy()
})

it('cancels pending retries on unmount', async () => {
  vi.useFakeTimers()
  fetchMock.mockResolvedValue(new Response(null, { status: 502 }))
  const view = render(<ShoesPage />)
  await act(() => vi.advanceTimersByTimeAsync(100))
  view.unmount()
  await vi.advanceTimersByTimeAsync(10000)
  expect(fetchMock).toHaveBeenCalledTimes(1)
})

async function openEditor(shoes = [first], action = 'Edit shoe') {
  fetchMock.mockResolvedValueOnce(Response.json(shoes))
  render(<ShoesPage />)
  const keyboard = user()
  await keyboard.click(await screen.findByRole('button', { name: action }))
  return keyboard
}

it('supports multiple run types and independent keyboard toggles in Edit', async () => {
  const keyboard = await openEditor()
  const workout = screen.getByRole<HTMLInputElement>('checkbox', { name: 'Workout' })
  const longRun = screen.getByRole<HTMLInputElement>('checkbox', { name: 'Long run' })
  expect(workout.checked).toBe(true)
  await keyboard.click(screen.getByText('Long run'))
  expect(longRun.checked).toBe(true)
  expect(workout.checked).toBe(true)
  await keyboard.tab({ shift: true })
  expect(document.activeElement).toBe(workout)
  await keyboard.keyboard(' ')
  expect(workout.checked).toBe(false)
  expect(longRun.checked).toBe(true)
})

it('maps the wire names, nulls and exact enum values without lifecycle fields', () => {
  expect(RunType).toEqual({ TempoRun: 0, Speed: 1, Raceday: 2, Workout: 3, LongRun: 4, EasyRun: 5, RecoveryRun: 6 })
  expect(toRequest(initialDraft(first))).toEqual({
    brand: 'Fixture', model: 'First', nickName: 'Blue', colorway: 'Sky', image: null,
    startingMileage: 2.5, suggestedReplacementMileage: 300, notes: 'Race', purchaseDate: '2025-02-03', runTypes: [3],
  })
})

it('checks limits and optional values without rounding mileage', () => {
  const valid = { ...initialDraft(), brand: 'A'.repeat(100), model: 'Trail', notes: 'n'.repeat(2000) }
  for (const purchaseDate of ['', '1990-01-01', '3000-12-31']) expect(validate({ ...valid, purchaseDate })).toEqual({})
  for (const purchaseDate of ['1989-12-31', '3001-01-01', '2025-02-29']) {
    expect(validate({ ...valid, purchaseDate }).purchaseDate).toBeTruthy()
  }
  const invalid = validate({ ...valid, brand: ' ', model: 'B'.repeat(101), notes: valid.notes + '!',
    startingMileage: '-1', suggestedReplacementMileage: '0', runTypes: [99 as RunType] })
  expect(Object.keys(invalid).sort()).toEqual(['brand', 'model', 'notes', 'runTypes', 'startingMileage', 'suggestedReplacementMileage'])
  expect(validate({ ...valid, startingMileage: 'Infinity' }).startingMileage).toBeTruthy()
})

it.each([{ rows: [] }, { rows: [first] }])('adds and selects the returned shoe (case %#)', async ({ rows }) => {
  const keyboard = await openEditor(rows, 'Add shoe')
  const submit = dialog().getByRole('button', { name: 'Add shoe' })
  await keyboard.click(submit)
  expect(fetchMock).toHaveBeenCalledTimes(1)
  await keyboard.type(screen.getByLabelText(/Brand/), 'Fixture')
  await keyboard.type(screen.getByLabelText(/Model/), 'Second')
  await keyboard.click(screen.getByLabelText('Workout'))
  fetchMock.mockResolvedValueOnce(Response.json(second, { status: 201 }))
  await keyboard.click(submit)
  expect(fetchMock).toHaveBeenLastCalledWith('/api/shoes', expect.objectContaining({
    method: 'POST', signal: expect.any(AbortSignal), headers: { 'Content-Type': 'application/json' },
  }))
  expect(JSON.parse(String(fetchMock.mock.calls[1][1]?.body))).toMatchObject({ runTypes: [3], startingMileage: 0, nickName: null })
  expect(await screen.findByText('Second')).toBeTruthy()
  expect(screen.getByRole('article').textContent).toContain('Blue')
  expect(screen.getByText(rows.length ? 'Active (2)' : 'Active (1)')).toBeTruthy()
})

it('edits a rail selection, clears optional fields and keeps the selected id', async () => {
  fetchMock.mockResolvedValueOnce(Response.json([first, second]))
  render(<ShoesPage />)
  const keyboard = user()
  await keyboard.click(await screen.findByText('Second'))
  await keyboard.click(screen.getByText('Edit shoe'))
  await keyboard.clear(screen.getByLabelText('Nickname'))
  await keyboard.clear(screen.getByLabelText('Purchase date'))
  fetchMock.mockResolvedValueOnce(Response.json({ ...second, nickname: null, model: 'Updated', purchaseDate: null }))
  await keyboard.click(save())
  expect(fetchMock.mock.calls[1][0]).toBe('/api/shoes/2')
  expect(fetchMock.mock.calls[1][1]?.method).toBe('PUT')
  expect(JSON.parse(String(fetchMock.mock.calls[1][1]?.body))).toMatchObject({ nickName: null, purchaseDate: null, notes: 'Race' })
  expect(screen.getByRole('article').textContent).toContain('Updated')
  expect(document.activeElement).toBe(screen.getByRole('article'))
  expect(screen.getByText('Active (2)')).toBeTruthy()
})

it('discards cancelled drafts and preserves values through server errors and retry', async () => {
  const keyboard = await openEditor()
  await keyboard.clear(screen.getByLabelText('Nickname'))
  await keyboard.click(screen.getByText('Cancel'))
  await keyboard.click(screen.getByText('Edit shoe'))
  expect(screen.getByDisplayValue('Blue')).toBeTruthy()
  await keyboard.type(screen.getByLabelText('Notes'), ' day')
  fetchMock.mockResolvedValueOnce(Response.json({ errors: { NickName: ['Taken'], '$.runTypes[0]': ['Invalid type'] } }, { status: 400 }))
  await keyboard.click(save())
  expect(await screen.findByText('Taken')).toBeTruthy()
  expect(screen.getByText('Invalid type')).toBeTruthy()
  expect(screen.getByDisplayValue('Race day')).toBeTruthy()
  fetchMock.mockResolvedValueOnce(Response.json(first))
  await keyboard.click(save())
  expect(screen.queryByRole('dialog')).toBeNull()
  expect(fetchMock).toHaveBeenCalledTimes(3)
})

it.each([404, 409, 500, 200, 0])('keeps the editor open on failed or malformed response %i', async status => {
  const keyboard = await openEditor()
  if (status) fetchMock.mockResolvedValueOnce(Response.json({}, { status }))
  else fetchMock.mockRejectedValueOnce(new Error('offline'))
  await keyboard.click(save())
  expect(await screen.findByRole('alert')).toBeTruthy()
  expect(screen.getByDisplayValue('Blue')).toBeTruthy()
})

it('guards pending submissions and aborts on unmount', async () => {
  await openEditor()
  fetchMock.mockReturnValueOnce(new Promise(() => {}))
  const form = save().closest('form')!
  fireEvent.submit(form)
  fireEvent.submit(form)
  expect(fetchMock).toHaveBeenCalledTimes(2)
  expect(screen.getByText('Saving…')).toBeTruthy()
  cleanup()
  expect(fetchMock.mock.calls[1][1]?.signal?.aborted).toBe(true)
})

it('cancels with no write and focuses Cancel initially', async () => {
  const keyboard = await openEditor([first], 'Retire shoe')
  expect(document.activeElement).toBe(dialog().getByText('Cancel'))
  await keyboard.click(dialog().getByText('Cancel'))
  expect(screen.queryByRole('dialog')).toBeNull()
  expect(fetchMock).toHaveBeenCalledTimes(1)
})

it('retires the last active shoe and reactivates it using bodyless PATCH and GET', async () => {
  const keyboard = await openEditor([first, { ...second, isArchived: true }], 'Retire shoe')
  for (const [label, action, result, empty] of [
    ['Retire shoe', 'retire', retired, 'Active (0)'],
    ['Reactivate shoe', 'reactivate', first, 'Retired (0)'],
  ] as const) {
    if (action === 'reactivate') {
      await keyboard.click(screen.getByText('Retired (1)'))
      await keyboard.click(screen.getByText(label))
      expect(screen.getByText(/clears the original retirement date/)).toBeTruthy()
    }
    fetchMock.mockResolvedValueOnce(new Response(null, { status: 204 }))
      .mockResolvedValueOnce(Response.json(result))
    await keyboard.click(dialog().getByText(label))
    const [url, options] = fetchMock.mock.calls.at(-2)!
    expect(url).toBe('/api/shoes/1/' + action)
    expect(options).toEqual({ method: 'PATCH', signal: expect.any(AbortSignal) })
    expect(fetchMock.mock.calls.at(-1)?.[0]).toBe('/api/shoes/1')
    expect(document.activeElement).toBe(screen.getByText(empty))
    expect(screen.queryByRole('article')).toBeNull()
  }
  expect(screen.getByText('Active (1)')).toBeTruthy()
})

it('selects the next shoe then falls back to the previous shoe', async () => {
  const third = { ...first, id: 3, model: 'Third' }
  fetchMock.mockResolvedValueOnce(Response.json([first, second, third]))
  render(<ShoesPage />)
  const keyboard = user()
  await keyboard.click(await screen.findByText('Second'))
  for (const [shoe, next] of [[second, third], [third, first]]) {
    await keyboard.click(screen.getByText('Retire shoe'))
    fetchMock.mockResolvedValueOnce(new Response(null, { status: 204 }))
      .mockResolvedValueOnce(Response.json({ ...shoe, status: 1 }))
    await keyboard.click(dialog().getByText('Retire shoe'))
    expect(screen.getByRole('article').textContent).toContain(next.model)
    expect(document.activeElement).toBe(screen.getByRole('article'))
  }
})

it('keeps retired edits in Retired and switches to Active after Add', async () => {
  const keyboard = await openEditor([retired], 'Retired (1)')
  await keyboard.click(screen.getByText('Edit shoe'))
  fetchMock.mockResolvedValueOnce(Response.json({ ...retired, model: 'Updated' }))
  await keyboard.click(save())
  expect(screen.getByText('Updated')).toBeTruthy()
  await keyboard.click(screen.getByText('Add shoe'))
  await keyboard.type(screen.getByLabelText(/Brand/), 'Fixture')
  await keyboard.type(screen.getByLabelText(/Model/), 'Second')
  fetchMock.mockResolvedValueOnce(Response.json(second, { status: 201 }))
  await keyboard.click(dialog().getByRole('button', { name: 'Add shoe' }))
  expect(screen.getByText('Active (1)').getAttribute('aria-pressed')).toBe('true')
  expect(screen.getByText('Retired (1)')).toBeTruthy()
  expect(screen.getByText('Second')).toBeTruthy()
})

it.each([204, 404, 409, 500])('requires a read-only refresh after a stale result (%i)', async status => {
  const keyboard = await openEditor([first], 'Retire shoe')
  fetchMock.mockResolvedValueOnce(new Response(null, { status }))
  if (status === 204) fetchMock.mockResolvedValueOnce(Response.json(second))
  await keyboard.click(dialog().getByText('Retire shoe'))
  const alert = screen.getByRole('alert')
  if (status === 204) expect(alert.textContent).toContain('succeeded')
  expect(screen.queryByText('Edit shoe')).toBeNull()
  fetchMock.mockResolvedValueOnce(Response.json([retired]))
  await keyboard.click(screen.getByText('Refresh shoes'))
  expect(screen.getByText('Retired (1)')).toBeTruthy()
  expect(fetchMock.mock.calls.filter(([, options]) => options?.method === 'PATCH')).toHaveLength(1)
})

it('blocks duplicate confirmation and aborts pending lifecycle requests', async () => {
  await openEditor([first], 'Retire shoe')
  fetchMock.mockReturnValueOnce(new Promise(() => {}))
  const confirm = dialog().getByText('Retire shoe')
  fireEvent.click(confirm)
  fireEvent.click(confirm)
  expect(fetchMock).toHaveBeenCalledTimes(2)
  cleanup()
  expect(fetchMock.mock.calls[1][1]?.signal?.aborted).toBe(true)
})

it.each([
  { source: 'Active', shoe: first },
  { source: 'Retired', shoe: retired },
])('archives and restores a pair from $source without changing its status', async ({ source, shoe }) => {
  const archived = { ...shoe, isArchived: true, dateArchived: '2026-04-01T00:00:00Z' }
  fetchMock.mockResolvedValueOnce(Response.json([shoe]))
  render(<ShoesPage />)
  const keyboard = user()
  await keyboard.click(await screen.findByText(source + ' (1)'))
  expect(fetchMock).toHaveBeenCalledTimes(1)
  await keyboard.click(screen.getByText('Archive shoe'))
  expect(dialog().getByText(/You can restore/).textContent).toContain(source)
  fetchMock.mockResolvedValueOnce(new Response(null, { status: 204 }))
    .mockResolvedValueOnce(Response.json(archived))
  await keyboard.click(dialog().getByText('Archive shoe'))
  expect(screen.getByText(source + ' (0)')).toBeTruthy()
  expect(screen.queryByRole('article')).toBeNull()

  await keyboard.click(screen.getByText('Archived (1)'))
  expect(screen.getByText('Archived (1)')).toBeTruthy()
  expect(screen.getByText('Archived from ' + source)).toBeTruthy()
  expect(within(screen.getByRole('article')).getAllByRole('button')).toHaveLength(1)
  await keyboard.click(screen.getByText('Restore shoe'))
  expect(dialog().getByText(/will return/).textContent).toContain(source)
  fetchMock.mockResolvedValueOnce(new Response(null, { status: 204 }))
    .mockResolvedValueOnce(Response.json(shoe))
  await keyboard.click(dialog().getByText('Restore shoe'))
  expect(screen.getByText('No archived shoes.')).toBeTruthy()
  expect(document.activeElement).toBe(screen.getByText('Archived (0)'))
  await keyboard.click(screen.getByText(source + ' (1)'))
  expect(screen.getByText('Edit shoe')).toBeTruthy()
  expect(screen.getByText(source === 'Active' ? 'Retire shoe' : 'Reactivate shoe')).toBeTruthy()
  expect(fetchMock.mock.calls.map(([url, options]) => [url, options?.method ?? 'GET'])).toEqual([
    ['/api/shoes?archived=false', 'GET'], ['/api/shoes/1/archive', 'PATCH'], ['/api/shoes/1', 'GET'],
    ['/api/shoes/1/restore', 'PATCH'], ['/api/shoes/1', 'GET'],
  ])
  expect(archiveFetch).toHaveBeenCalledTimes(1)
})

it('shows all three counts at startup and reconciles saves without refetching either list', async () => {
  archiveFetch.mockResolvedValueOnce(Response.json([{ ...second, isArchived: true }, first]))
  fetchMock.mockResolvedValueOnce(Response.json([first, { ...retired, id: 3 }]))
  render(<ShoesPage />)
  const keyboard = user()
  expect(await screen.findByText('Archived (1)')).toBeTruthy()
  expect(screen.getByText('Active (1)')).toBeTruthy()
  expect(screen.getByText('Retired (1)')).toBeTruthy()
  await keyboard.click(screen.getByText('Archive shoe'))
  const archived = { ...first, isArchived: true }
  fetchMock.mockResolvedValueOnce(new Response(null, { status: 204 }))
    .mockResolvedValueOnce(Response.json(archived))
  await keyboard.click(dialog().getByText('Archive shoe'))
  expect(screen.getByText('Archived (2)')).toBeTruthy()
  expect(screen.getByText('Active (0)').getAttribute('aria-pressed')).toBe('true')
  await keyboard.click(screen.getByText('Archived (2)'))
  expect(screen.getByText('Second')).toBeTruthy()
  expect(screen.getByText('First')).toBeTruthy()
  expect(archiveFetch).toHaveBeenCalledTimes(1)
  expect(fetchMock).toHaveBeenCalledTimes(3)
})

it('finishes a delayed startup archive load without replacing the active selection', async () => {
  let finish!: (response: Response) => void
  const late = new Promise<Response>(resolve => { finish = resolve })
  fetchMock.mockResolvedValueOnce(Response.json([first]))
  archiveFetch.mockReturnValueOnce(late)
  render(<ShoesPage />)
  const keyboard = user()
  await screen.findByText('First')
  await keyboard.click(screen.getByText('Archived'))
  expect(screen.getByText(/Loading shoes/)).toBeTruthy()
  await keyboard.click(screen.getByText('Active (1)'))
  expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Archive shoe' }).disabled).toBe(true)
  await act(async () => finish(Response.json([{ ...second, isArchived: true }])))
  expect(screen.getByRole('article').textContent).toContain('First')
  expect(screen.getByText('Archived (1)')).toBeTruthy()
  expect(archiveFetch).toHaveBeenCalledTimes(1)
})

it('distinguishes an unavailable archive from an empty one and retries only the archive', async () => {
  fetchMock.mockResolvedValueOnce(Response.json([]))
  archiveFetch.mockResolvedValueOnce(new Response(null, { status: 403 }))
  render(<ShoesPage />)
  const keyboard = user()
  await screen.findByText('Active (0)')
  await keyboard.click(screen.getByText('Archived'))
  expect(screen.getByRole('alert').textContent).toContain('archived shoes')
  expect(screen.queryByText('No archived shoes.')).toBeNull()
  await keyboard.click(screen.getByText('Try again'))
  expect(screen.getByText('No archived shoes.')).toBeTruthy()
  expect(archiveFetch).toHaveBeenCalledTimes(2)
  expect(fetchMock).toHaveBeenCalledTimes(1)
})

it('refreshes both lists without replaying a successful restore after a failed read', async () => {
  archiveFetch.mockResolvedValueOnce(Response.json([{ ...retired, isArchived: true }]))
  fetchMock.mockResolvedValueOnce(Response.json([]))
    .mockResolvedValueOnce(new Response(null, { status: 204 }))
    .mockResolvedValueOnce(new Response(null, { status: 500 }))
    .mockResolvedValueOnce(Response.json([retired]))
  render(<ShoesPage />)
  const keyboard = user()
  await screen.findByText('Active (0)')
  await keyboard.click(screen.getByText('Archived (1)'))
  await keyboard.click(screen.getByText('Restore shoe'))
  await keyboard.click(dialog().getByText('Restore shoe'))
  expect(screen.getByRole('alert').textContent).toContain('succeeded')
  await keyboard.click(screen.getByText('Refresh shoes'))
  expect(await screen.findByText('Archived (0)')).toBeTruthy()
  expect(screen.getByText('Retired (1)')).toBeTruthy()
  expect(fetchMock.mock.calls.filter(([, options]) => options?.method === 'PATCH')).toHaveLength(1)
})

it.each(['save', 'patch', 'reconcile'])('propagates expiry during %s without replaying a write', async stage => {
  const expired = vi.fn()
  const keyboard = user()
  fetchMock.mockResolvedValueOnce(Response.json([first]))
  render(<ShoesPage onExpired={expired} />)
  await keyboard.click(await screen.findByText(stage === 'save' ? 'Edit shoe' : 'Retire shoe'))
  if (stage === 'reconcile') fetchMock.mockResolvedValueOnce(new Response(null, { status: 204 }))
  fetchMock.mockResolvedValueOnce(new Response(null, { status: 401 }))
  await keyboard.click(stage === 'save' ? save() : dialog().getByText('Retire shoe'))
  expect(expired).toHaveBeenCalledTimes(1)
  expect(fetchMock).toHaveBeenCalledTimes(stage === 'reconcile' ? 3 : 2)
})
