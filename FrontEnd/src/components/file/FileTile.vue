<script setup lang="ts">
import { FileText, X } from '@lucide/vue'
import { useObjectUrl } from '@vueuse/core'
import { computed } from 'vue'
import { fileKind } from '@/lib/files'
import { formatFileSize } from '@/lib/format/fileSize'

/** An attachment as a small tile: a picture of an image, an icon for anything else. Clicking it asks to view the file. */
const props = defineProps<{
  name: string
  /** In bytes. */
  size: number
  /** The content, once there is any; without it an image shows the icon too. */
  file?: Blob | null
  removable?: boolean
}>()
defineEmits<{ open: [], remove: [] }>()

const image = computed(() => !!props.file && fileKind(props.name, props.file.type) === 'image')
const url = useObjectUrl(() => image.value ? props.file : null)
const extension = computed(() => props.name.includes('.') ? props.name.split('.').pop() : 'file')
</script>

<template>
  <div class="relative flex w-[8.5rem] shrink-0 flex-col overflow-hidden rounded-lg border bg-card" :title="name">
    <button
      type="button"
      class="flex h-[4.5rem] w-full items-center justify-center overflow-hidden bg-muted outline-none focus-visible:ring-3 focus-visible:ring-ring/20"
      :aria-label="`View ${name}`"
      data-test="file-view"
      @click="$emit('open')"
    >
      <img v-if="url" :src="url" alt="" class="h-full w-full object-cover">
      <span v-else class="flex flex-col items-center gap-0.5 text-muted-foreground">
        <FileText class="size-5" aria-hidden="true" />
        <span class="text-[10px] uppercase">{{ extension }}</span>
      </span>
    </button>
    <button
      v-if="removable"
      type="button"
      class="absolute top-1 right-1 inline-flex size-6 items-center justify-center rounded-full bg-background/90 text-foreground shadow-sm hover:bg-background focus-visible:ring-3 focus-visible:ring-ring/20 focus-visible:outline-none"
      aria-label="Remove file"
      data-test="file-remove"
      @click="$emit('remove')"
    >
      <X class="size-3.5" aria-hidden="true" />
    </button>
    <span class="flex flex-col px-2 py-1">
      <span class="truncate text-xs font-medium">{{ name }}</span>
      <span class="text-[11px] text-muted-foreground tabular-nums">{{ formatFileSize(size) }}</span>
    </span>
  </div>
</template>
