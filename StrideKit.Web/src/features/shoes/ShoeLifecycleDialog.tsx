import { useLayoutEffect, useRef, useState } from 'react'
import { actionLabels, activeStatus } from './shoeConstants'
import type { ShoeAction, ShoeResponse } from './shoeTypes'

interface Props {
  shoe: ShoeResponse
  action: ShoeAction
  onCancel: () => void
  onConfirm: (signal: AbortSignal) => Promise<void>
}

export function ShoeLifecycleDialog({ shoe, action, onCancel, onConfirm }: Props) {
  const dialog = useRef<HTMLDialogElement>(null)
  const pending = useRef<AbortController | null>(null)
  const [saving, setSaving] = useState(false)
  const label = actionLabels[action]
  const destination = shoe.status === activeStatus ? 'Active' : 'Retired'
  const explanation = {
    retire: 'will move to Retired. You can reactivate this pair later.',
    reactivate: 'will return to Active. This clears the original retirement date.',
    archive: `will move to Archived. You can restore this pair to ${destination} later.`,
    restore: `will return to ${destination}.` + (shoe.status === activeStatus ? '' : ' The retirement date will stay the same.'),
  }

  useLayoutEffect(() => {
    const modal = dialog.current!
    modal.showModal()
    modal.querySelector('button')?.focus()
    return () => {
      pending.current?.abort()
      modal.close()
    }
  }, [])

  function confirm() {
    if (pending.current) return
    pending.current = new AbortController()
    setSaving(true)
    void onConfirm(pending.current.signal)
  }

  return (
    <dialog ref={dialog} aria-labelledby="transition-title" aria-describedby="transition-detail"
      onCancel={event => {
        event.preventDefault()
        if (!pending.current) onCancel()
      }}
      className="m-auto w-[min(28rem,94vw)] rounded-card border border-line bg-night p-6 text-white backdrop:bg-black/75">
      <h2 id="transition-title" className="text-2xl font-black uppercase italic">{label}?</h2>
      <p id="transition-detail" className="mt-4 wrap-anywhere text-muted">
        <strong className="text-white">{shoe.brand} {shoe.model}{shoe.nickname && ` (${shoe.nickname})`}</strong>
        {' '}{explanation[action]}
      </p>
      <div className="mt-6 flex flex-wrap justify-end gap-4">
        <button disabled={saving} onClick={onCancel} className="py-2 hover:text-lime">Cancel</button>
        <button disabled={saving} onClick={confirm}
          className="rounded-card bg-lime px-4 py-2 font-bold text-night disabled:opacity-60">
          {saving ? 'Saving…' : label}
        </button>
      </div>
    </dialog>
  )
}
