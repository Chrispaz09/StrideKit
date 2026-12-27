import { checkSession, unauthorized, validationProblem } from '../../api/apiError'
import type { CreateShoeRequest, ShoeAction, ShoeResponse, UpdateShoeRequest } from './shoeTypes'

const retryDelays = [500, 1000, 2000, 4000]

export async function getShoes(signal: AbortSignal, archived = false, attempt = 0): Promise<ShoeResponse[]> {
  signal.throwIfAborted()
  const response = await fetch(`/api/shoes?archived=${archived}`, { signal }).catch(error => {
    if (signal.aborted || !(error instanceof TypeError)) throw error
    return null
  })
  if (response) checkSession(response)
  if (response?.ok) return response.json()

  const delay = retryDelays[attempt]
  if (delay === undefined || (response && ![500, 502, 503, 504].includes(response.status))) {
    throw new Error('Unable to load shoes')
  }

  await new Promise<void>((resolve, reject) => {
    signal.throwIfAborted()
    const timer = setTimeout(() => {
      signal.removeEventListener('abort', cancel)
      resolve()
    }, delay)
    function cancel() {
      clearTimeout(timer)
      reject(signal.reason)
    }
    signal.addEventListener('abort', cancel, { once: true })
  })
  return getShoes(signal, archived, attempt + 1)
}

export class ShoeApiError extends Error {
  constructor(message: string, fields: Record<string, string[]> = {}) {
    super(message)
    this.fields = fields
  }

  readonly fields: Record<string, string[]>
}

async function writeShoe(url: string, method: 'POST' | 'PUT', body: CreateShoeRequest | UpdateShoeRequest,
  signal: AbortSignal): Promise<ShoeResponse> {
  const response = await fetch(url, {
    method, signal, headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body),
  })
  checkSession(response)
  if (response.status === 404) throw new ShoeApiError('This shoe no longer exists. Refresh your rotation.')
  if (response.status === 409) throw new ShoeApiError('This shoe is archived and cannot be edited.')
  if (response.status === 400) {
    const problem = await validationProblem(response)
    throw new ShoeApiError(problem.message, problem.fields)
  }
  if (!response.ok) throw new Error('Unable to save shoe')
  return readShoe(response)
}

async function readShoe(response: Response): Promise<ShoeResponse> {
  const shoe: ShoeResponse = await response.json()
  const optionalText = [shoe.nickname, shoe.colorway, shoe.image, shoe.notes, shoe.purchaseDate]
  if (!Number.isInteger(shoe.id) || shoe.id <= 0 || typeof shoe.brand !== 'string'
    || typeof shoe.model !== 'string' || !Array.isArray(shoe.runTypes)
    || typeof shoe.status !== 'number' || typeof shoe.isArchived !== 'boolean'
    || !shoe.runTypes.every(Number.isInteger) || !Number.isFinite(shoe.startingMileage)
    || (shoe.suggestedReplacementMileage !== null && !Number.isFinite(shoe.suggestedReplacementMileage))
    || optionalText.some(value => value !== null && typeof value !== 'string')) {
    throw new Error('Invalid shoe response')
  }
  return shoe
}

export async function changeShoeStatus(id: number, action: ShoeAction, signal: AbortSignal) {
  const url = `/api/shoes/${id}`
  const response = await fetch(`${url}/${action}`, { method: 'PATCH', signal })
  checkSession(response)
  if (response.status === 404) throw new ShoeApiError('This shoe no longer exists.')
  if (response.status === 409) throw new ShoeApiError('This shoe has been archived.')
  if (response.status !== 204) throw new Error('Unable to confirm status change')

  // The PATCH succeeded. Only retry the read if reconciliation fails.
  try {
    signal.throwIfAborted()
    const result = await fetch(url, { signal })
    checkSession(result)
    if (!result.ok) throw new Error('Unable to read shoe')
    const shoe = await readShoe(result)
    if (shoe.id !== id) throw new Error('Unexpected shoe id')
    return shoe
  } catch (error) {
    if (signal.aborted || unauthorized(error)) throw error
    throw new ShoeApiError('The status change succeeded, but the updated shoe could not be loaded.')
  }
}

export function createShoe(request: CreateShoeRequest, signal: AbortSignal) {
  return writeShoe('/api/shoes', 'POST', request, signal)
}

export async function updateShoe(id: number, request: UpdateShoeRequest, signal: AbortSignal) {
  const shoe = await writeShoe(`/api/shoes/${id}`, 'PUT', request, signal)
  if (shoe.id !== id) throw new Error('Unexpected shoe id')
  return shoe
}
