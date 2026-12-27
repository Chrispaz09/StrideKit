export type Credentials = { username: string, password: string }
export type UserResponse = { id: string, username: string }

export type Session =
  | { status: 'checking' }
  | { status: 'failed', message: string }
  | { status: 'anonymous', message?: string }
  | { status: 'authenticated', user: UserResponse, generation: number }
  | { status: 'loggingOut' }
