<script setup lang="ts">
import { api } from '@/api/client'
import type { Shift } from '@/api/types'
import { useAction } from '@/composables/useAction'
import { useLoad } from '@/composables/useLoad'
import { addDays, formatShift, localDate } from '@/lib/time'
import { useAuth } from '@/stores/auth'
import { useRequests } from '@/stores/requests'
import { computed, onMounted, ref, watch } from 'vue'
import BaseDialog from './BaseDialog.vue'
import LoadState from './LoadState.vue'
import ProblemBox from './ProblemBox.vue'

/** The shift that was clicked: your own to offer it, or a colleague's to ask for it in return. */
const props = defineProps<{ shift: Shift }>()
const emit = defineEmits<{ close: []; saved: [message: string] }>()

const auth = useAuth()
const requests = useRequests()
const { busy, error, violations, run } = useAction()
const tz = auth.timeZone
const myId = auth.me!.id
const isMine = props.shift.employeeId === myId

const upcoming = ref<Shift[]>([])
const loading = useLoad(async () => {
  const today = localDate(new Date(), tz)
  const loaded = (await api.shifts(today, addDays(today, 35))).filter((s) => Date.parse(s.startsAt) > Date.now())
  upcoming.value = loaded.some((s) => s.id === props.shift.id) ? loaded : [...loaded, props.shift]
})
onMounted(loading.run)

const offeredId = ref<number | null>(isMine ? props.shift.id : null)
const colleagueId = ref<number | null>(isMine ? null : props.shift.employeeId)
const kind = ref<'cover' | 'trade'>(isMine ? 'cover' : 'trade')
const returnId = ref<number | null>(isMine ? null : props.shift.id)

const alreadyOffered = computed(() => new Set(requests.swaps
  .filter((s) => s.requester.id === myId && (s.status === 'Pending' || s.status === 'Accepted'))
  .map((s) => s.offeredShift.id)))
const mine = computed(() => upcoming.value.filter((s) => s.employeeId === myId && !alreadyOffered.value.has(s.id)))
const theirs = computed(() => upcoming.value.filter((s) => s.employeeId === colleagueId.value))
const colleagues = computed(() => auth.employees.filter((e) => e.id !== myId))
const colleagueName = computed(() => colleagues.value.find((c) => c.id === colleagueId.value)?.name.split(' ')[0] ?? 'your colleague')

watch(colleagueId, () => (returnId.value = null))

const label = (s: Shift) => `${formatShift(s, tz)}, ${s.position}`

async function send() {
  if (await run(() => api.requestSwap(colleagueId.value!, offeredId.value!, kind.value === 'trade' ? returnId.value : null)))
    emit('saved', `Request sent to ${colleagueName.value}`)
}
</script>

<template>
  <BaseDialog title="Ask a colleague" @close="emit('close')">
    <LoadState :state="loading.state.value" :error="loading.error.value" what="shifts" @retry="loading.run()">
      <p v-if="mine.length === 0" class="text-muted">You have no upcoming shifts to offer. Shifts you've already asked about can't be offered twice.</p>
      <p v-else-if="isMine && alreadyOffered.has(shift.id)" class="text-muted">
        You've already asked someone about this shift. <RouterLink to="/requests" class="font-semibold text-pine-700 underline">See your requests</RouterLink>
      </p>
      <form v-else class="grid gap-4" @submit.prevent="send">
        <div>
          <label class="label" for="swap-offered">Your shift</label>
          <select id="swap-offered" v-model="offeredId" required class="field">
            <option :value="null" disabled>Choose a shift</option>
            <option v-for="s in mine" :key="s.id" :value="s.id">{{ label(s) }}</option>
          </select>
        </div>
        <div>
          <label class="label" for="swap-colleague">Colleague</label>
          <select id="swap-colleague" v-model="colleagueId" required class="field">
            <option :value="null" disabled>Choose a colleague</option>
            <option v-for="c in colleagues" :key="c.id" :value="c.id">{{ c.name }}</option>
          </select>
        </div>
        <fieldset>
          <legend class="label">What are you asking?</legend>
          <div class="grid grid-cols-2 gap-3">
            <label
              v-for="option in [{ value: 'cover', text: 'Take my shift' }, { value: 'trade', text: 'Trade shifts' }] as const"
              :key="option.value"
              class="flex min-h-11 items-center gap-2.5 rounded-lg border border-field px-3 font-medium has-checked:border-pine-700 has-checked:bg-pine-50 has-focus-visible:outline-3 has-focus-visible:outline-pine-600"
            >
              <input v-model="kind" type="radio" name="kind" :value="option.value" class="size-4 accent-pine-700" />{{ option.text }}
            </label>
          </div>
        </fieldset>
        <div v-if="kind === 'trade'">
          <label class="label" for="swap-return">Shift you'd take in return</label>
          <select id="swap-return" v-model="returnId" required class="field" :disabled="!colleagueId || theirs.length === 0">
            <option :value="null" disabled>{{ !colleagueId ? 'Choose a colleague first' : theirs.length ? 'Choose a shift' : 'No upcoming shifts' }}</option>
            <option v-for="s in theirs" :key="s.id" :value="s.id">{{ label(s) }}</option>
          </select>
        </div>
        <ProblemBox v-if="error" alert :title="error" :violations="violations" />
        <p class="text-sm text-muted">If {{ colleagueName }} accepts, a manager still has to approve it.</p>
        <button class="btn-primary justify-self-start" :disabled="busy">Send request</button>
      </form>
    </LoadState>
  </BaseDialog>
</template>
