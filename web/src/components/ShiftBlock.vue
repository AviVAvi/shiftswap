<script setup lang="ts">
import type { Shift } from '@/api/types'
import { formatHours, formatShift, localTime } from '@/lib/time'
import { computed } from 'vue'

const props = defineProps<{ shift: Shift; timeZone: string; who: string; action?: string; inSwap?: boolean }>()
defineEmits<{ open: [] }>()

const colours: Record<string, string> = {
  Barista: 'bg-pos-green', Kitchen: 'bg-pos-ochre', Counter: 'bg-pos-blue', 'Shift lead': 'bg-pos-plum', Baker: 'bg-pos-clay',
}
const colour = computed(() => (props.shift.employeeId === null ? 'border-2 border-dashed border-field bg-white' : (colours[props.shift.position] ?? 'bg-pine-50')))

// Shows where in the day the shift falls, so early and late shifts can be told apart without reading.
const bar = computed(() => {
  const minutes = (time: string) => Number(time.slice(0, 2)) * 60 + Number(time.slice(3))
  const start = minutes(localTime(props.shift.startsAt, props.timeZone))
  const length = (Date.parse(props.shift.endsAt) - Date.parse(props.shift.startsAt)) / 60_000
  const day = 24 * 60
  return { left: `${(start / day) * 100}%`, width: `${(Math.min(length, day - start) / day) * 100}%` }
})

const description = computed(() =>
  `${props.who}, ${props.shift.position}, ${formatShift(props.shift, props.timeZone)}${props.inSwap ? ', swap requested' : ''}`)
</script>

<template>
  <component
    :is="action ? 'button' : 'div'"
    :type="action ? 'button' : undefined"
    :aria-label="action ? `${action}: ${description}` : undefined"
    class="block w-full rounded-lg px-2.5 pt-2 pb-2.5 text-left text-sm leading-snug"
    :class="[colour, action && 'transition-shadow hover:shadow-[0_0_0_2px_var(--color-pine-600)]']"
    @click="action && $emit('open')"
  >
    <span class="block font-bold">{{ formatHours(shift, timeZone) }}</span>
    <span class="block">{{ shift.position }}</span>
    <span v-if="inSwap" class="mt-1 block font-semibold text-wait">Swap requested</span>
    <span class="relative mt-2 block h-1 overflow-hidden rounded-full bg-ink/12" aria-hidden="true">
      <span class="absolute inset-y-0 rounded-full bg-ink/65" :style="bar" />
    </span>
  </component>
</template>
