<script setup lang="ts">
import BrandMark from '@/components/BrandMark.vue'
import { useAction } from '@/composables/useAction'
import { useAuth } from '@/stores/auth'
import { ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'

const auth = useAuth()
const router = useRouter()
const route = useRoute()
const { busy, error, run } = useAction()

const email = ref('')
const password = ref('')

// Seeded demo accounts, public on purpose. They match DemoSeeder in the API.
const demo = { employee: 'elin@tallochkopp.example', manager: 'sofia@tallochkopp.example', password: 'Demo-2026!' }

async function signIn(withEmail: string, withPassword: string) {
  if (!(await run(() => auth.login(withEmail, withPassword)))) return
  const next = route.query.next
  // Only paths inside the app. '//other.site' would leave it.
  await router.push(typeof next === 'string' && /^\/(?!\/)/.test(next) ? next : '/')
}

const day = [
  { name: 'Elin', left: 27, width: 33, colour: 'bg-pos-green' },
  { name: 'Viktor', left: 42, width: 33, colour: 'bg-pos-blue' },
  { name: 'Oskar', left: 56, width: 34, colour: 'bg-pos-ochre' },
]
</script>

<template>
  <main class="grid min-h-dvh lg:grid-cols-[1.1fr_1fr]">
    <section class="flex flex-col justify-between gap-8 bg-pine-900 p-6 text-white sm:p-10 lg:p-14">
      <BrandMark />
      <div class="max-w-lg">
        <h1 class="text-3xl leading-tight font-bold tracking-tight sm:text-5xl">Swap a shift without breaking the schedule</h1>
        <p class="mt-4 max-w-md text-lg text-white/85">Ask a colleague, get a yes, and let your manager approve. Rest time, weekly hours and leave are checked for you.</p>
      </div>
      <div class="hidden max-w-lg gap-3 lg:grid" aria-hidden="true">
        <div v-for="row in day" :key="row.name" class="grid grid-cols-[4rem_1fr] items-center gap-3">
          <span class="text-white/75">{{ row.name }}</span>
          <span class="relative h-7 rounded-lg bg-white/8">
            <span class="absolute inset-y-0 rounded-lg" :class="row.colour" :style="{ left: `${row.left}%`, width: `${row.width}%` }" />
          </span>
        </div>
      </div>
    </section>

    <section class="grid content-center p-6 sm:p-10 lg:p-14">
      <div class="w-full max-w-sm">
        <h2 class="text-2xl font-bold">Try the demo</h2>
        <p class="mt-1 text-muted">Tall &amp; Kopp is an invented café chain with sample data.</p>
        <div class="mt-5 grid gap-3">
          <button type="button" class="btn-primary" :disabled="busy" @click="signIn(demo.employee, demo.password)">Try as employee</button>
          <button type="button" class="btn-quiet" :disabled="busy" @click="signIn(demo.manager, demo.password)">Try as manager</button>
        </div>

        <h2 class="mt-10 text-lg font-bold">Or sign in</h2>
        <form class="mt-4 grid gap-4" @submit.prevent="signIn(email, password)">
          <div>
            <label class="label" for="email">Email</label>
            <input id="email" v-model="email" type="email" autocomplete="username" required class="field" />
          </div>
          <div>
            <label class="label" for="password">Password</label>
            <input id="password" v-model="password" type="password" autocomplete="current-password" required class="field" />
          </div>
          <button class="btn-quiet" :disabled="busy">Sign in</button>
        </form>
        <p v-if="error" role="alert" class="mt-4 rounded-lg bg-warn-bg px-4 py-3 font-medium text-warn">{{ error }}</p>
      </div>
    </section>
  </main>
</template>
