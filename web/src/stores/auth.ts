import { api, ApiError } from '@/api/client'
import type { Employee, Me } from '@/api/types'
import { defineStore } from 'pinia'
import { computed, ref } from 'vue'

export const useAuth = defineStore('auth', () => {
  const me = ref<Me | null>(null)
  const employees = ref<Employee[]>([])
  const checked = ref(false)

  const isManager = computed(() => me.value?.role === 'Manager')
  const timeZone = computed(() => me.value?.team.timeZone ?? 'Europe/Stockholm')

  /** Loads who is signed in, once. A 401 just means nobody is. */
  async function check() {
    if (checked.value) return
    try {
      await refresh()
    } catch (error) {
      if (!(error instanceof ApiError && error.status === 401)) throw error
    }
    checked.value = true
  }

  async function refresh() {
    const [person, team] = await Promise.all([api.me(), api.employees()])
    me.value = person
    employees.value = team
  }

  async function login(email: string, password: string) {
    await api.login(email, password)
    await refresh()
    checked.value = true
  }

  function clear() {
    me.value = null
    employees.value = []
  }

  return { me, employees, isManager, timeZone, check, refresh, login, clear }
})
