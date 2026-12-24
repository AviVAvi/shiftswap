<script setup lang="ts">
import { onMounted, useId, useTemplateRef } from 'vue'

defineProps<{ title: string }>()
const emit = defineEmits<{ close: [] }>()

// The native dialog traps focus, closes on Escape and gives focus back when it closes.
const dialog = useTemplateRef<HTMLDialogElement>('dialog')
const titleId = useId()
onMounted(() => dialog.value?.showModal())
</script>

<template>
  <dialog
    ref="dialog"
    :aria-labelledby="titleId"
    class="m-auto max-h-[calc(100dvh-2rem)] w-[min(30rem,calc(100vw-2rem))] overflow-y-auto rounded-2xl bg-white p-0 text-ink shadow-2xl"
    @close="emit('close')"
    @click.self="dialog?.close()"
  >
    <div class="p-5 sm:p-6">
      <div class="mb-5 flex items-start justify-between gap-4">
        <h2 :id="titleId" class="text-xl font-bold">{{ title }}</h2>
        <button type="button" class="-mt-1.5 -mr-1.5 grid size-11 shrink-0 place-items-center rounded-lg text-muted hover:bg-pine-50" aria-label="Close" @click="dialog?.close()">
          <svg class="size-5" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><path d="M6 6l12 12M18 6L6 18" /></svg>
        </button>
      </div>
      <slot />
    </div>
  </dialog>
</template>
