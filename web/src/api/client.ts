import type { AuditPage, Employee, Leave, LeaveType, Me, Shift, ShiftInput, Swap, Violation } from './types'

export class ApiError extends Error {
  constructor(readonly status: number, message: string, readonly violations: Violation[] = []) {
    super(message)
  }
}

let onSignedOut: () => void = () => {}
/** Called when the API says the session is gone, so the app can go back to the login page. */
export function whenSignedOut(handler: () => void) {
  onSignedOut = handler
}

async function request<T>(method: string, path: string, body?: unknown): Promise<T> {
  let response: Response
  try {
    response = await fetch(`/api${path}`, {
      method,
      headers: body === undefined ? {} : { 'Content-Type': 'application/json' },
      body: body === undefined ? undefined : JSON.stringify(body),
    })
  } catch {
    throw new ApiError(0, "Can't reach ShiftSwap. Check your connection and try again.")
  }

  if (response.ok) return (response.status === 204 ? undefined : await response.json()) as T

  if (response.status === 401 && path !== '/auth/login') onSignedOut()
  throw toError(response.status, await response.json().catch(() => null))
}

interface Problem { title?: string; detail?: string; errors?: Record<string, string[]>; violations?: Violation[] }

function toError(status: number, problem: Problem | null) {
  if (status === 429) return new ApiError(status, 'Too many sign-in attempts. Wait a minute and try again.')
  const fieldErrors = Object.values(problem?.errors ?? {}).flat()
  const message = fieldErrors.length > 0 ? fieldErrors.join(' ') : problem?.detail
  return new ApiError(status, message ?? 'Something went wrong. Try again in a moment.', problem?.violations)
}

const get = <T>(path: string) => request<T>('GET', path)
const post = <T>(path: string, body: unknown = {}) => request<T>('POST', path, body)

export const api = {
  login: (email: string, password: string) => post<void>('/auth/login', { email, password }),
  logout: () => post<void>('/auth/logout'),
  me: () => get<Me>('/me'),
  employees: () => get<Employee[]>('/employees'),

  shifts: (from: string, to: string) => get<Shift[]>(`/shifts?from=${from}&to=${to}`),
  createShift: (shift: ShiftInput) => post<Shift>('/shifts', shift),
  updateShift: (id: number, shift: ShiftInput) => request<Shift>('PUT', `/shifts/${id}`, shift),
  deleteShift: (id: number) => request<void>('DELETE', `/shifts/${id}`),

  leave: () => get<Leave[]>('/leave-requests'),
  requestLeave: (fromDate: string, toDate: string, type: LeaveType) => post<Leave>('/leave-requests', { fromDate, toDate, type }),
  cancelLeave: (id: number) => post<Leave>(`/leave-requests/${id}/cancel`),
  decideLeave: (id: number, decision: 'approve' | 'reject', comment: string) => post<Leave>(`/leave-requests/${id}/${decision}`, { comment }),

  swaps: () => get<Swap[]>('/swap-requests'),
  requestSwap: (colleagueId: number, offeredShiftId: number, returnShiftId: number | null) =>
    post<Swap>('/swap-requests', { colleagueId, offeredShiftId, returnShiftId }),
  answerSwap: (id: number, answer: 'accept' | 'decline' | 'cancel') => post<Swap>(`/swap-requests/${id}/${answer}`),
  decideSwap: (id: number, decision: 'approve' | 'reject', comment: string) => post<Swap>(`/swap-requests/${id}/${decision}`, { comment }),

  audit: (page: number) => get<AuditPage>(`/audit?page=${page}`),
}
