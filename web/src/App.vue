<script setup lang="ts">
import AppHeader from '@/components/AppHeader.vue'
import { useAuth } from '@/stores/auth'
import { useRequests } from '@/stores/requests'
import { useToast } from '@/stores/toast'
import { watch } from 'vue'

const auth = useAuth()
const requests = useRequests()
const toast = useToast()

// Fills the counts in the menu. Pages load it again themselves and show their own errors.
watch(() => auth.me?.id, (id) => { if (id) requests.load().catch(() => {}) }, { immediate: true })
</script>

<template>
  <template v-if="auth.me">
    <a href="#main" class="btn-primary fixed top-2 left-2 z-50 -translate-y-20 focus:translate-y-0">Skip to content</a>
    <AppHeader />
    <main id="main" tabindex="-1" class="mx-auto max-w-7xl px-4 pt-6 pb-28 outline-none sm:px-6 md:pb-12">
      <RouterView />
    </main>
  </template>
  <RouterView v-else />

  <div role="status" class="pointer-events-none fixed inset-x-4 bottom-24 z-40 flex justify-center md:bottom-6">
    <p v-if="toast.message" class="rounded-lg bg-pine-950 px-4 py-3 font-medium text-white shadow-lg">{{ toast.message }}</p>
  </div>
</template>
