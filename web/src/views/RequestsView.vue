<script setup lang="ts">
import { api } from '@/api/client'
import LeaveDialog from '@/components/LeaveDialog.vue'
import LoadState from '@/components/LoadState.vue'
import ProblemBox from '@/components/ProblemBox.vue'
import StatusBadge from '@/components/StatusBadge.vue'
import SwapSummary from '@/components/SwapSummary.vue'
import { useAction } from '@/composables/useAction'
import { useLoad } from '@/composables/useLoad'
import { formatRange } from '@/lib/time'
import { useAuth } from '@/stores/auth'
import { useRequests } from '@/stores/requests'
import { useToast } from '@/stores/toast'
import { computed, onMounted, ref } from 'vue'

const auth = useAuth()
const requests = useRequests()
const toast = useToast()
const asking = ref(false)

const { state, error, run: load } = useLoad(async () => {
  await Promise.all([requests.load(), auth.refresh()])
})
onMounted(() => load())

const action = useAction()
async function act(call: () => Promise<unknown>, message: string) {
  if (await action.run(call)) toast.show(message)
  void load({ quiet: true })
}

function requested(message: string) {
  asking.value = false
  toast.show(message)
  void load({ quiet: true })
}

// Next year only matters once something is booked there.
const balances = computed(() => auth.me!.leaveBalances.filter((b, i) => i === 0 || b.used > 0 || b.pending > 0))
</script>

<template>
  <div class="mb-5 flex flex-wrap items-center justify-between gap-3">
    <h1 class="text-2xl font-bold tracking-tight">My requests</h1>
    <button type="button" class="btn-primary" @click="asking = true">Request leave</button>
  </div>

  <LoadState :state="state" :error="error" what="your requests" @retry="load()">
    <ProblemBox v-if="action.error.value" alert class="mb-5" :title="action.error.value" />

    <section v-if="requests.toAnswer.length" class="mb-8" aria-labelledby="answer">
      <h2 id="answer" class="mb-3 text-lg font-bold">Waiting for your answer</h2>
      <ul class="grid gap-3 md:grid-cols-2">
        <li v-for="swap in requests.toAnswer" :key="swap.id" class="card grid content-start gap-4 p-5">
          <p class="font-bold">{{ swap.requester.name }} {{ swap.returnShift ? 'wants to trade shifts with you' : 'asks you to take a shift' }}</p>
          <SwapSummary :swap="swap" />
          <div class="flex gap-3">
            <button type="button" class="btn-primary" :disabled="action.busy.value" @click="act(() => api.answerSwap(swap.id, 'accept'), 'Accepted. A manager decides next.')">Accept</button>
            <button type="button" class="btn-quiet" :disabled="action.busy.value" @click="act(() => api.answerSwap(swap.id, 'decline'), 'Request declined')">Decline</button>
          </div>
        </li>
      </ul>
    </section>

    <section class="mb-8" aria-labelledby="balance">
      <h2 id="balance" class="mb-3 text-lg font-bold">Annual leave</h2>
      <div class="grid gap-3 md:grid-cols-2">
        <div v-for="b in balances" :key="b.year" class="card p-5">
          <p><span class="text-4xl font-bold">{{ b.remaining }}</span> of {{ b.allowance }} days left in {{ b.year }}</p>
          <div class="mt-3 flex h-2.5 overflow-hidden rounded-full bg-pine-100" aria-hidden="true">
            <span class="bg-pine-700" :style="{ width: `${(b.used / b.allowance) * 100}%` }" />
            <span class="bg-lamp" :style="{ width: `${(b.pending / b.allowance) * 100}%` }" />
          </div>
          <p class="mt-2 text-sm text-muted">{{ b.used }} approved, {{ b.pending }} waiting for a decision</p>
        </div>
      </div>
    </section>

    <div class="grid gap-8 lg:grid-cols-2">
      <section aria-labelledby="swaps">
        <h2 id="swaps" class="mb-3 text-lg font-bold">Swaps</h2>
        <ul v-if="requests.mySwaps.length" class="card divide-y divide-line">
          <li v-for="swap in requests.mySwaps" :key="swap.id" class="grid gap-3 p-4">
            <div class="flex flex-wrap items-start justify-between gap-2"><SwapSummary :swap="swap" /><StatusBadge kind="swap" :status="swap.status" /></div>
            <p v-if="swap.comment" class="text-muted">{{ swap.decidedBy ? `${swap.decidedBy}: ` : '' }}{{ swap.comment }}</p>
            <button v-if="swap.requester.id === auth.me!.id && (swap.status === 'Pending' || swap.status === 'Accepted')" type="button" class="btn-quiet justify-self-start" :disabled="action.busy.value" @click="act(() => api.answerSwap(swap.id, 'cancel'), 'Swap request cancelled')">Cancel request</button>
          </li>
        </ul>
        <p v-else class="card p-5 text-muted">No swaps yet. Pick one of your shifts in the <RouterLink to="/" class="font-semibold text-pine-700 underline">schedule</RouterLink> to ask a colleague.</p>
      </section>

      <section aria-labelledby="leave">
        <h2 id="leave" class="mb-3 text-lg font-bold">Leave</h2>
        <ul v-if="requests.myLeave.length" class="card divide-y divide-line">
          <li v-for="leave in requests.myLeave" :key="leave.id" class="grid gap-3 p-4">
            <div class="flex flex-wrap items-start justify-between gap-2">
              <p><span class="font-semibold">{{ formatRange(leave.fromDate, leave.toDate) }}</span><span class="block text-muted">{{ leave.type }} leave</span></p>
              <StatusBadge kind="leave" :status="leave.status" />
            </div>
            <p v-if="leave.comment" class="text-muted">{{ leave.decidedBy }}: {{ leave.comment }}</p>
            <button v-if="leave.status === 'Pending'" type="button" class="btn-quiet justify-self-start" :disabled="action.busy.value" @click="act(() => api.cancelLeave(leave.id), 'Leave request cancelled')">Cancel request</button>
          </li>
        </ul>
        <p v-else class="card p-5 text-muted">You haven't asked for any leave.</p>
      </section>
    </div>
  </LoadState>

  <LeaveDialog v-if="asking" @close="asking = false" @saved="requested" />
</template>
