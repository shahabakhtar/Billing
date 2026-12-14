<script setup lang="ts">
import { ref, shallowRef, watch } from 'vue'
import FileTile from '@/components/file/FileTile.vue'
import FileViewer from '@/components/file/FileViewer.vue'

/**
 * One file, chosen or dropped, then shown as a tile that opens it in the viewer. Attributes from FormField (id, aria-invalid, aria-describedby) go to the drop zone.
 * It does not check the file: the form and the server do.
 *
 *   <FileField v-model="receipt" v-bind="field" accept=".pdf,.png" hint="PDF or PNG, up to 5 MB" />
 */
defineOptions({ inheritAttrs: false })
defineProps<{ accept?: string, hint?: string }>()
const model = defineModel<File | null>({ default: null })

const input = ref<HTMLInputElement | null>(null)
const over = ref(false)
const viewing = shallowRef<File | null>(null)
watch(model, () => viewing.value = null)

function take(files: FileList | null | undefined) {
  const file = files?.[0]
  if (file) model.value = file
  // So that choosing the same file again after removing it is noticed.
  if (input.value) input.value.value = ''
}

function drop(event: DragEvent) {
  over.value = false
  take(event.dataTransfer?.files)
}
</script>

<template>
  <input ref="input" type="file" class="sr-only" tabindex="-1" aria-hidden="true" :accept="accept" data-test="file-input" @change="take(($event.target as HTMLInputElement).files)">
  <div
    v-if="model"
    v-bind="$attrs"
    :class="['flex rounded-xl', $attrs['aria-invalid'] ? 'border-2 border-danger p-2' : '']"
    tabindex="-1"
    data-test="file-chosen"
  >
    <FileTile :name="model.name" :size="model.size" :file="model" removable @open="viewing = model" @remove="model = null" />
    <FileViewer :file="viewing" :name="model.name" @close="viewing = null" />
  </div>
  <button
    v-else
    v-bind="$attrs"
    type="button"
    :class="[
      'flex w-full flex-col items-center gap-1 rounded-xl border border-dashed px-4 py-4 text-center text-[13px] outline-none hover:border-foreground focus-visible:ring-3 focus-visible:ring-ring/20',
      $attrs['aria-invalid'] ? 'border-2 border-danger' : over ? 'border-foreground bg-muted' : 'border-input',
    ]"
    data-test="file-choose"
    @click="input?.click()"
    @dragover.prevent="over = true"
    @dragleave="over = false"
    @drop.prevent="drop"
  >
    <span class="font-medium">Choose a file or drop it here</span>
    <span v-if="hint" class="text-xs text-muted-foreground">{{ hint }}</span>
  </button>
</template>
