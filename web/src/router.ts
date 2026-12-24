import { whenSignedOut } from '@/api/client'
import { useAuth } from '@/stores/auth'
import { useRequests } from '@/stores/requests'
import { createRouter, createWebHistory } from 'vue-router'

declare module 'vue-router' {
  interface RouteMeta { title: string; public?: boolean; manager?: boolean }
}

export const router = createRouter({
  history: createWebHistory(),
  routes: [
    { path: '/login', name: 'login', component: () => import('@/views/LoginView.vue'), meta: { title: 'Sign in', public: true } },
    { path: '/', name: 'schedule', component: () => import('@/views/ScheduleView.vue'), meta: { title: 'Schedule' } },
    { path: '/requests', name: 'requests', component: () => import('@/views/RequestsView.vue'), meta: { title: 'My requests' } },
    { path: '/inbox', name: 'inbox', component: () => import('@/views/InboxView.vue'), meta: { title: 'Inbox', manager: true } },
    { path: '/history', name: 'history', component: () => import('@/views/HistoryView.vue'), meta: { title: 'History', manager: true } },
    { path: '/:path(.*)*', name: 'missing', component: () => import('@/views/MissingView.vue'), meta: { title: 'Page not found', public: true } },
  ],
})

router.beforeEach(async (to) => {
  const auth = useAuth()
  await auth.check().catch(() => {}) // API down: carry on to the login page, which will say so
  if (!to.meta.public && !auth.me) return { name: 'login', query: to.fullPath === '/' ? {} : { next: to.fullPath } }
  if (to.name === 'login' && auth.me) return { name: 'schedule' }
  if (to.meta.manager && !auth.isManager) return { name: 'schedule' }
})

router.afterEach((to) => {
  document.title = `${to.meta.title} · ShiftSwap`
})

whenSignedOut(() => {
  const auth = useAuth()
  if (!auth.me) return
  auth.clear()
  useRequests().clear()
  void router.push({ name: 'login' })
})
