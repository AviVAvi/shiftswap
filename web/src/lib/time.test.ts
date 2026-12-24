import { describe, expect, it } from 'vitest'
import { addDays, formatShift, localDate, toInstant, weekNumber, weekStart } from './time'

const tz = 'Europe/Stockholm'

describe('toInstant', () => {
  it('uses the offset of that day', () => {
    expect(toInstant('2030-01-15', '08:00', tz)).toBe('2030-01-15T07:00:00.000Z')
    expect(toInstant('2030-07-15', '08:00', tz)).toBe('2030-07-15T06:00:00.000Z')
  })
  it('is right on both sides of a clock change', () => {
    expect(toInstant('2030-03-31', '01:59', tz)).toBe('2030-03-31T00:59:00.000Z')
    expect(toInstant('2030-03-31', '03:00', tz)).toBe('2030-03-31T01:00:00.000Z')
  })
  it('moves a skipped time forward, like the API', () => {
    expect(toInstant('2030-03-31', '02:30', tz)).toBe('2030-03-31T01:30:00.000Z')
  })
  it('takes the second of a repeated time, like the API', () => {
    expect(toInstant('2030-10-27', '02:30', tz)).toBe('2030-10-27T01:30:00.000Z')
  })
})

describe('dates', () => {
  it('finds the local day of an instant', () => {
    expect(localDate('2030-03-10T23:30:00Z', tz)).toBe('2030-03-11')
  })
  it('adds days across a clock change and a year end', () => {
    expect(addDays('2030-03-30', 2)).toBe('2030-04-01')
    expect(addDays('2030-12-31', 1)).toBe('2031-01-01')
  })
  it('starts weeks on Monday', () => {
    expect(weekStart('2030-03-10')).toBe('2030-03-04')
    expect(weekStart('2030-03-11')).toBe('2030-03-11')
  })
  it('numbers weeks the ISO way around New Year', () => {
    expect(weekNumber('2026-12-31')).toBe(53)
    expect(weekNumber('2027-01-03')).toBe(53)
    expect(weekNumber('2027-01-04')).toBe(1)
    expect(weekNumber('2024-12-30')).toBe(1)
  })
  it('shows an overnight shift on the day it starts', () => {
    expect(formatShift({ startsAt: '2030-03-08T21:00:00Z', endsAt: '2030-03-09T05:00:00Z' }, tz)).toBe('Fri 8 Mar, 22:00–06:00')
  })
})
