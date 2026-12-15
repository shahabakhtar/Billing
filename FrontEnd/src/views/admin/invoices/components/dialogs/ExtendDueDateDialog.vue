<script setup lang="ts">
import { ArrowRight } from '@lucide/vue'
import { computed, ref, watch } from 'vue'
import { toast } from 'vue-sonner'
import AppAlert from '@/components/feedback/AppAlert.vue'
import FormField from '@/components/form/FormField.vue'
import PillGroup from '@/components/form/PillGroup.vue'
import Textarea from '@/components/form/Textarea.vue'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { vScrollToError } from '@/directives/scrollToError'
import { fieldErrors, pageError } from '@/lib/forms'
import { extendDueDate } from '@/services/invoices'
import { formatDay } from '@/views/admin/organizations/organizationOptions'
import { daysLeft, dueDateAfter } from '../../invoiceDueDates'

/** Gives the customer more time to pay: 1 to 7 days, once, and never past 7 days after the first due date. Open while `open` is true. */
const props = defineProps<{ open: boolean, invoiceId: string, number: string, dueOn: string, latestDueOn: string, movesTrial: boolean }>()
const emit = defineEmits<{ close: [], extended: [] }>()

const fields = ['days', 'reason']
const days = ref<string | null>(null)
const reason = ref('')
const errors = ref<Record<string, string>>({})
const formError = ref<string | null>(null)
const saving = ref(false)

const available = computed(() => daysLeft(props.dueOn, props.latestDueOn))
const options = computed(() => Array.from({ length: available.value }, (_, index) => ({ value: String(index + 1), label: `+${index + 1}d` })))
const newDueOn = computed(() => days.value ? dueDateAfter(props.dueOn, Number(days.value)) : null)

watch(() => props.open, (open) => {
  if (!open) return
  days.value = options.value.length >= 3 ? '3' : options.value.at(-1)?.value ?? null
  reason.value = ''
  errors.value = {}
  formError.value = null
}, { immediate: true })
watch(days, () => delete errors.value.days)
watch(reason, () => delete errors.value.reason)

async function submit() {
  if (saving.value) return
  formError.value = null
  const found: Record<string, string> = {}
  if (!days.value) found.days = 'Choose how many days.'
  if (!reason.value.trim()) found.reason = 'Give a reason. It is saved with the extension.'
  errors.value = found
  if (Object.keys(found).length) return

  saving.value = true
  try {
    await extendDueDate(props.invoiceId, { days: Number(days.value), reason: reason.value.trim() })
    toast.success(`Due date of ${props.number} moved to ${formatDay(newDueOn.value)}`)
    emit('extended')
    emit('close')
  }
  catch (failure) {
    errors.value = fieldErrors(failure)
    formError.value = pageError(failure, 'Couldn\'t extend the due date. Please try again.', fields)
  }
  finally {
    saving.value = false
  }
}
</script>

<template>
  <Dialog :open="open" @update:open="value => { if (!value && !saving) emit('close') }">
    <DialogContent class="max-h-[94vh] gap-4 overflow-y-auto sm:max-w-[520px]" data-test="extend-dialog">
      <DialogHeader class="pr-8">
        <DialogTitle>Extend due date</DialogTitle>
        <DialogDescription class="tabular-nums">{{ number }}</DialogDescription>
      </DialogHeader>

      <AppAlert v-if="!options.length" variant="attention" title="This due date can't be moved any further." data-test="extend-limit">
        It is already at the latest date allowed, {{ formatDay(latestDueOn) }}.
      </AppAlert>

      <form v-else v-scroll-to-error class="flex flex-col gap-4" novalidate @submit.prevent="submit">
        <div class="flex items-center justify-between gap-3 rounded-xl bg-muted px-4 py-3 tabular-nums">
          <div class="flex flex-col">
            <span class="text-[11px] font-semibold tracking-wide text-muted-foreground uppercase">Due now</span>
            <span class="text-sm font-semibold">{{ formatDay(dueOn) }}</span>
          </div>
          <ArrowRight class="size-4 text-muted-foreground" aria-hidden="true" />
          <div class="flex flex-col text-right">
            <span class="text-[11px] font-semibold tracking-wide text-muted-foreground uppercase">New due date</span>
            <span class="text-sm font-semibold" data-test="new-due">{{ formatDay(newDueOn) }}</span>
          </div>
        </div>

        <div class="flex flex-col gap-1.5">
          <div class="flex items-baseline justify-between text-[13px] text-muted-foreground">
            <span />
            <span>Max 7 days · once only</span>
          </div>
          <PillGroup id="extend-days" v-model="days" label="Extend by" :options="options" :error="errors.days" />
          <p class="m-0 text-[13px] text-muted-foreground">The last day allowed is {{ formatDay(latestDueOn) }}.</p>
        </div>

        <FormField id="extend-reason" v-slot="field" label="Reason" :error="errors.reason">
          <Textarea v-model="reason" v-bind="field" maxlength="1000" placeholder="Why is more time being given?" data-test="extend-reason" />
        </FormField>

        <AppAlert variant="info" :title="newDueOn ? `It can be paid until ${formatDay(newDueOn)}.` : undefined">
          <ul class="m-0 list-disc pl-4 text-[13px] leading-relaxed">
            <li v-if="movesTrial">The trial now ends on {{ formatDay(newDueOn) }}, because it ends on the due date.</li>
            <li>If it is still unpaid the next day, the invoice expires and the subscription is cancelled.</li>
            <li>This can't be undone, and the invoice can't be extended again.</li>
          </ul>
        </AppAlert>

        <AppAlert v-if="formError" variant="danger" :title="formError" />

        <div class="flex justify-end gap-2">
          <Button type="button" variant="outline" :disabled="saving" @click="emit('close')">Cancel</Button>
          <Button type="submit" :disabled="saving" data-test="extend-submit">{{ saving ? 'Extending…' : 'Extend due date' }}</Button>
        </div>
      </form>
    </DialogContent>
  </Dialog>
</template>
