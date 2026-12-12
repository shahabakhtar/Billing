<script setup lang="ts">
import { LoaderCircle } from '@lucide/vue'
import { computed, ref, watch } from 'vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import FormField from '@/components/form/FormField.vue'
import { DatePicker } from '@/components/date'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'

/** Picks when a draft goes on sale: in the future, up to a year ahead. */
const props = defineProps<{ open: boolean, planName: string, saving: boolean, error?: string | null }>()
const emit = defineEmits<{ schedule: [publishAt: string], cancel: [] }>()

const publishAt = ref<string | null>(null)
const tried = ref(false)
const minDate = computed(() => new Date())
const maxDate = computed(() => {
  const date = new Date()
  date.setFullYear(date.getFullYear() + 1)
  return date
})
const timeZone = Intl.DateTimeFormat().resolvedOptions().timeZone

watch(() => props.open, (open) => {
  if (!open) return
  publishAt.value = null
  tried.value = false
})

const publishAtError = computed(() => {
  if (!tried.value) return undefined
  if (!publishAt.value) return 'Choose a date and time.'
  const when = new Date(publishAt.value)
  if (when <= new Date()) return 'Choose a time in the future.'
  if (when > maxDate.value) return 'Choose a time within a year.'
  return undefined
})

function submit() {
  tried.value = true
  if (publishAtError.value || !publishAt.value) return
  emit('schedule', publishAt.value)
}
</script>

<template>
  <Dialog :open="open" @update:open="value => !value && !saving && emit('cancel')">
    <DialogContent class="sm:max-w-[440px]" :show-close-button="false">
      <form v-scroll-to-error class="flex flex-col gap-4" novalidate @submit.prevent="submit">
        <DialogHeader>
          <DialogTitle class="text-lg">Schedule {{ planName }}</DialogTitle>
          <DialogDescription>
            It goes on sale at this time if it still passes the publish check. You can keep editing it until then.
            If the check fails then, it stays a draft and the reason shows on the plan.
          </DialogDescription>
        </DialogHeader>

        <FormField id="publish-at" label="Publish at" :error="publishAtError" :hint="`In your time zone (${timeZone}).`" v-slot="field">
          <DatePicker v-bind="field" v-model="publishAt" show-time :min-date="minDate" :max-date="maxDate" data-test="publish-at" />
        </FormField>

        <AppAlert v-if="error" variant="danger" :title="error" />

        <DialogFooter>
          <Button type="button" variant="outline" :disabled="saving" @click="emit('cancel')">Cancel</Button>
          <Button type="submit" :disabled="saving" data-test="schedule-save">
            <LoaderCircle v-if="saving" class="animate-spin" aria-hidden="true" />
            Schedule
          </Button>
        </DialogFooter>
      </form>
    </DialogContent>
  </Dialog>
</template>
