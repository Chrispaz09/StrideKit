import { useLayoutEffect, useRef, useState, type SubmitEvent } from 'react'
import { earliestPurchase, latestPurchase, RunType, runTypeLabels } from './shoeConstants'
import { initialDraft, submissionErrors, toRequest, validate, type Draft, type Errors } from './shoeFormFields'
import type { CreateShoeRequest, ShoeResponse } from './shoeTypes'

interface Props {
  shoe?: ShoeResponse
  onCancel: () => void
  onSave: (request: CreateShoeRequest, signal: AbortSignal) => Promise<void>
}

const fields = [
  { name: 'brand', label: 'Brand', required: true, maxLength: 100 },
  { name: 'model', label: 'Model', required: true, maxLength: 100 },
  { name: 'nickName', label: 'Nickname', maxLength: 100 },
  { name: 'colorway', label: 'Colorway', maxLength: 100 },
  { name: 'startingMileage', label: 'Starting mileage (mi)', required: true, type: 'number', min: 0, step: 'any' },
  { name: 'suggestedReplacementMileage', label: 'Suggested replacement (mi)', type: 'number', step: 'any' },
  { name: 'purchaseDate', label: 'Purchase date', type: 'date', min: earliestPurchase, max: latestPurchase },
  { name: 'image', label: 'Image source' },
] as const

const control = 'mt-1 block w-full min-w-0 rounded-card border border-line bg-night px-3 py-2 text-base text-white focus:outline-2 focus:outline-lime aria-invalid:border-red-300'

export function ShoeForm({ shoe, onCancel, onSave }: Props) {
  const [draft, setDraft] = useState(() => initialDraft(shoe))
  const [errors, setErrors] = useState<Errors>({})
  const [saving, setSaving] = useState(false)
  const dialog = useRef<HTMLDialogElement>(null)
  const pending = useRef<AbortController | null>(null)

  useLayoutEffect(() => {
    const modal = dialog.current!
    modal.showModal()
    modal.querySelector('input')?.focus()
    return () => {
      pending.current?.abort()
      modal.close()
    }
  }, [])

  function change(key: keyof Draft, value: string | Draft['runTypes']) {
    setDraft(previous => ({ ...previous, [key]: value }))
    setErrors(previous => ({ ...previous, [key]: undefined }))
  }

  function showErrors(next: Errors) {
    setErrors(next)
    requestAnimationFrame(() => {
      dialog.current?.querySelector<HTMLElement>('[role="alert"], [aria-invalid="true"]')?.focus()
    })
  }

  async function submit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    if (pending.current) return
    const next = validate(draft)
    for (const input of event.currentTarget.querySelectorAll('input')) {
      if (input.validity.badInput) next[input.name as keyof Draft] = 'Enter a complete value.'
    }
    if (Object.keys(next).length) return showErrors(next)

    const controller = new AbortController()
    pending.current = controller
    setSaving(true)
    setErrors({})
    try {
      await onSave(toRequest(draft), controller.signal)
    } catch (error) {
      if (!controller.signal.aborted) showErrors(submissionErrors(error))
    } finally {
      pending.current = null
      if (!controller.signal.aborted) setSaving(false)
    }
  }

  function binding(name: Exclude<keyof Draft, 'runTypes'>) {
    return {
      id: name, name, value: draft[name], className: control,
      'aria-invalid': !!errors[name],
      'aria-describedby': errors[name] ? name + '-error' : undefined,
      onChange: (event: React.ChangeEvent<HTMLInputElement | HTMLTextAreaElement>) => change(name, event.target.value),
    }
  }

  function message(name: keyof Draft) {
    return errors[name] && <span id={name + '-error'} className="mt-1 block text-red-300">{errors[name]}</span>
  }

  return (
    <dialog ref={dialog} aria-labelledby="shoe-title" onCancel={event => {
      event.preventDefault()
      if (!pending.current) onCancel()
    }} className="m-auto max-h-[92dvh] w-[min(40rem,94vw)] rounded-card border border-line bg-night text-white scheme-dark backdrop:bg-black/75">
      <form noValidate onSubmit={submit} className="flex max-h-[91dvh] flex-col">
        <header className="flex items-center justify-between border-b border-line px-5 py-3">
          <h2 id="shoe-title" className="text-2xl font-black uppercase italic">{shoe ? 'Edit shoe' : 'Add shoe'}</h2>
          <button type="button" disabled={saving} aria-label="Close" onClick={onCancel} className="size-10 text-2xl hover:text-lime">×</button>
        </header>
        <div className="overflow-y-auto p-5 text-sm">
          {errors.form && <p role="alert" tabIndex={-1} className="mb-4 text-red-300">{errors.form}</p>}
          <fieldset disabled={saving} className="grid min-w-0 gap-4 sm:grid-cols-2">
            {fields.map(({ name, label, ...attributes }) => (
              <div key={name} className="min-w-0">
                <label htmlFor={name}>{label}{'required' in attributes && ' *'}</label>
                <input {...attributes} {...binding(name)} />
                {message(name)}
              </div>
            ))}
            <fieldset className="min-w-0 sm:col-span-2" tabIndex={-1} aria-invalid={!!errors.runTypes}
              aria-describedby={errors.runTypes ? 'runTypes-error' : undefined}>
              <legend className="mb-2">Run types</legend>
              <div className="flex flex-wrap gap-2">
                {Object.values(RunType).map(type => (
                  <label key={type}
                    className="relative cursor-pointer rounded-full border border-line bg-night px-4 py-2 font-medium text-white transition-colors select-none hover:border-lime has-checked:border-lime has-checked:bg-lime has-checked:text-night has-focus-visible:outline-2 has-focus-visible:outline-offset-2 has-focus-visible:outline-lime has-disabled:cursor-not-allowed">
                    <input type="checkbox" className="sr-only" checked={draft.runTypes.includes(type)}
                      onChange={event => change('runTypes', event.target.checked
                        ? [...draft.runTypes, type] : draft.runTypes.filter(value => value !== type))} />
                    {runTypeLabels[type]}
                  </label>
                ))}
              </div>
              {message('runTypes')}
            </fieldset>
            <div className="sm:col-span-2">
              <label htmlFor="notes">Notes</label>
              <textarea {...binding('notes')} rows={2} maxLength={2000} />
              {message('notes')}
            </div>
          </fieldset>
        </div>
        <footer className="flex items-center justify-end gap-4 border-t border-line px-5 py-3">
          <span className="mr-auto text-xs text-muted">* Required</span>
          <span role="status" className="sr-only">{saving ? 'Saving shoe' : ''}</span>
          <button type="button" disabled={saving} onClick={onCancel} className="py-2 hover:text-lime">Cancel</button>
          <button disabled={saving} className="rounded-card bg-lime px-4 py-2 font-bold text-night disabled:opacity-60">
            {saving ? 'Saving…' : shoe ? 'Save changes' : 'Add shoe'}
          </button>
        </footer>
      </form>
    </dialog>
  )
}
