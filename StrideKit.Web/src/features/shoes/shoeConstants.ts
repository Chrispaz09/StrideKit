export const activeStatus = 0
export const retiredStatus = 1

export const actionLabels = {
  retire: 'Retire shoe',
  reactivate: 'Reactivate shoe',
  archive: 'Archive shoe',
  restore: 'Restore shoe',
}

export const RunType = {
  TempoRun: 0,
  Speed: 1,
  Raceday: 2,
  Workout: 3,
  LongRun: 4,
  EasyRun: 5,
  RecoveryRun: 6,
} as const

export type RunType = typeof RunType[keyof typeof RunType]

export const runTypeLabels: Record<RunType, string> = {
  [RunType.TempoRun]: 'Tempo run',
  [RunType.Speed]: 'Speed',
  [RunType.Raceday]: 'Race day',
  [RunType.Workout]: 'Workout',
  [RunType.LongRun]: 'Long run',
  [RunType.EasyRun]: 'Easy run',
  [RunType.RecoveryRun]: 'Recovery run',
}

export const earliestPurchase = '1990-01-01'
export const latestPurchase = '3000-12-31'
