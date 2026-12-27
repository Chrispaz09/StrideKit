import type { Credentials } from './authTypes'

export function requirements(password: string) {
  return [
    { label: '6+ characters', met: password.length >= 6 },
    { label: 'Uppercase letter', met: /[A-Z]/.test(password) },
    { label: 'Lowercase letter', met: /[a-z]/.test(password) },
    { label: 'Number', met: /[0-9]/.test(password) },
    { label: 'Special character', met: /[^a-zA-Z0-9]/.test(password) },
  ]
}

export type Errors = Partial<Record<'username' | 'password' | 'confirmation' | 'summary', string>>

export function validate({ username, password }: Credentials, confirmation?: string) {
  const errors: Errors = {}
  if (!username.trim()) errors.username = 'Enter your username.'
  if (!password) errors.password = 'Enter your password.'
  if (confirmation !== undefined) {
    if (password && requirements(password).some(rule => !rule.met)) errors.password = 'Meet all password requirements.'
    if (!confirmation) errors.confirmation = 'Confirm your password.'
    else if (confirmation !== password) errors.confirmation = 'Passwords do not match.'
  }
  return errors
}
