<script setup lang="ts">
import type { Violation } from '@/api/types'
import { useAction } from '@/composables/useAction'
import { ref, useId } from 'vue'
import ProblemBox from './ProblemBox.vue'

const props = defineProps<{
  title: string
  violations: Violation[]
  /** Set when this manager is part of the request, so someone else has to decide. */
  ownRequest: boolean
  decide: (decision: 'approve' | 'reject', comment: string) => Promise<unknown>
}>()
const emit = defineEmits<{ decided: [decision: 'approve' | 'reject']; failed: [] }>()

const { busy, error, violations: newViolations, run } = useAction()
const comment = ref('')
const id = useId()

async function submit(decision: 'approve' | 'reject') {
  if (await run(() => props.decide(decision, comment.value))) emit('decided', decision)
  else emit('failed') // the request may have changed since the page loaded
}
</script>

<template>
  <article class="card grid content-start gap-4 p-5" :aria-labelledby="`${id}-title`">
    <h3 :id="`${id}-title`" class="text-lg font-bold">{{ title }}</h3>
    <slot />

    <ProblemBox v-if="violations.length" title="Can't be approved as it is" :violations="violations" />
    <ProblemBox v-if="error" alert :title="error" :violations="violations.length ? [] : newViolations" />

    <p v-if="ownRequest" class="text-muted">You're part of this request, so another manager has to decide.</p>
    <template v-else>
      <div>
        <label class="label" :for="`${id}-comment`">Comment <span class="font-normal text-muted">(optional)</span></label>
        <input :id="`${id}-comment`" v-model="comment" maxlength="500" class="field" />
      </div>
      <div class="flex gap-3">
        <button type="button" class="btn-primary" :disabled="busy || violations.length > 0" @click="submit('approve')">Approve</button>
        <button type="button" class="btn-danger" :disabled="busy" @click="submit('reject')">Reject</button>
      </div>
    </template>
  </article>
</template>
