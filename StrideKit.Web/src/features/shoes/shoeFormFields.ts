import { earliestPurchase, latestPurchase, RunType } from './shoeConstants'
import { ShoeApiError } from './shoesApi'
import type { CreateShoeRequest, ShoeResponse } from './shoeTypes'

export function initialDraft(shoe?: ShoeResponse) {
  return {
    brand: shoe?.brand ?? '',
    model: shoe?.model ?? '',
    nickName: shoe?.nickname ?? '',
    colorway: shoe?.colorway ?? '',
    purchaseDate: shoe?.purchaseDate ?? '',
    startingMileage: String(shoe?.startingMileage ?? 0),
    suggestedReplacementMileage: shoe?.suggestedReplacementMileage?.toString() ?? '',
    image: shoe?.image ?? '',
    notes: shoe?.notes ?? '',
    runTypes: [...(shoe?.runTypes ?? [])],
  }
}

export type Draft = ReturnType<typeof initialDraft>
export type Errors = Partial<Record<keyof Draft | 'form', string>>

export function validate(draft: Draft): Errors {
  const errors: Errors = {}
  for (const key of ['brand', 'model', 'nickName', 'colorway'] as const) {
    if (draft[key].length > 100) errors[key] = 'Use at most 100 characters.'
  }
  if (!draft.brand.trim()) errors.brand = 'Enter a brand.'
  if (!draft.model.trim()) errors.model = 'Enter a model.'
  if (draft.notes.length > 2000) errors.notes = 'Use at most 2,000 characters.'

  const start = Number(draft.startingMileage)
  if (!draft.startingMileage.trim() || !Number.isFinite(start) || start < 0) {
    errors.startingMileage = 'Enter zero or a positive mileage.'
  }
  const target = Number(draft.suggestedReplacementMileage)
  if (draft.suggestedReplacementMileage && (!Number.isFinite(target) || target <= 0)) {
    errors.suggestedReplacementMileage = 'Enter a mileage greater than zero.'
  }

  const date = draft.purchaseDate
  if (date && (date < earliestPurchase || date > latestPurchase || !/^\d{4}-\d{2}-\d{2}$/.test(date)
    || !Number.isFinite(Date.parse(date)) || new Date(date).toISOString().slice(0, 10) !== date)) {
    errors.purchaseDate = 'Choose a date from January 1, 1990 through December 31, 3000.'
  }
  if (draft.runTypes.some(type => !Object.values(RunType).includes(type))) {
    errors.runTypes = 'This shoe has an unknown run type. Refresh before editing.'
  }
  return errors
}

export function toRequest(draft: Draft): CreateShoeRequest {
  return {
    ...draft,
    nickName: draft.nickName || null,
    colorway: draft.colorway || null,
    purchaseDate: draft.purchaseDate || null,
    startingMileage: Number(draft.startingMileage),
    suggestedReplacementMileage: draft.suggestedReplacementMileage ? Number(draft.suggestedReplacementMileage) : null,
    image: draft.image || null,
    notes: draft.notes || null,
  }
}

export function submissionErrors(error: unknown): Errors {
  if (!(error instanceof ShoeApiError)) {
    return { form: 'Could not confirm the save. Check your rotation before trying again.' }
  }
  const errors: Errors = {}
  const keys = Object.keys(initialDraft()) as (keyof Draft)[]
  for (const [path, messages] of Object.entries(error.fields)) {
    const name = path.split('.').pop()?.split('[')[0].toLowerCase()
    const field = keys.find(key => key.toLowerCase() === name)
    if (field && Array.isArray(messages) && typeof messages[0] === 'string') errors[field] = messages[0]
    else errors.form = error.message
  }
  return Object.keys(errors).length ? errors : { form: error.message }
}
