<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { initials } from '@/lib/format'

/**
 * A round avatar: the person's photo when `src` is set and loads, else their initials (or the first letter of
 * the email). `src` is any image address: a URL or a `data:image/...;base64,...` string.
 * Decorative: the name is always shown next to it, so screen readers skip it.
 */
const props = withDefaults(defineProps<{
  src?: string | null
  firstName?: string | null
  lastName?: string | null
  email?: string | null
  size?: 'sm' | 'md' | 'lg'
  strong?: boolean
  color?: string | null
}>(), { src: '', firstName: '', lastName: '', email: '', size: 'md' })

const letters = computed(() => initials(props.firstName, props.lastName) || initials(props.email))

// A broken image falls back to the initials; a new src gets a fresh try.
const failed = ref(false)
watch(() => props.src, () => {
  failed.value = false
})
const showImage = computed(() => !!props.src?.trim() && !failed.value)
</script>

<template>
  <span
    :class="[
      'flex shrink-0 items-center justify-center overflow-hidden rounded-full border font-semibold',
      size === 'lg' ? 'size-16 text-xl' : size === 'md' ? 'size-[34px] text-xs' : 'size-7 text-[11px]',
      strong ? 'border-primary bg-primary text-primary-foreground' : color ? 'border-transparent text-white' : 'bg-muted text-foreground',
    ]"
    :style="color && !strong ? { background: color } : {}"
    aria-hidden="true"
  >
    <img
      v-if="showImage"
      :src="src!"
      alt=""
      class="size-full object-cover"
      loading="lazy"
      decoding="async"
      @error="failed = true"
    >
    <template v-else>{{ letters }}</template>
  </span>
</template>
