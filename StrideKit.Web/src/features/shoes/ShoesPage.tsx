import { useEffect, useRef, useState } from 'react'
import { ShoeCard } from './ShoeCard'
import { getShoes } from './shoesApi'
import { activeStatus, type ShoeResponse } from './shoeTypes'

export function ShoesPage() {
  const [rotation, setRotation] = useState<ShoeResponse[] | 'loading' | 'error'>('loading')
  const [attempt, setAttempt] = useState(0)
  const [selectedId, setSelectedId] = useState<number>()
  const panel = useRef<HTMLElement>(null)
  const rail = useRef<HTMLDivElement>(null)

  useEffect(() => {
    const controller = new AbortController()
    const { signal } = controller
    getShoes(signal)
      .then(shoes => {
        if (!signal.aborted) {
          setRotation(shoes.filter(shoe => shoe.status === activeStatus && !shoe.isArchived))
        }
      })
      .catch(() => {
        if (!signal.aborted) setRotation('error')
      })
    return () => controller.abort()
  }, [attempt])

  useEffect(() => {
    if (selectedId === undefined) return
    panel.current?.focus({ preventScroll: true })
    panel.current?.scrollIntoView({ block: 'nearest' })
    rail.current?.scrollTo({ top: 0 })
  }, [selectedId])

  if (rotation === 'loading') return <p role="status" className="mt-6 text-muted">Loading shoes…</p>
  if (rotation === 'error') {
    return (
      <div role="alert" className="mt-6">
        <p>We couldn’t load your shoes.</p>
        <button className="mt-4 rounded bg-lime px-5 py-3 font-bold text-night" onClick={() => {
          setRotation('loading')
          setAttempt(value => value + 1)
        }}>Try again</button>
      </div>
    )
  }

  const selected = rotation.find(shoe => shoe.id === selectedId) ?? rotation[0]
  if (!selected) return <p role="status" className="mt-6 text-muted">No shoes in your active rotation.</p>

  const others = rotation.filter(shoe => shoe.id !== selected.id)

  return (
    <section aria-label="Active rotation">
      <div className="mt-6 mb-4 flex min-h-8 items-center gap-3">
        <h2 className="text-xs font-bold tracking-widest text-lime uppercase">Active rotation</h2>
        <span className="text-sm text-muted">{rotation.length} {rotation.length === 1 ? 'pair' : 'pairs'}</span>
        {others.length > 3 && (
          <div className="ml-auto flex gap-2">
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
      <div className="grid gap-gutter text-night desktop:grid-cols-[1.22fr_1fr]">
        <article ref={panel} tabIndex={-1} aria-live="polite" aria-label={selected.brand + ' ' + selected.model}
          className="flex min-h-[440px] min-w-0 flex-col justify-between gap-4 rounded-card bg-linear-130 from-panel to-sky-end p-6 focus-visible:outline-2 focus-visible:outline-lime desktop:min-h-[482px] desktop:p-8">
          <ShoeCard shoe={selected} featured />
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
      </div>
      {others.length > 0 && <p className="mt-4 text-sm text-muted">Select a pair to see its details.</p>}
    </section>
  )
}
