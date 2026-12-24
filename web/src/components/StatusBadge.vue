<script setup lang="ts">
import type { LeaveStatus, SwapStatus } from '@/api/types'
import { computed } from 'vue'

const props = defineProps<{ status: LeaveStatus | SwapStatus; kind: 'leave' | 'swap' }>()

const label = computed(() => {
  if (props.status === 'Pending') return props.kind === 'leave' ? 'Waiting for manager' : 'Waiting for colleague'
  if (props.status === 'Accepted') return 'Accepted, waiting for manager'
  return props.status
})
const colour = computed(() => {
  if (props.status === 'Approved') return 'bg-pine-100 text-pine-900'
  if (props.status === 'Pending' || props.status === 'Accepted') return 'bg-wait-bg text-wait'
  if (props.status === 'Rejected' || props.status === 'Declined') return 'bg-warn-bg text-warn'
  return 'bg-page text-muted'
})
</script>

<template>
  <span class="inline-block rounded-md px-2 py-0.5 text-sm font-semibold" :class="colour">{{ label }}</span>
</template>
