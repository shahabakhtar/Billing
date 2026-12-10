<script setup lang="ts">
import { computed, ref, watch } from 'vue'

/**
 * A small flag from flagcdn.com for a two-letter country code (a currency's flag code works too). Shows an empty
 * frame when there is no code, the code is 'xx', or the picture can't load.
 *
 *   <FlagIcon code="PK" />
 */
const props = defineProps<{ code?: string | null }>()

const failed = ref(false)
watch(() => props.code, () => {
  failed.value = false
})

const url = computed(() => {
  const code = props.code?.trim().toLowerCase()
  return code && code !== 'xx' ? `https://flagcdn.com/w40/${code}.png` : undefined
})
</script>

<template>
  <img
    v-if="url && !failed"
    :src="url"
    alt=""
    width="20"
    height="15"
    loading="lazy"
    class="h-[15px] w-5 shrink-0 rounded-[2px] object-cover ring-1 ring-black/10"
    @error="failed = true"
  >
  <span v-else class="h-[15px] w-5 shrink-0 rounded-[2px] bg-muted ring-1 ring-black/10" aria-hidden="true" />
</template>
