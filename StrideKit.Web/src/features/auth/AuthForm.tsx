import { useRef, useState, type SubmitEvent } from 'react'
import { ApiError } from '../../api/apiError'
import { requirements, validate, type Errors } from './authFormFields'
import { useAuth } from './useAuth'

const control = 'w-full rounded-card border border-line bg-night px-3 py-3 text-base text-white focus:outline-2 focus:outline-lime aria-invalid:border-red-300'
const link = 'font-bold text-lime hover:underline focus-visible:outline-lime'

function PasswordField({ confirmation = false, registering, value, change, error }: {
  confirmation?: boolean, registering: boolean, value: string, change: (value: string) => void, error?: string
}) {
  const [visible, setVisible] = useState(false)
  const name = confirmation ? 'confirmation' : 'password'
  const label = confirmation ? 'Confirm password' : 'Password'
  return (
    <div>
      <label htmlFor={name}>{label}</label>
      <div className="relative mt-2">
        <input id={name} name={name} type={visible ? 'text' : 'password'} required
          autoComplete={registering ? 'new-password' : 'current-password'} className={control + ' pr-20'}
          value={value} onChange={event => change(event.target.value)} aria-invalid={!!error}
          aria-describedby={error ? name + '-error' : registering && !confirmation ? 'requirements' : undefined} />
        <button type="button" className={link + ' absolute inset-y-1 right-1 px-3'}
          aria-label={(visible ? 'Hide ' : 'Show ') + label.toLowerCase()}
          onClick={() => setVisible(!visible)}>{visible ? 'Hide' : 'Show'}</button>
      </div>
      {error && <p id={name + '-error'} className="mt-1 text-red-300">{error}</p>}
    </div>
  )
}

export function AuthForm({ message }: { message?: string }) {
  const { login, register } = useAuth()
  const [registering, setRegistering] = useState(false)
  const [username, setUsername] = useState('')
  const [password, setPassword] = useState('')
  const [confirmation, setConfirmation] = useState('')
  const [notice, setNotice] = useState(message)
  const [errors, setErrors] = useState<Errors>({})
  const [busy, setBusy] = useState(false)
  const pending = useRef(false)
  const form = useRef<HTMLFormElement>(null)
  const title = registering ? 'Create account' : 'Log in'

  function switchMode(success?: string) {
    setRegistering(!registering)
    setNotice(success)
    setPassword('')
    setConfirmation('')
    setErrors({})
    requestAnimationFrame(() => form.current?.querySelector<HTMLInputElement>(success ? '#password' : '#username')?.focus())
  }

  function showErrors(next: Errors) {
    setErrors(next)
    requestAnimationFrame(() => form.current?.querySelector<HTMLElement>('[aria-invalid="true"], [role="alert"]')?.focus())
  }

  async function submit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    if (pending.current) return
    setNotice(undefined)
    const credentials = { username, password }
    const next = validate(credentials, registering ? confirmation : undefined)
    if (Object.keys(next).length) return showErrors(next)
    pending.current = true
    setBusy(true)
    setErrors({})
    try {
      if (registering) {
        const user = await register(credentials)
        setUsername(user.username)
        switchMode('Account created. Log in to see your shoes.')
      } else {
        await login(credentials)
      }
    } catch (error) {
      const fields: Errors = {}
      if (error instanceof ApiError) {
        for (const [key, messages] of Object.entries(error.fields)) {
          const name = key.toLowerCase()
          if (name === 'username' || name === 'password') fields[name] = messages[0]
        }
      }
      if (!fields.username && !fields.password) fields.summary = error instanceof Error ? error.message : 'Please try again.'
      showErrors(fields)
    } finally {
      pending.current = false
      setBusy(false)
    }
  }

  return (
    <form ref={form} noValidate onSubmit={submit} aria-labelledby="auth-title"
      className="mx-auto max-w-md rounded-card border border-line p-5 text-sm sm:mt-16 sm:p-8">
      <h1 id="auth-title" className="mb-6 text-4xl font-black tracking-tight uppercase italic">{title}</h1>
      {notice && <p role="status" className="mb-4 text-lime">{notice}</p>}
      {errors.summary && <p role="alert" tabIndex={-1} className="mb-4 text-red-300">{errors.summary}</p>}
      <fieldset disabled={busy} className="min-w-0 space-y-5 font-semibold">
        <div>
          <label htmlFor="username">Username</label>
          <input id="username" name="username" required autoComplete="username" autoCapitalize="none" spellCheck={false}
            className={control + ' mt-2'} value={username} aria-invalid={!!errors.username}
            aria-describedby={errors.username ? 'username-error' : undefined}
            onChange={event => { setUsername(event.target.value); setErrors({ ...errors, username: undefined }) }} />
          {errors.username && <p id="username-error" className="mt-1 text-red-300">{errors.username}</p>}
        </div>
        <PasswordField key={title} registering={registering} value={password} error={errors.password}
          change={value => { setPassword(value); setErrors({ ...errors, password: undefined, confirmation: undefined }) }} />
        {registering && <>
          <ul id="requirements" aria-live="polite" className="grid gap-2 text-xs sm:grid-cols-2">
            {requirements(password).map(({ label, met }) => (
              <li key={label} className={met ? 'text-lime' : 'text-muted'}>
                <span aria-hidden="true">{met ? '✓' : '○'} </span>
                <span className="sr-only">{met ? 'Met' : 'Required'} </span>{label}
              </li>
            ))}
          </ul>
          <PasswordField confirmation registering value={confirmation} error={errors.confirmation}
            change={value => { setConfirmation(value); setErrors({ ...errors, confirmation: undefined }) }} />
        </>}
        <button type="submit" className="w-full rounded-card bg-lime py-3 text-base font-black text-night uppercase hover:brightness-110 focus-visible:outline-2 focus-visible:outline-offset-4 focus-visible:outline-lime disabled:opacity-60">
          {busy ? registering ? 'Creating account…' : 'Logging in…' : title}
        </button>
        <p className="text-center text-muted">
          {registering ? 'Already registered?' : 'New to StrideKit?'}{' '}
          <button type="button" className={link} onClick={() => switchMode()}>{registering ? 'Log in' : 'Create account'}</button>
        </p>
      </fieldset>
    </form>
  )
}
