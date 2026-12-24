<script setup lang="ts">
import { api } from '@/api/client'
import type { Shift } from '@/api/types'
import { useAction } from '@/composables/useAction'
import { addDays, localDate, localTime, toInstant } from '@/lib/time'
import { useAuth } from '@/stores/auth'
import { computed, reactive, ref } from 'vue'
import BaseDialog from './BaseDialog.vue'
import ProblemBox from './ProblemBox.vue'

const props = defineProps<{ shift: Shift | null; date: string; employeeId: number | null; canSwap: boolean }>()
const emit = defineEmits<{ close: []; saved: [message: string]; swap: [] }>()

const auth = useAuth()
const { busy, error, violations, run } = useAction()
const tz = auth.timeZone

const form = reactive({
  employeeId: props.shift ? props.shift.employeeId : props.employeeId,
  date: props.shift ? localDate(props.shift.startsAt, tz) : props.date,
  start: props.shift ? localTime(props.shift.startsAt, tz) : '08:00',
  end: props.shift ? localTime(props.shift.endsAt, tz) : '16:00',
  position: props.shift?.position ?? 'Barista',
})
const overnight = computed(() => form.end <= form.start)
const confirming = ref(false)

async function save() {
  const input = {
    employeeId: form.employeeId,
    startsAt: toInstant(form.date, form.start, tz),
    endsAt: toInstant(overnight.value ? addDays(form.date, 1) : form.date, form.end, tz),
    position: form.position,
  }
  if (await run(() => (props.shift ? api.updateShift(props.shift.id, input) : api.createShift(input))))
    emit('saved', props.shift ? 'Shift saved' : 'Shift created')
}

async function remove() {
  if (!confirming.value) {
    confirming.value = true
    return
  }
  if (await run(() => api.deleteShift(props.shift!.id))) emit('saved', 'Shift deleted')
}
</script>

<template>
  <BaseDialog :title="shift ? 'Edit shift' : 'New shift'" @close="emit('close')">
    <form class="grid gap-4" @submit.prevent="save">
      <div>
        <label class="label" for="shift-person">Person</label>
        <select id="shift-person" v-model="form.employeeId" class="field">
          <option :value="null">Nobody yet (open shift)</option>
          <option v-for="e in auth.employees" :key="e.id" :value="e.id">{{ e.name }}</option>
        </select>
      </div>
      <div>
        <label class="label" for="shift-date">Date</label>
        <input id="shift-date" v-model="form.date" type="date" required class="field" />
      </div>
      <div class="grid grid-cols-2 gap-4">
        <div>
          <label class="label" for="shift-start">Starts</label>
          <input id="shift-start" v-model="form.start" type="time" required class="field" />
        </div>
        <div>
          <label class="label" for="shift-end">Ends</label>
          <input id="shift-end" v-model="form.end" type="time" required class="field" :aria-describedby="overnight ? 'shift-overnight' : undefined" />
        </div>
      </div>
      <p v-if="overnight" id="shift-overnight" class="-mt-2 text-sm text-muted">Ends the next day.</p>
      <div>
        <label class="label" for="shift-position">Position</label>
        <input id="shift-position" v-model="form.position" list="positions" required maxlength="40" class="field" />
        <datalist id="positions">
          <option v-for="p in ['Barista', 'Kitchen', 'Counter', 'Baker', 'Shift lead']" :key="p" :value="p" />
        </datalist>
      </div>

      <ProblemBox v-if="error" alert :title="error" :violations="violations" />
      <p v-if="shift && confirming" role="alert" class="text-sm font-medium">Open swap requests for this shift are cancelled too. Press Delete again to go ahead.</p>

      <div class="flex flex-wrap gap-3">
        <button class="btn-primary" :disabled="busy">{{ shift ? 'Save shift' : 'Create shift' }}</button>
        <button v-if="canSwap" type="button" class="btn-quiet" @click="emit('swap')">Ask to swap</button>
        <button v-if="shift" type="button" class="btn-danger ml-auto" :disabled="busy" @click="remove">Delete</button>
      </div>
    </form>
  </BaseDialog>
</template>
