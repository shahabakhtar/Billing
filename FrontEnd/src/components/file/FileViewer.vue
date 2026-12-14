<script setup lang="ts">
import { Download, FileText } from '@lucide/vue'
import { useObjectUrl } from '@vueuse/core'
import { computed, defineAsyncComponent, ref, watch } from 'vue'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogTitle } from '@/components/ui/dialog'
import { saveBlob } from '@/lib/download'
import { fileKind } from '@/lib/files'

/** Shows a file full screen: an image (click to zoom), a PDF's pages, or a download for anything else. Open while `file` is set. */
const props = defineProps<{ file: Blob | null, name: string }>()
const emit = defineEmits<{ close: [] }>()

// Loaded only when a PDF is first shown: the library is large.
const VuePdfEmbed = defineAsyncComponent(() => import('vue-pdf-embed'))

const url = useObjectUrl(() => props.file)
const kind = computed(() => props.file ? fileKind(props.name, props.file.type) : 'other')
const pdfFailed = ref(false)
const zoomed = ref(false)
const origin = ref('50% 50%')

watch(() => props.file, () => {
  pdfFailed.value = false
  zoomed.value = false
})

// While zoomed the image follows the pointer.
function follow(event: MouseEvent) {
  const box = (event.currentTarget as HTMLElement).getBoundingClientRect()
  const percent = (value: number) => Math.min(100, Math.max(0, value * 100))
  origin.value = `${percent((event.clientX - box.left) / box.width)}% ${percent((event.clientY - box.top) / box.height)}%`
}

function toggleZoom(event: MouseEvent) {
  if (!zoomed.value) follow(event)
  zoomed.value = !zoomed.value
}
</script>

<template>
  <Dialog :open="!!file" @update:open="open => { if (!open) emit('close') }">
    <DialogContent class="flex h-dvh w-screen max-w-none flex-col gap-0 rounded-none p-0 sm:max-w-none" data-test="file-viewer">
      <header class="flex items-center gap-3 border-b px-4 py-2 pr-14">
        <DialogTitle class="min-w-0 flex-1 truncate">{{ name }}</DialogTitle>
        <DialogDescription class="sr-only">Preview of the file.</DialogDescription>
        <Button variant="outline" size="sm" data-test="viewer-download" @click="file && saveBlob(file, name)">
          <Download aria-hidden="true" />Download
        </Button>
      </header>

      <div class="flex min-h-0 flex-1 items-center justify-center overflow-hidden p-3">
        <img
          v-if="kind === 'image' && url"
          :src="url"
          :alt="name"
          :class="['max-h-full max-w-full object-contain', zoomed ? 'cursor-zoom-out' : 'cursor-zoom-in']"
          :style="{ transform: zoomed ? 'scale(2.5)' : 'none', transformOrigin: origin }"
          data-test="viewer-image"
          @click="toggleZoom"
          @mousemove="zoomed && follow($event)"
        >
        <div v-else-if="kind === 'pdf' && url && !pdfFailed" class="h-full w-full max-w-4xl overflow-y-auto rounded-lg bg-muted p-3" data-test="viewer-pdf">
          <VuePdfEmbed :source="url" class="w-full" @loading-failed="pdfFailed = true" @rendering-failed="pdfFailed = true" />
        </div>
        <div v-else class="flex max-w-sm flex-col items-center gap-3 px-4 text-center" data-test="viewer-none">
          <FileText class="size-10 text-muted-foreground" aria-hidden="true" />
          <p class="m-0 font-medium break-all">{{ name }}</p>
          <p class="m-0 text-sm text-muted-foreground">This file can't be previewed. Download it to open it.</p>
        </div>
      </div>
    </DialogContent>
  </Dialog>
</template>
