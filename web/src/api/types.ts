// Mirrors the API contracts. The full reference is at /docs when the API is running.

export type Role = 'Employee' | 'Manager'
export type LeaveType = 'Annual' | 'Sick' | 'Parental' | 'Unpaid'
export type LeaveStatus = 'Pending' | 'Approved' | 'Rejected' | 'Cancelled'
export type SwapStatus = 'Pending' | 'Accepted' | 'Declined' | 'Approved' | 'Rejected' | 'Cancelled'

export interface PersonRef { id: number; name: string }
export interface Employee extends PersonRef { role: Role }

export interface LeaveBalance { year: number; allowance: number; used: number; pending: number; remaining: number }

export interface Me extends PersonRef {
  email: string
  role: Role
  team: { id: number; name: string; timeZone: string }
  leaveBalances: LeaveBalance[]
}

/** Instants are ISO strings in UTC. Show them in the team's time zone with lib/time. */
export interface Shift { id: number; employeeId: number | null; startsAt: string; endsAt: string; position: string }
export type ShiftInput = Omit<Shift, 'id'>

export interface Violation { rule: string; employeeId: number; employeeName: string; message: string }

interface Decision { decidedBy: string | null; comment: string | null; createdAt: string; violations: Violation[] | null }

export interface Leave extends Decision {
  id: number
  employee: PersonRef
  fromDate: string
  toDate: string
  type: LeaveType
  status: LeaveStatus
}

export interface Swap extends Decision {
  id: number
  requester: PersonRef
  colleague: PersonRef
  offeredShift: Shift
  returnShift: Shift | null
  status: SwapStatus
}

export interface AuditEntry {
  id: number
  actor: string
  action: string
  entityType: string
  entityId: number
  createdAt: string
  details: { summary?: string; comment?: string | null }
}
export interface AuditPage { items: AuditEntry[]; page: number; pageSize: number; total: number }
