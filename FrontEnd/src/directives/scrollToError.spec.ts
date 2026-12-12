import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, ref, withDirectives } from 'vue'
import { vScrollToError } from './scrollToError'

const Form = defineComponent({
  props: { badFields: { type: Array as () => string[], default: () => [] } },
  setup(props) {
    const tried = ref(false)
    return () => withDirectives(
      h('form', { onSubmit: (event: Event) => { event.preventDefault(); tried.value = true } }, [
        h('input', { id: 'name' }),
        ...['email', 'phone'].map(id => h('input', { id, 'aria-invalid': tried.value && props.badFields.includes(id) ? 'true' : undefined })),
        h('button', { type: 'submit' }, 'Save'),
      ]),
      [[vScrollToError]],
    )
  },
})

describe('v-scroll-to-error', () => {
  afterEach(() => {
    document.body.innerHTML = ''
  })

  it('scrolls to and focuses the first invalid control after an invalid submit', async () => {
    const scroll = vi.fn()
    HTMLElement.prototype.scrollIntoView = scroll
    const view = mount(Form, { props: { badFields: ['email', 'phone'] }, attachTo: document.body })

    await view.find('form').trigger('submit')
    await flushPromises()

    expect(document.activeElement?.id).toBe('email')
    expect(scroll).toHaveBeenCalledOnce()
    expect(scroll.mock.contexts[0]).toBe(document.getElementById('email'))
  })

  it('leaves a valid form alone', async () => {
    const scroll = vi.fn()
    HTMLElement.prototype.scrollIntoView = scroll
    const view = mount(Form, { attachTo: document.body })

    await view.find('form').trigger('submit')
    await flushPromises()

    expect(document.activeElement).toBe(document.body)
    expect(scroll).not.toHaveBeenCalled()
  })

  it('stops listening when the form is removed', async () => {
    const view = mount(Form, { props: { badFields: ['email'] }, attachTo: document.body })
    const form = view.find('form').element
    view.unmount()
    document.body.appendChild(form)

    form.dispatchEvent(new Event('submit'))
    await flushPromises()

    expect(document.activeElement).toBe(document.body)
  })
})
