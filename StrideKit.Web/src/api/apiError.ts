export class ApiError extends Error {
  readonly status: number
  readonly fields: Record<string, string[]>

  constructor(status: number, message: string, fields: Record<string, string[]> = {}) {
    super(message)
    this.status = status
    this.fields = fields
  }
}

export function checkSession(response: Response) {
  if (response.status === 401) throw new ApiError(401, 'Your session expired. Log in again.')
}

export function unauthorized(error: unknown) {
  return error instanceof ApiError && error.status === 401
}

export async function validationProblem(response: Response) {
  const body = await response.json().catch(() => null)
  const fields: Record<string, string[]> = {}
  for (const [key, messages] of Object.entries(body?.errors ?? {})) {
    if (Array.isArray(messages)) fields[key] = messages.filter(value => typeof value === 'string')
  }
  return new ApiError(400, typeof body?.detail === 'string' ? body.detail : 'Check the form and try again.', fields)
}
