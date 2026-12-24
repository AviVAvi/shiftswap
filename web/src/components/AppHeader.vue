<script setup lang="ts">
import { api } from '@/api/client'
import { useAuth } from '@/stores/auth'
import { useRequests } from '@/stores/requests'
import { computed } from 'vue'
import { useRouter } from 'vue-router'
import BrandMark from './BrandMark.vue'

const auth = useAuth()
const requests = useRequests()
const router = useRouter()

const links = computed(() => [
  { to: '/', label: 'Schedule', count: 0, icon: 'M4 6h16M4 12h10M4 18h13' },
  { to: '/requests', label: 'My requests', count: requests.toAnswer.length, icon: 'M7 8h12l-3-3M17 16H5l3 3' },
  ...(auth.isManager
    ? [
        { to: '/inbox', label: 'Inbox', count: requests.leaveToDecide.length + requests.swapsToDecide.length, icon: 'M4 13l3-8h10l3 8v6H4zM4 13h5l1 2h4l1-2h5' },
        { to: '/history', label: 'History', count: 0, icon: 'M12 7v5l3 2M4 12a8 8 0 1 0 3-6.2M4 4v4h4' },
      ]
    : []),
])

async function signOut() {
  await api.logout().catch(() => {})
  auth.clear()
  requests.clear()
  await router.push('/login')
}
</script>

<template>
  <header class="bg-pine-900 text-white">
    <div class="mx-auto flex h-16 max-w-7xl items-center gap-6 px-4 sm:px-6">
      <RouterLink to="/" class="outline-white"><BrandMark compact /></RouterLink>

      <nav
        aria-label="Main"
        class="fixed inset-x-0 bottom-0 z-30 flex border-t border-white/15 bg-pine-900 pb-[env(safe-area-inset-bottom)] md:static md:gap-1 md:border-0 md:pb-0"
      >
        <RouterLink
          v-for="link in links"
          :key="link.to"
          :to="link.to"
          class="relative flex flex-1 flex-col items-center gap-1 px-1 py-2.5 text-xs font-medium text-white/80 -outline-offset-3 outline-white hover:text-white md:flex-none md:flex-row md:gap-2 md:rounded-lg md:px-3 md:py-2 md:text-base"
          exact-active-class="font-semibold !text-white bg-white/12"
        >
          <svg class="size-5 md:hidden" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path :d="link.icon" /></svg>
          {{ link.label }}
          <span v-if="link.count" class="absolute top-1 left-1/2 ml-2 min-w-5 rounded-full bg-lamp px-1.5 text-center text-xs leading-5 font-bold text-pine-950 md:static md:ml-0">
            {{ link.count }}<span class="sr-only"> waiting</span>
          </span>
        </RouterLink>
      </nav>

      <div class="ml-auto flex items-center gap-4 text-right">
        <div class="min-w-0 leading-tight">
          <p class="truncate font-semibold">{{ auth.me!.name }}</p>
          <p class="truncate text-sm text-white/75">{{ auth.me!.team.name }}</p>
        </div>
        <button type="button" class="min-h-11 rounded-lg border border-white/30 px-3 text-sm font-semibold whitespace-nowrap outline-white hover:bg-white/10" @click="signOut">Sign out</button>
      </div>
    </div>
  </header>
</template>
