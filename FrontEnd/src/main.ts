import { createPinia } from 'pinia'
import { createApp } from 'vue'
import 'vue-sonner/style.css'
import './style.css'
import App from './App.vue'
import { router } from './router'
import { configureApiAuth } from './services/http'
import { useAuthStore } from './stores/auth'

const app = createApp(App).use(createPinia())

const auth = useAuthStore()
auth.restore()

configureApiAuth(
  () => auth.token,
  () => {
    // A 401 while signed in means the session expired or was revoked (for example, a role change).
    // A 401 from the sign-in form itself (wrong password) has no session and is shown on the form.
    if (!auth.token)
      return
    auth.clear()
    const current = router.currentRoute.value
    if (current.name !== 'login')
      router.replace({ name: 'login', query: { redirect: current.fullPath, expired: '1' } })
  },
)

void auth.verify()

app.use(router).mount('#app')
