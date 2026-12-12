<script setup lang="ts">
import type { ApplicationFeature, FeatureHistoryEntry } from '@/services/applications'
import { LoaderCircle } from '@lucide/vue'
import { ref, watch } from 'vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { formatDateTime } from '@/lib/date'
import { pageError } from '@/lib/forms'
import { getFeatureHistory } from '@/services/applications'

/** Every time a feature was disabled or enabled, newest first. View only. */
const props = defineProps<{ applicationId: string, feature: ApplicationFeature | null }>()
const emit = defineEmits<{ close: [] }>()

const entries = ref<FeatureHistoryEntry[]>([])
const loading = ref(false)
const error = ref<string | null>(null)

async function load() {
  if (!props.feature) return
  entries.value = []
  error.value = null
  loading.value = true
  try {
    entries.value = await getFeatureHistory(props.applicationId, props.feature.id)
  }
  catch (failure) {
    error.value = pageError(failure, 'Couldn\'t load the history. Please try again.') ?? 'Couldn\'t load the history. Please try again.'
  }
  finally {
    loading.value = false
  }
}
watch(() => props.feature, load, { immediate: true })

function title(entry: FeatureHistoryEntry) {
  if (entry.change === 'EnabledAutomatically') return 'Enabled automatically'
  return entry.change === 'Disabled' && entry.reason ? `Disabled: ${entry.reason}` : entry.change
}

function who(entry: FeatureHistoryEntry) {
  return entry.change === 'EnabledAutomatically' ? 'By the system, at the end time' : entry.changedByName
}
</script>

<template>
  <Dialog :open="!!feature" @update:open="open => !open && emit('close')">
    <DialogContent class="max-h-[calc(100dvh-2rem)] overflow-y-auto sm:max-w-[520px]" :show-close-button="false">
      <DialogHeader>
        <DialogTitle class="text-lg">{{ feature?.name }} history</DialogTitle>
        <DialogDescription>Every time it was disabled or enabled, newest first.</DialogDescription>
      </DialogHeader>

      <div v-if="loading" class="flex justify-center py-6 text-muted-foreground">
        <LoaderCircle class="size-5 animate-spin" aria-label="Loading" />
      </div>
      <AppAlert v-else-if="error" variant="danger" :title="error">
        <template #action>
          <Button variant="outline" size="sm" @click="load">Try again</Button>
        </template>
      </AppAlert>
      <p v-else-if="entries.length === 0" class="text-[13px] text-muted-foreground">{{ feature?.name }} has never been disabled.</p>
      <ol v-else class="flex flex-col gap-4.5 border-l pl-4.5" data-test="history">
        <li v-for="(entry, index) in entries" :key="entry.id" class="relative flex flex-col gap-0.5 text-sm">
          <span
            aria-hidden="true"
            :class="['absolute top-1.5 -left-[22px] size-[7px] rounded-full', index === 0 ? 'bg-foreground' : 'bg-card ring-[1.5px] ring-c2 ring-inset']"
          />
          <span class="font-semibold">{{ title(entry) }}</span>
          <span class="text-[13px] text-muted-foreground">{{ who(entry) }}, {{ formatDateTime(entry.changedAt) }}</span>
          <span v-if="entry.until" class="text-[13px] text-muted-foreground">Until {{ formatDateTime(entry.until) }}</span>
          <q v-if="entry.message" class="leading-normal">{{ entry.message }}</q>
        </li>
      </ol>

      <DialogFooter>
        <Button type="button" variant="outline" @click="emit('close')">Close</Button>
      </DialogFooter>
    </DialogContent>
  </Dialog>
</template>
