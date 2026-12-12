import type { Directive } from 'vue'
import { focusFirstError } from '@/lib/forms'

const listeners = new WeakMap<HTMLFormElement, () => void>()

/**
 * On submit, once the page has drawn its errors, scrolls to the first control in the form with
 * aria-invalid="true" and focuses it. A valid form is left alone.
 *
 *   <form v-scroll-to-error novalidate @submit.prevent="save">
 */
export const vScrollToError: Directive<HTMLFormElement> = {
  mounted(form) {
    const onSubmit = () => void focusFirstError(form)
    listeners.set(form, onSubmit)
    form.addEventListener('submit', onSubmit)
  },
  unmounted(form) {
    const onSubmit = listeners.get(form)
    if (onSubmit) form.removeEventListener('submit', onSubmit)
    listeners.delete(form)
  },
}

declare module 'vue' {
  interface GlobalDirectives {
    vScrollToError: typeof vScrollToError
  }
}
