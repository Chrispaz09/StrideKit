import type { RunType } from './shoeConstants'

export type ShoeAction = 'retire' | 'reactivate' | 'archive' | 'restore'

interface ShoeFields {
  brand: string
  model: string
  colorway: string | null
  startingMileage: number
  suggestedReplacementMileage: number | null
  image: string | null
  notes: string | null
  purchaseDate: string | null
  runTypes: RunType[]
}

export interface CreateShoeRequest extends ShoeFields {
  nickName: string | null
}

export interface UpdateShoeRequest extends ShoeFields {
  nickName: string | null
}

export interface ShoeResponse extends ShoeFields {
  id: number
  nickname: string | null
  status: number
  dateAdded: string
  dateRetired: string | null
  dateArchived: string | null
  isArchived: boolean
}
