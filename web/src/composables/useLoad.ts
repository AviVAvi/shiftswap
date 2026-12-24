import { ref } from 'vue'

/**
 * Tracks loading and errors for one piece of data. Only the first load shows a loading state, so
 * refreshing after an action doesn't make the page flash. If calls overlap, only the last one counts.
 */
export function useLoad(load: () => Promise<void>) {
  const state = ref<'loading' | 'ready' | 'error'>('loading')
  const error = ref('')
  let latest = 0

  async function run({ quiet = false } = {}) {
    const call = ++latest
    if (!quiet) state.value = 'loading'
    try {
      await load()
      if (call === latest) state.value = 'ready'
    } catch (e) {
      if (call !== latest) return
      error.value = e instanceof Error ? e.message : 'Something went wrong.'
      state.value = 'error'
    }
  }

  return { state, error, run }
}
