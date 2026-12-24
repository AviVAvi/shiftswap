<script setup lang="ts">
import type { Swap } from '@/api/types'
import { formatShift } from '@/lib/time'
import { useAuth } from '@/stores/auth'
import { computed } from 'vue'

const props = defineProps<{ swap: Swap }>()
const auth = useAuth()

const name = (person: { id: number; name: string }) => (person.id === auth.me?.id ? 'You' : person.name)
const rows = computed(() => [
  { shift: props.swap.offeredShift, from: name(props.swap.requester), to: name(props.swap.colleague) },
  ...(props.swap.returnShift ? [{ shift: props.swap.returnShift, from: name(props.swap.colleague), to: name(props.swap.requester) }] : []),
])
</script>

<template>
  <ul class="grid gap-2">
    <li v-for="row in rows" :key="row.shift.id">
      <span class="font-semibold">{{ formatShift(row.shift, auth.timeZone) }}</span>
      <span class="text-muted">, {{ row.shift.position }}</span>
      <span class="block text-muted">{{ row.from }} <span aria-hidden="true">→</span><span class="sr-only">to</span> {{ row.to }}</span>
    </li>
  </ul>
</template>
