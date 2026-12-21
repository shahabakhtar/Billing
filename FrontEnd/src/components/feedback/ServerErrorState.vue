<script setup lang="ts">
import { computed } from 'vue'
import { Button } from '@/components/ui/button'
import { useTheme } from '@/composables/useTheme'

/** Shown when a page or list could not load, including when the API is not running. */
withDefaults(defineProps<{
  title: string
  retryLabel?: string
  retryTest?: string
}>(), {
  retryLabel: 'Try again',
  retryTest: 'retry',
})

const emit = defineEmits<{ retry: [] }>()
const { isDark } = useTheme()
const src = computed(() => isDark.value ? '/ServerError-dark.svg' : '/ServerError.svg')
</script>

<template>
  <div class="flex min-h-[min(36rem,calc(100svh-10rem))] w-full flex-col items-center justify-center gap-4 px-4 py-10 text-center" role="alert" data-test="server-error">
    <img :src="src" alt="" class="h-auto w-[420px] max-w-full" width="420" height="280">
    <span class="max-w-md text-[15px] font-medium" data-test="server-error-title">{{ title }}</span>
    <Button variant="outline" :data-test="retryTest" @click="emit('retry')">
      {{ retryLabel }}
    </Button>
  </div>
</template>
