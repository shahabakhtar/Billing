<script setup lang="ts">
import { ref } from 'vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import { Card } from '@/components/ui/card'

const moreSection = ref<'activity' | 'notes'>('activity')
</script>

<template>
  <div class="flex flex-col gap-3">
    <div role="radiogroup" aria-label="More" class="flex flex-wrap gap-2" data-test="more-switch">
      <button
        v-for="option in [{ id: 'activity', name: 'Activity log' }, { id: 'notes', name: 'Notes' }] as const"
        :key="option.id"
        type="button"
        role="radio"
        :aria-checked="moreSection === option.id"
        :class="['inline-flex h-9 items-center rounded-full border px-3.5 text-sm', moreSection === option.id ? 'border-foreground bg-foreground text-background' : 'bg-card hover:border-muted-foreground']"
        :data-test="`more-${option.id}`"
        @click="moreSection = option.id"
      >
        {{ option.name }}
      </button>
    </div>
    <Card class="p-0">
      <EmptyState v-if="moreSection === 'activity'" title="No activity recorded yet" description="Plan changes, invoices and payments will be listed here, with who did them, once they are recorded." />
      <EmptyState v-else title="No notes yet" description="Internal notes about this customer will go here in a later update." />
    </Card>
  </div>
</template>
