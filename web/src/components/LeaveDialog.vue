<script setup lang="ts">
import { api } from '@/api/client'
import type { LeaveType } from '@/api/types'
import { useAction } from '@/composables/useAction'
import { addDays, localDate } from '@/lib/time'
import { useAuth } from '@/stores/auth'
import { computed, ref, watch } from 'vue'
import BaseDialog from './BaseDialog.vue'
import ProblemBox from './ProblemBox.vue'

const emit = defineEmits<{ close: []; saved: [message: string] }>()
const auth = useAuth()
const { busy, error, violations, run } = useAction()

const today = localDate(new Date(), auth.timeZone)
const type = ref<LeaveType>('Annual')
const from = ref('')
const to = ref('')
watch(from, (value) => { if (to.value < value) to.value = value })

/** The balance is spent on Mondays to Fridays, so the count here does the same. */
const weekdays = computed(() => {
  if (!from.value || !to.value || to.value < from.value) return 0
  let count = 0
  for (let day = from.value; day <= to.value && count <= 366; day = addDays(day, 1)) {
    const weekday = new Date(`${day}T00:00Z`).getUTCDay()
    if (weekday !== 0 && weekday !== 6) count++
  }
  return count
})

async function send() {
  if (await run(() => api.requestLeave(from.value, to.value, type.value))) emit('saved', 'Leave requested')
}
</script>

<template>
  <BaseDialog title="Request leave" @close="emit('close')">
    <form class="grid gap-4" @submit.prevent="send">
      <div>
        <label class="label" for="leave-type">Type</label>
        <select id="leave-type" v-model="type" class="field">
          <option value="Annual">Annual leave</option>
          <option value="Sick">Sick leave</option>
          <option value="Parental">Parental leave</option>
          <option value="Unpaid">Unpaid leave</option>
        </select>
      </div>
      <div class="grid gap-4 sm:grid-cols-2">
        <div>
          <label class="label" for="leave-from">First day</label>
          <input id="leave-from" v-model="from" type="date" required :min="type === 'Sick' ? undefined : today" class="field" />
        </div>
        <div>
          <label class="label" for="leave-to">Last day</label>
          <input id="leave-to" v-model="to" type="date" required :min="from || undefined" class="field" />
        </div>
      </div>
      <p v-if="type === 'Annual'" class="text-sm text-muted" aria-live="polite">
        {{ weekdays ? `Uses ${weekdays} ${weekdays === 1 ? 'day' : 'days'} of your balance.` : 'Only Mondays to Fridays come off your balance.' }}
      </p>
      <ProblemBox v-if="error" alert :title="error" :violations="violations" />
      <button class="btn-primary justify-self-start" :disabled="busy">Send request</button>
    </form>
  </BaseDialog>
</template>
