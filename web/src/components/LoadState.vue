<script setup lang="ts">
defineProps<{ state: 'loading' | 'ready' | 'error'; error: string; what: string }>()
defineEmits<{ retry: [] }>()
</script>

<template>
  <div v-if="state === 'loading'" role="status" class="card grid gap-3 p-5">
    <span class="sr-only">Loading {{ what }}…</span>
    <div v-for="n in 4" :key="n" class="h-12 animate-pulse rounded-lg bg-pine-50" />
  </div>
  <div v-else-if="state === 'error'" role="alert" class="card p-6">
    <p class="font-semibold">Couldn't load {{ what }}</p>
    <p class="mt-1 text-muted">{{ error }}</p>
    <button type="button" class="btn-quiet mt-4" @click="$emit('retry')">Try again</button>
  </div>
  <slot v-else />
</template>
