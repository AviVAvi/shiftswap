/**
 * Dates without a time are 'YYYY-MM-DD' strings and mean a day in the team's time zone.
 * Instants are ISO strings or Dates. Nothing here uses the browser's own time zone.
 */

const formatters = new Map<string, Intl.DateTimeFormat>()

function formatter(timeZone: string, options: Intl.DateTimeFormatOptions) {
  const key = timeZone + JSON.stringify(options)
  let found = formatters.get(key)
  if (!found) formatters.set(key, (found = new Intl.DateTimeFormat('en-GB', { timeZone, ...options })))
  return found
}

function parts(instant: Date, timeZone: string) {
  const values = Object.fromEntries(
    formatter(timeZone, {
      year: 'numeric', month: '2-digit', day: '2-digit', hour: '2-digit', minute: '2-digit', hourCycle: 'h23',
    }).formatToParts(instant).map((p) => [p.type, p.value]),
  )
  return { date: `${values.year}-${values.month}-${values.day}`, time: `${values.hour}:${values.minute}` }
}

export const localDate = (instant: string | Date, timeZone: string) => parts(new Date(instant), timeZone).date
export const localTime = (instant: string | Date, timeZone: string) => parts(new Date(instant), timeZone).time

const asUtc = (date: string, time: string) => Date.parse(`${date}T${time}:00Z`)

/**
 * Wall-clock time in a zone to an instant, with the same choices as the API: a time skipped when clocks go
 * forward moves on by the skipped amount, and a time that happens twice means the second one.
 */
export function toInstant(date: string, time: string, timeZone: string): string {
  const wanted = asUtc(date, time)
  const offsetAt = (ms: number) => {
    const p = parts(new Date(ms), timeZone)
    return asUtc(p.date, p.time) - ms
  }
  const day = 86_400_000
  const before = wanted - offsetAt(wanted - day)
  const after = wanted - offsetAt(wanted + day)
  const matches = [before, after].filter((ms) => ms + offsetAt(ms) === wanted)
  return new Date(matches.length > 0 ? Math.max(...matches) : before).toISOString()
}

export function addDays(date: string, days: number): string {
  return new Date(asUtc(date, '00:00') + days * 86_400_000).toISOString().slice(0, 10)
}

/** Monday of the week the date is in. */
export function weekStart(date: string): string {
  return addDays(date, -((new Date(asUtc(date, '00:00')).getUTCDay() + 6) % 7))
}

/** ISO week number, which is how weeks are named in Sweden. */
export function weekNumber(date: string): number {
  const thursday = addDays(weekStart(date), 3)
  const firstThursday = addDays(weekStart(`${thursday.slice(0, 4)}-01-04`), 3)
  return 1 + Math.round((asUtc(thursday, '00:00') - asUtc(firstThursday, '00:00')) / (7 * 86_400_000))
}

export function formatDate(date: string, options: Intl.DateTimeFormatOptions = { weekday: 'short', day: 'numeric', month: 'short' }) {
  return formatter('UTC', options).format(asUtc(date, '00:00'))
}

export function formatRange(from: string, to: string) {
  return from === to ? formatDate(from) : `${formatDate(from)} – ${formatDate(to)}`
}

interface Span { startsAt: string; endsAt: string }

export const formatHours = (shift: Span, timeZone: string) => `${localTime(shift.startsAt, timeZone)}–${localTime(shift.endsAt, timeZone)}`

export const formatShift = (shift: Span, timeZone: string) =>
  `${formatDate(localDate(shift.startsAt, timeZone))}, ${formatHours(shift, timeZone)}`

export const formatInstant = (instant: string, timeZone: string) =>
  formatter(timeZone, { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' }).format(new Date(instant))
