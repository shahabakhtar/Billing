<script setup lang="ts">
import type { Component } from 'vue'
import { CircleAlert } from '@lucide/vue'
import { computed } from 'vue'

/**
 * A message box inside a page or card.
 * - danger: something failed (red, the one colour allowed outside the monochrome palette; role="alert")
 * - attention: needs the reader's eye but nothing failed (strong border)
 * - info: neutral note (role="status")
 */
const props = withDefaults(defineProps<{
  variant?: 'danger' | 'attention' | 'info'
  title?: string
  icon?: Component | false
}>(), {
  variant: 'info',
  title: undefined,
  icon: undefined,
})

const role = computed(() => (props.variant === 'info' ? 'status' : 'alert'))
const iconComponent = computed(() => (props.icon === false ? null : props.icon ?? (props.variant === 'info' ? null : CircleAlert)))
</script>

<template>
  <div
    :role="role"
    :class="[
      'flex items-start gap-2.5 rounded-xl border px-3.5 py-3 text-sm leading-normal',
      variant === 'danger' && 'border-danger bg-danger-soft',
      variant === 'attention' && 'border-foreground bg-card',
      variant === 'info' && 'bg-card',
    ]"
  >
    <component
      :is="iconComponent"
      v-if="iconComponent"
      :class="['mt-0.5 size-[18px] shrink-0', variant === 'danger' && 'text-danger']"
      aria-hidden="true"
    />
    <div class="flex min-w-0 flex-1 flex-col gap-0.5">
      <span v-if="title" :class="['font-semibold', variant === 'danger' && 'text-danger']" data-test="alert-title">{{ title }}</span>
      <div v-if="$slots.default" :class="title ? 'text-[13px] text-muted-foreground' : ''">
        <slot />
      </div>
    </div>
    <div v-if="$slots.action" class="shrink-0 self-center">
      <slot name="action" />
    </div>
  </div>
</template>
