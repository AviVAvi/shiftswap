import { api } from '@/api/client'
import type { Leave, Swap } from '@/api/types'
import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import { useAuth } from './auth'

/** Leave and swap requests, shared by the schedule, the request pages and the counts in the menu. */
export const useRequests = defineStore('requests', () => {
  const auth = useAuth()
  const leave = ref<Leave[]>([])
  const swaps = ref<Swap[]>([])

  const myId = computed(() => auth.me?.id)
  const toAnswer = computed(() => swaps.value.filter((s) => s.status === 'Pending' && s.colleague.id === myId.value))
  const mySwaps = computed(() => swaps.value.filter((s) => (s.requester.id === myId.value || s.colleague.id === myId.value) && !toAnswer.value.includes(s)))
  const myLeave = computed(() => leave.value.filter((l) => l.employee.id === myId.value))

  const leaveToDecide = computed(() => (auth.isManager ? leave.value.filter((l) => l.status === 'Pending') : []))
  const swapsToDecide = computed(() => (auth.isManager ? swaps.value.filter((s) => s.status === 'Accepted') : []))

  async function load() {
    const [l, s] = await Promise.all([api.leave(), api.swaps()])
    leave.value = l
    swaps.value = s
  }

  function clear() {
    leave.value = []
    swaps.value = []
  }

  return { leave, swaps, toAnswer, mySwaps, myLeave, leaveToDecide, swapsToDecide, load, clear }
})
