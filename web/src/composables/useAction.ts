import { ApiError } from '@/api/client'
import type { Violation } from '@/api/types'
import { ref } from 'vue'

/** Runs one user action at a time and keeps what went wrong, including every broken rule. */
export function useAction() {
  const busy = ref(false)
  const error = ref('')
  const violations = ref<Violation[]>([])

  /** Resolves to true if it worked. */
  async function run(action: () => Promise<unknown>): Promise<boolean> {
    if (busy.value) return false
    busy.value = true
    error.value = ''
    violations.value = []
    try {
      await action()
      return true
    } catch (e) {
      error.value = e instanceof Error ? e.message : 'Something went wrong.'
      if (e instanceof ApiError) violations.value = e.violations
      return false
    } finally {
      busy.value = false
    }
  }

  return { busy, error, violations, run }
}
