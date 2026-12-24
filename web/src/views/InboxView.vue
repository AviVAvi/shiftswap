<script setup lang="ts">
import { api } from '@/api/client'
import DecisionCard from '@/components/DecisionCard.vue'
import LoadState from '@/components/LoadState.vue'
import SwapSummary from '@/components/SwapSummary.vue'
import { useLoad } from '@/composables/useLoad'
import { formatRange } from '@/lib/time'
import { useAuth } from '@/stores/auth'
import { useRequests } from '@/stores/requests'
import { useToast } from '@/stores/toast'
import { computed, onMounted } from 'vue'

const auth = useAuth()
const requests = useRequests()
const toast = useToast()

const { state, error, run: load } = useLoad(() => requests.load())
onMounted(() => load())

const waiting = computed(() => requests.swaps.filter((s) => s.status === 'Pending'))
const isMe = (person: { id: number }) => person.id === auth.me!.id

function decided(what: string, decision: 'approve' | 'reject') {
  toast.show(`${what} ${decision === 'approve' ? 'approved' : 'rejected'}`)
  // Approving one request can make another one break a rule, so check them all again.
  void load({ quiet: true })
}
</script>

<template>
  <h1 class="mb-5 text-2xl font-bold tracking-tight">Inbox</h1>

  <LoadState :state="state" :error="error" what="the inbox" @retry="load()">
    <p v-if="!requests.swapsToDecide.length && !requests.leaveToDecide.length" class="card p-6 text-muted">Nothing to decide right now. New requests show up here once they need you.</p>

    <section v-if="requests.swapsToDecide.length" class="mb-8" aria-labelledby="inbox-swaps">
      <h2 id="inbox-swaps" class="mb-3 text-lg font-bold">Swaps</h2>
      <div class="grid gap-4 lg:grid-cols-2">
        <DecisionCard
          v-for="swap in requests.swapsToDecide" :key="swap.id"
          :title="`${swap.requester.name} and ${swap.colleague.name}`"
          :violations="swap.violations ?? []" :own-request="isMe(swap.requester) || isMe(swap.colleague)"
          :decide="(decision, comment) => api.decideSwap(swap.id, decision, comment)"
          @decided="decided('Swap', $event)" @failed="load({ quiet: true })"
        >
          <SwapSummary :swap="swap" />
        </DecisionCard>
      </div>
    </section>

    <section v-if="requests.leaveToDecide.length" class="mb-8" aria-labelledby="inbox-leave">
      <h2 id="inbox-leave" class="mb-3 text-lg font-bold">Leave</h2>
      <div class="grid gap-4 lg:grid-cols-2">
        <DecisionCard
          v-for="leave in requests.leaveToDecide" :key="leave.id"
          :title="leave.employee.name" :violations="leave.violations ?? []" :own-request="isMe(leave.employee)"
          :decide="(decision, comment) => api.decideLeave(leave.id, decision, comment)"
          @decided="decided('Leave', $event)" @failed="load({ quiet: true })"
        >
          <p><span class="font-semibold">{{ formatRange(leave.fromDate, leave.toDate) }}</span><span class="block text-muted">{{ leave.type }} leave</span></p>
        </DecisionCard>
      </div>
    </section>

    <section v-if="waiting.length" aria-labelledby="inbox-waiting">
      <h2 id="inbox-waiting" class="mb-3 text-lg font-bold">Waiting for a colleague to answer</h2>
      <ul class="card divide-y divide-line">
        <li v-for="swap in waiting" :key="swap.id" class="p-4"><SwapSummary :swap="swap" /></li>
      </ul>
    </section>
  </LoadState>
</template>
