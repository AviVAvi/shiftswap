<script setup lang="ts">
import { api } from '@/api/client'
import type { Leave, Shift } from '@/api/types'
import LoadState from '@/components/LoadState.vue'
import ShiftBlock from '@/components/ShiftBlock.vue'
import ShiftDialog from '@/components/ShiftDialog.vue'
import SwapDialog from '@/components/SwapDialog.vue'
import { useLoad } from '@/composables/useLoad'
import { useWide } from '@/composables/useWide'
import { addDays, formatDate, localDate, weekNumber, weekStart } from '@/lib/time'
import { useAuth } from '@/stores/auth'
import { useRequests } from '@/stores/requests'
import { useToast } from '@/stores/toast'
import { computed, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'

const auth = useAuth()
const requests = useRequests()
const toast = useToast()
const route = useRoute()
const router = useRouter()
const wide = useWide()

const tz = computed(() => auth.timeZone)
const today = localDate(new Date(), auth.timeZone)

// The week is in the address, so it survives a reload and can be shared.
const monday = computed(() => {
  const week = route.query.week
  return weekStart(typeof week === 'string' && /^\d{4}-\d\d-\d\d$/.test(week) && !Number.isNaN(Date.parse(week)) ? week : today)
})
const days = computed(() => Array.from({ length: 7 }, (_, i) => addDays(monday.value, i)))
const goTo = (week: string) => router.push({ query: week === weekStart(today) ? {} : { week } })

const shifts = ref<Shift[]>([])
const { state, error, run } = useLoad(async () => {
  const from = monday.value
  const [loaded] = await Promise.all([api.shifts(from, addDays(from, 6)), requests.load()])
  if (from === monday.value) shifts.value = loaded
})
watch(monday, () => run(), { immediate: true })

const day = ref(today)
watch(monday, () => (day.value = days.value.includes(today) ? today : monday.value), { immediate: true })

/** Yourself first, then everyone else, then shifts nobody has. */
const rows = computed(() => {
  const people = [...auth.employees].sort((a, b) => Number(b.id === auth.me?.id) - Number(a.id === auth.me?.id))
  const list: { id: number | null; name: string; isMe: boolean }[] = people.map((p) => ({ id: p.id, name: p.name, isMe: p.id === auth.me?.id }))
  if (auth.isManager || shifts.value.some((s) => s.employeeId === null)) list.push({ id: null, name: 'Open shifts', isMe: false })
  return list
})

const cells = computed(() => {
  const map = new Map<string, Shift[]>()
  for (const shift of shifts.value) {
    const key = `${shift.employeeId}|${localDate(shift.startsAt, tz.value)}`
    map.set(key, [...(map.get(key) ?? []), shift])
  }
  return map
})
const shiftsAt = (person: number | null, date: string) => cells.value.get(`${person}|${date}`) ?? []
const leaveAt = (person: number | null, date: string): Leave | undefined =>
  requests.leave.find((l) => l.status === 'Approved' && l.employee.id === person && l.fromDate <= date && l.toDate >= date)

const inSwap = computed(() => new Set(requests.swaps
  .filter((s) => s.status === 'Pending' || s.status === 'Accepted')
  .flatMap((s) => [s.offeredShift.id, s.returnShift?.id])))

const isUpcoming = (shift: Shift) => Date.parse(shift.startsAt) > Date.now()
function actionFor(shift: Shift) {
  if (auth.isManager) return 'Edit shift'
  if (shift.employeeId === null || !isUpcoming(shift)) return undefined
  return shift.employeeId === auth.me?.id ? 'Swap shift' : 'Ask to trade for shift'
}

type Dialog = { kind: 'swap'; shift: Shift } | { kind: 'edit'; shift: Shift | null; date: string; employeeId: number | null }
const dialog = ref<Dialog | null>(null)
function open(shift: Shift) {
  dialog.value = auth.isManager
    ? { kind: 'edit', shift, date: localDate(shift.startsAt, tz.value), employeeId: shift.employeeId }
    : { kind: 'swap', shift }
}
const add = (date: string, employeeId: number | null) => (dialog.value = { kind: 'edit', shift: null, date, employeeId })

function saved(message: string) {
  dialog.value = null
  toast.show(message)
  void run({ quiet: true })
}

const dayRows = computed(() => rows.value
  .map((row) => ({ ...row, shifts: shiftsAt(row.id, day.value), leave: leaveAt(row.id, day.value) }))
  .filter((row) => row.shifts.length > 0 || row.leave))
</script>

<template>
  <div class="mb-5 flex flex-wrap items-center gap-x-6 gap-y-3">
    <h1 class="text-2xl font-bold tracking-tight">
      Week {{ weekNumber(monday) }}
      <span class="block text-base font-normal tracking-normal text-muted sm:ml-2 sm:inline">{{ formatDate(monday, { day: 'numeric', month: 'short' }) }} – {{ formatDate(days[6]!, { day: 'numeric', month: 'short', year: 'numeric' }) }}</span>
    </h1>
    <div class="ml-auto flex gap-2">
      <button type="button" class="btn-quiet !px-3" aria-label="Previous week" @click="goTo(addDays(monday, -7))">
        <svg class="size-5" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M15 6l-6 6 6 6" /></svg>
      </button>
      <button type="button" class="btn-quiet" :disabled="monday === weekStart(today)" @click="goTo(weekStart(today))">This week</button>
      <button type="button" class="btn-quiet !px-3" aria-label="Next week" @click="goTo(addDays(monday, 7))">
        <svg class="size-5" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M9 6l6 6-6 6" /></svg>
      </button>
    </div>
  </div>

  <LoadState :state="state" :error="error" what="the schedule" @retry="run()">
    <p v-if="shifts.length === 0" class="card mb-4 p-5 text-muted">
      No shifts are planned for this week{{ auth.isManager ? '. Add one from any empty day.' : ' yet.' }}
    </p>

    <div v-if="wide && (shifts.length > 0 || auth.isManager)" class="card overflow-x-auto">
      <table class="w-full min-w-[60rem] table-fixed border-collapse">
        <caption class="sr-only">Schedule for week {{ weekNumber(monday) }}</caption>
        <thead>
          <tr class="border-b border-line">
            <th scope="col" class="w-40 px-4 py-3 text-left text-sm font-semibold text-muted">Person</th>
            <th v-for="d in days" :key="d" scope="col" class="px-2 py-3 text-left text-sm font-semibold" :class="d === today ? 'bg-pine-50 text-pine-700' : 'text-muted'" :aria-current="d === today ? 'date' : undefined">
              {{ formatDate(d) }}
            </th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="row in rows" :key="row.id ?? 'open'" class="border-b border-line last:border-0">
            <th scope="row" class="px-4 py-3 text-left align-top font-semibold">{{ row.name }}<span v-if="row.isMe" class="block text-sm font-normal text-muted">You</span></th>
            <td v-for="d in days" :key="d" class="group h-20 p-1 align-top" :class="d === today && 'bg-pine-50'">
              <div class="grid gap-1">
                <ShiftBlock v-for="s in shiftsAt(row.id, d)" :key="s.id" :shift="s" :time-zone="tz" :who="row.isMe ? 'You' : row.name" :action="actionFor(s)" :in-swap="inSwap.has(s.id)" @open="open(s)" />
                <p v-if="leaveAt(row.id, d)" class="rounded-lg border border-line px-2.5 py-2 text-sm text-muted">{{ leaveAt(row.id, d)!.type }} leave</p>
                <button
                  v-if="auth.isManager && shiftsAt(row.id, d).length === 0 && !leaveAt(row.id, d)"
                  type="button"
                  class="grid h-16 place-items-center rounded-lg text-xl text-field/50 group-hover:text-muted hover:bg-pine-100 focus-visible:text-muted"
                  :aria-label="`Add shift: ${row.name}, ${formatDate(d)}`"
                  @click="add(d, row.id)"
                >+</button>
              </div>
            </td>
          </tr>
        </tbody>
      </table>
    </div>

    <template v-else-if="!wide">
      <div class="mb-4 grid grid-cols-7 gap-1" role="group" aria-label="Day">
        <button
          v-for="d in days" :key="d" type="button" :aria-pressed="d === day" :aria-label="formatDate(d, { weekday: 'long', day: 'numeric', month: 'long' })"
          class="rounded-lg border py-2 text-center text-sm leading-tight" :class="d === day ? 'border-pine-700 bg-pine-700 font-semibold text-white' : d === today ? 'border-pine-600 bg-white' : 'border-line bg-white'"
          @click="day = d"
        >
          {{ formatDate(d, { weekday: 'short' }) }}<span class="block text-lg font-bold">{{ Number(d.slice(8)) }}</span>
        </button>
      </div>
      <ul v-if="dayRows.length" class="card divide-y divide-line">
        <li v-for="row in dayRows" :key="row.id ?? 'open'" class="grid grid-cols-[7.5rem_1fr] items-start gap-3 p-3">
          <p class="pt-1.5 font-semibold">{{ row.name }}<span v-if="row.isMe" class="block text-sm font-normal text-muted">You</span></p>
          <div class="grid gap-2">
            <ShiftBlock v-for="s in row.shifts" :key="s.id" :shift="s" :time-zone="tz" :who="row.isMe ? 'You' : row.name" :action="actionFor(s)" :in-swap="inSwap.has(s.id)" @open="open(s)" />
            <p v-if="row.leave" class="rounded-lg border border-line px-2.5 py-2 text-sm text-muted">{{ row.leave.type }} leave</p>
          </div>
        </li>
      </ul>
      <p v-else-if="shifts.length" class="card p-5 text-muted">Nobody is scheduled on this day.</p>
      <button v-if="auth.isManager" type="button" class="btn-primary mt-4 w-full" @click="add(day, null)">Add shift</button>
    </template>

    <p class="mt-4 text-sm text-muted">
      {{ auth.isManager ? 'Pick a shift to edit it.' : 'Pick one of your shifts to give it away or trade it, or a colleague\'s shift to ask for it.' }}
      Times are for {{ tz.split('/')[1] }}.
    </p>
  </LoadState>

  <SwapDialog v-if="dialog?.kind === 'swap'" :shift="dialog.shift" @close="dialog = null" @saved="saved" />
  <ShiftDialog
    v-else-if="dialog?.kind === 'edit'"
    :shift="dialog.shift" :date="dialog.date" :employee-id="dialog.employeeId"
    :can-swap="dialog.shift !== null && dialog.shift.employeeId === auth.me?.id && isUpcoming(dialog.shift)"
    @close="dialog = null" @saved="saved" @swap="dialog = { kind: 'swap', shift: dialog.shift! }"
  />
</template>
