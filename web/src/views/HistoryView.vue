<script setup lang="ts">
import { api } from '@/api/client'
import type { AuditPage } from '@/api/types'
import LoadState from '@/components/LoadState.vue'
import { useLoad } from '@/composables/useLoad'
import { formatInstant } from '@/lib/time'
import { useAuth } from '@/stores/auth'
import { computed, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'

const auth = useAuth()
const route = useRoute()
const router = useRouter()

const page = computed(() => Math.max(1, Math.floor(Number(route.query.page)) || 1))
const data = ref<AuditPage | null>(null)
const { state, error, run } = useLoad(async () => {
  const wanted = page.value
  const loaded = await api.audit(wanted)
  if (wanted === page.value) data.value = loaded
})
watch(page, () => run(), { immediate: true })

const pages = computed(() => Math.max(1, Math.ceil((data.value?.total ?? 0) / (data.value?.pageSize ?? 1))))
</script>

<template>
  <h1 class="mb-5 text-2xl font-bold tracking-tight">History</h1>
  <LoadState :state="state" :error="error" what="the history" @retry="run()">
    <p v-if="!data?.items.length" class="card p-6 text-muted">No changes {{ page > 1 ? 'on this page' : 'yet. Every shift, leave and swap change ends up here' }}.</p>
    <template v-else>
      <ol class="card divide-y divide-line">
        <li v-for="entry in data.items" :key="entry.id" class="grid gap-x-6 gap-y-1 p-4 sm:grid-cols-[9rem_1fr]">
          <time :datetime="entry.createdAt" class="text-sm text-muted sm:pt-0.5">{{ formatInstant(entry.createdAt, auth.timeZone) }}</time>
          <div class="min-w-0">
            <p class="break-words"><span class="font-semibold">{{ entry.actor }}</span><span class="text-muted">: </span>{{ entry.details.summary ?? entry.action }}</p>
            <p v-if="entry.details.comment" class="mt-0.5 break-words text-muted">“{{ entry.details.comment }}”</p>
          </div>
        </li>
      </ol>
    </template>
    <nav v-if="pages > 1" aria-label="Pages" class="mt-4 flex items-center gap-4">
      <button type="button" class="btn-quiet" :disabled="page <= 1" @click="router.push({ query: { page: page - 1 } })">Newer</button>
      <p class="text-muted">Page {{ page }} of {{ pages }}</p>
      <button type="button" class="btn-quiet" :disabled="page >= pages" @click="router.push({ query: { page: page + 1 } })">Older</button>
    </nav>
  </LoadState>
</template>
