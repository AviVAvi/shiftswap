<script setup lang="ts">
import type { Violation } from '@/api/types'

defineProps<{ title: string; violations?: Violation[]; alert?: boolean }>()
</script>

<template>
  <div :role="alert ? 'alert' : undefined" class="rounded-lg bg-warn-bg px-4 py-3 text-warn">
    <p class="font-semibold">{{ title }}</p>
    <ul v-if="violations?.length" class="mt-1.5 grid list-disc gap-1 pl-5 text-ink">
      <li v-for="(v, i) in violations" :key="i">{{ v.message }}</li>
    </ul>
  </div>
</template>
