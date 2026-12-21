import type { ShoeResponse } from './shoeTypes'

export async function getShoes(signal: AbortSignal): Promise<ShoeResponse[]> {
  const response = await fetch('/api/shoes?archived=false', { signal })
  if (!response.ok) throw new Error('Unable to load shoes')
  return response.json()
}
