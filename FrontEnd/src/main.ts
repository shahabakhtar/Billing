import { createPinia } from 'pinia'
import { createApp } from 'vue'
import { toast } from 'vue-sonner'
import 'vue-sonner/style.css'
import './style.css'
import App from './App.vue'
import { router } from './router'
import { configureApiAuth, configureApiToasts } from './api/http'
import { vScrollToError } from './directives/scrollToError'
import { useAuthStore } from './stores/auth'

const app = createApp(App).use(createPinia())
app.directive('scroll-to-error', vScrollToError)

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
    toast('Your session ended. Sign in again to continue.')
    const current = router.currentRoute.value
    if (current.name !== 'login')
      router.replace({ name: 'login', query: { redirect: current.fullPath } })
  },
)

configureApiToasts(message => toast.error(message))

void auth.verify()

app.use(router).mount('#app')
