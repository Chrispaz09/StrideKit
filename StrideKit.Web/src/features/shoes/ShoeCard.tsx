import { useState } from 'react'
import { runTypeLabels } from './shoeConstants'
import type { ShoeResponse } from './shoeTypes'

function ShoeImage({ src }: { src: string | null }) {
  const [failed, setFailed] = useState(false)
  if (!src?.trim() || failed) {
    return (
      <span className="grid justify-items-center gap-2 text-xs font-medium text-slate-700">
        <img src="/stridekit.svg" className="w-1/3 max-w-28 brightness-0 opacity-20" alt="" />
        No image
      </span>
    )
  }

  return <img className="size-full object-contain mix-blend-multiply" alt="" src={src} onError={() => setFailed(true)} />
}

export function ShoeCard({ shoe, featured = false }: { shoe: ShoeResponse; featured?: boolean }) {
  const types = shoe.runTypes.map(type => runTypeLabels[type] ?? 'Other')
  const details = [shoe.nickname, shoe.colorway].filter(Boolean).join(' · ')

  return (
    <>
      <span className={featured ? 'order-2 flex h-48 items-center justify-center desktop:h-60' : 'flex h-26 items-center justify-center'}>
        <ShoeImage key={shoe.image} src={shoe.image} />
      </span>
      <span className="min-w-0 wrap-anywhere">
        <span className="block text-xs font-bold tracking-widest text-ink uppercase">
          {[shoe.brand, ...types].join(' / ')}
        </span>
        <span className={`mt-1 block font-black tracking-tight uppercase italic leading-tight ${featured ? 'text-3xl desktop:text-[40px]' : 'text-lg desktop:text-xl'}`}>
          {shoe.model}
        </span>
        {details && <span className="text-sm text-slate-700">{details}</span>}
      </span>
      {featured && (
        <dl className="order-3 flex flex-wrap justify-between gap-3 text-sm font-medium">
          {shoe.startingMileage != null && (
            <div>
              <dt>Starting mileage</dt>
              <dd className="text-2xl font-bold">{shoe.startingMileage.toLocaleString()} mi</dd>
            </div>
          )}
          {shoe.suggestedReplacementMileage != null && (
            <div>
              <dt>Suggested replacement</dt>
              <dd className="text-2xl font-bold">{shoe.suggestedReplacementMileage.toLocaleString()} mi</dd>
            </div>
          )}
        </dl>
      )}
    </>
  )
}
