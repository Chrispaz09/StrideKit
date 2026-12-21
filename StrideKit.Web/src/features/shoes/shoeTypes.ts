export const activeStatus = 0

export const runTypeLabels: Partial<Record<number, string>> = {
  0: 'Tempo run',
  1: 'Speed',
  2: 'Race day',
  3: 'Workout',
  4: 'Long run',
  5: 'Easy run',
  6: 'Recovery run',
}

export interface ShoeResponse {
  id: number
  nickname: string | null
  brand: string
  model: string
  colorway: string | null
  startingMileage: number
  suggestedReplacementMileage: number | null
  image: string | null
  notes: string | null
  status: number
  purchaseDate: string | null
  dateAdded: string
  dateRetired: string | null
  dateArchived: string | null
  isArchived: boolean
  runTypes: number[]
}
