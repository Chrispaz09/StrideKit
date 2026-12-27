import { unauthorized } from '../../api/apiError'
import { useEffect, useRef, useState } from 'react'
import { ShoeCard } from './ShoeCard'
import { ShoeForm } from './ShoeForm'
import { ShoeLifecycleDialog } from './ShoeLifecycleDialog'
import { changeShoeStatus, createShoe, getShoes, ShoeApiError, updateShoe } from './shoesApi'
import { actionLabels, activeStatus, retiredStatus } from './shoeConstants'
import type { CreateShoeRequest, ShoeAction, ShoeResponse } from './shoeTypes'

const filters = [
  { status: activeStatus, label: 'Active' },
  { status: retiredStatus, label: 'Retired' },
  { status: 'archived', label: 'Archived' },
] as const

type View = typeof filters[number]['status']
type Collection = ShoeResponse[] | 'loading' | 'error'

function useShoeList(archived: boolean, onExpired?: () => void) {
  const [list, setList] = useState<Collection>('loading')
  const loading = list === 'loading'

  useEffect(() => {
    if (!loading) return
    const controller = new AbortController()
    const { signal } = controller
    getShoes(signal, archived)
      .then(shoes => {
        if (!signal.aborted) setList(shoes.filter(shoe => shoe.isArchived === archived))
      })
      .catch(error => {
        if (!signal.aborted && unauthorized(error)) return onExpired?.()
        if (!signal.aborted) setList('error')
      })
    return () => controller.abort()
  }, [archived, loading, onExpired])

  return [list, setList] as const
}

function reconcile(shoes: ShoeResponse[], saved: ShoeResponse, archived: boolean) {
  if (saved.isArchived !== archived) return shoes.filter(shoe => shoe.id !== saved.id)
  return shoes.some(shoe => shoe.id === saved.id)
    ? shoes.map(shoe => shoe.id === saved.id ? saved : shoe)
    : [...shoes, saved]
}

export function ShoesPage({ onExpired }: { onExpired?: () => void }) {
  const [rotation, setRotation] = useShoeList(false, onExpired)
  const [archive, setArchive] = useShoeList(true, onExpired)
  const [selectedId, setSelectedId] = useState<number>()
  const [editor, setEditor] = useState<'add' | ShoeResponse>()
  const [view, setView] = useState<View>(activeStatus)
  const [transition, setTransition] = useState<{ shoe: ShoeResponse, action: ShoeAction }>()
  const [refreshReason, setRefreshReason] = useState('')
  const [notice, setNotice] = useState('')
  const currentFilter = useRef<HTMLButtonElement>(null)
  const retry = useRef<HTMLButtonElement>(null)
  const panel = useRef<HTMLElement>(null)
  const rail = useRef<HTMLDivElement>(null)
  const browsingArchive = view === 'archived'
  const rotationLoaded = Array.isArray(rotation)
  const current = browsingArchive && rotationLoaded ? archive : rotation
  const ready = Array.isArray(current)

  useEffect(() => {
    if (current === 'error') {
      retry.current?.focus()
      return
    }
    if (!Array.isArray(current)) return
    if (!panel.current || selectedId === undefined) {
      if (notice) currentFilter.current?.focus()
      return
    }
    panel.current?.focus({ preventScroll: true })
    panel.current?.scrollIntoView({ block: 'nearest' })
    rail.current?.scrollTo({ top: 0 })
  }, [selectedId, notice, current])

  const shoes = ready ? current.filter(shoe => browsingArchive || shoe.status === view) : []
  const selected = shoes.find(shoe => shoe.id === selectedId) ?? shoes[0]
  const others = shoes.filter(shoe => shoe.id !== selected?.id)
  const actions: ShoeAction[] = browsingArchive ? ['restore'] : [view === activeStatus ? 'retire' : 'reactivate', 'archive']

  function count(status: View) {
    if (status === 'archived') return Array.isArray(archive) ? archive.length : undefined
    return rotationLoaded ? rotation.filter(shoe => shoe.status === status).length : undefined
  }

  async function save(request: CreateShoeRequest, signal: AbortSignal) {
    if (!editor || !Array.isArray(rotation)) return
    let saved: ShoeResponse
    try {
      saved = editor === 'add'
        ? await createShoe(request, signal)
        : await updateShoe(editor.id, request, signal)
    } catch (error) {
      if (!signal.aborted && unauthorized(error)) return onExpired?.()
      throw error
    }
    if (signal.aborted) return

    const target = editor === 'add' ? activeStatus : view
    const available = reconcile(rotation, saved, false)
    setRotation(available)
    setView(target)
    setSelectedId(saved.status === target && !saved.isArchived ? saved.id : available.find(shoe => shoe.status === target)?.id)
    setNotice(editor === 'add' ? 'Shoe added.' : 'Shoe updated.')
    setEditor(undefined)
  }

  async function confirmTransition(signal: AbortSignal) {
    if (!transition || !rotationLoaded) return
    const { shoe, action } = transition
    try {
      const saved = await changeShoeStatus(shoe.id, action, signal)
      if (signal.aborted) return
      const index = shoes.findIndex(shoe => shoe.id === saved.id)
      const next = shoes[index + 1] ?? shoes[index - 1]
      setRotation(reconcile(rotation, saved, false))
      if (Array.isArray(archive)) setArchive(reconcile(archive, saved, true))
      const stillVisible = saved.isArchived ? browsingArchive : saved.status === view
      setSelectedId(stillVisible ? saved.id : next?.id)
      const destination = saved.isArchived ? 'Archived' : saved.status === activeStatus ? 'Active' : 'Retired'
      setNotice(`${saved.brand} ${saved.model} is now in ${destination}.`)
    } catch (error) {
      if (signal.aborted) return
      if (unauthorized(error)) return onExpired?.()
      setRefreshReason(error instanceof ShoeApiError ? error.message : 'We couldn’t confirm the status change.')
      setArchive('error')
      setRotation('error')
    }
    setTransition(undefined)
  }

  return (
    <section aria-label="Shoe rotation">
      <div className="mt-6 mb-4 flex min-h-8 flex-wrap items-center gap-3">
        <div role="group" aria-label="Filter shoes" className="flex flex-wrap gap-2">
          {filters.map(({ status, label }) => {
            const total = count(status)
            return (
              <button key={status} ref={view === status ? currentFilter : null}
                aria-pressed={view === status} disabled={!rotationLoaded}
                className="rounded-full border border-line px-4 py-2 text-sm font-bold hover:border-lime aria-pressed:border-lime aria-pressed:bg-lime aria-pressed:text-night"
                onClick={() => {
                  if (view === status) return
                  setView(status)
                  setSelectedId(undefined)
                  setNotice('')
                  rail.current?.scrollTo({ top: 0 })
                }}>
                {label}{total !== undefined && ` (${total})`}
              </button>
            )
          })}
        </div>
        <button disabled={!ready} className="ml-auto rounded-card bg-lime px-4 py-2 font-bold text-night disabled:cursor-not-allowed disabled:opacity-60"
          onClick={() => setEditor('add')}>Add shoe</button>
        {others.length > 3 && (
          <div className="flex gap-2">
            {[-1, 1].map(direction => (
              <button key={direction} aria-label={direction < 0 ? 'Scroll shoes up' : 'Scroll shoes down'}
                className="size-8 rounded-full bg-line hover:text-lime"
                onClick={() => rail.current?.scrollBy({ top: direction * 165 })}>
                {direction < 0 ? '↑' : '↓'}
              </button>
            ))}
          </div>
        )}
      </div>
      <span role="status" className="sr-only">{notice}</span>
      {transition && <ShoeLifecycleDialog {...transition} onCancel={() => setTransition(undefined)} onConfirm={confirmTransition} />}
      {editor && <ShoeForm shoe={editor === 'add' ? undefined : editor} onCancel={() => setEditor(undefined)} onSave={save} />}
      {current === 'loading' && <p role="status" className="mt-6 text-muted">Loading shoes…</p>}
      {current === 'error' && (
        <div role="alert" className="mt-6">
          <p>{refreshReason || (rotationLoaded ? 'We couldn’t load your archived shoes.' : 'We couldn’t load your shoes.')}</p>
          <button ref={retry} className="mt-4 rounded bg-lime px-5 py-3 font-bold text-night" onClick={() => {
            if (rotationLoaded) {
              setArchive('loading')
              return
            }
            if (refreshReason) setArchive('loading')
            setRefreshReason('')
            setRotation('loading')
          }}>{refreshReason ? 'Refresh shoes' : 'Try again'}</button>
        </div>
      )}
      {ready && !selected && <p role="status" className="mt-6 text-muted">
        {browsingArchive ? 'No archived shoes.' : view === activeStatus ? 'No shoes in your active rotation.' : 'No retired shoes.'}
      </p>}
      {selected &&
      <div className="grid gap-gutter text-night desktop:grid-cols-[1.22fr_1fr]">
        <article ref={panel} tabIndex={-1} aria-live="polite" aria-label={selected.brand + ' ' + selected.model}
          className="flex min-h-[440px] min-w-0 flex-col justify-between gap-4 rounded-card bg-linear-130 from-panel to-sky-end p-6 focus-visible:outline-2 focus-visible:outline-lime desktop:min-h-[482px] desktop:p-8">
          <ShoeCard shoe={selected} featured />
          <div className="order-4 flex flex-wrap gap-2">
            {browsingArchive
              ? <span className="w-full text-sm font-bold">Archived from {selected.status === activeStatus ? 'Active' : 'Retired'}</span>
              : <button className="rounded-card bg-night px-4 py-2 font-bold text-lime"
                  onClick={() => setEditor(selected)}>Edit shoe</button>}
            {actions.map(action => (
              <button key={action} disabled={action === 'archive' && archive === 'loading'}
                className="rounded-card border border-night px-4 py-2 font-bold hover:bg-night hover:text-white disabled:opacity-60"
                onClick={() => setTransition({ shoe: selected, action })}>{actionLabels[action]}</button>
            ))}
          </div>
        </article>
        {others.length > 0 && (
          <div ref={rail} className="rail flex max-h-[482px] min-w-0 snap-y snap-proximity flex-col gap-gutter overflow-y-auto pr-2">
            {others.map(shoe => (
              <button key={shoe.id} onClick={() => setSelectedId(shoe.id)}
                className="grid min-h-[152px] shrink-0 snap-start grid-cols-[30%_1fr] items-center gap-3 rounded-card bg-card p-3 text-left hover:inset-ring-4 hover:inset-ring-lime focus-visible:outline-4 focus-visible:-outline-offset-4 focus-visible:outline-ink desktop:grid-cols-[35%_1fr] desktop:gap-5 desktop:px-5">
                <ShoeCard shoe={shoe} />
              </button>
            ))}
          </div>
        )}
      </div>}
      {others.length > 0 && <p className="mt-4 text-sm text-muted">Select a pair to see its details.</p>}
    </section>
  )
}
