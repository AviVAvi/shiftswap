<script setup lang="ts">
defineProps<{ compact?: boolean }>()
</script>

<template>
  <span class="inline-flex items-center gap-2.5 text-lg font-bold tracking-tight text-white">
    <svg viewBox="0 0 24 16" class="h-4 w-6" aria-hidden="true">
      <rect width="15" height="6" rx="3" fill="var(--color-lamp)" />
      <rect x="9" y="10" width="15" height="6" rx="3" fill="#fff" />
    </svg>
    <span :class="compact && 'max-[420px]:sr-only'">ShiftSwap</span>
  </span>
</template>
