<script setup lang="ts">
import type { HTMLAttributes } from 'vue'
import { Eye, EyeOff } from '@lucide/vue'
import { ref } from 'vue'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'

/** A password field with a show/hide button. Other attributes (id, autocomplete, aria-*) go to the input. */
defineOptions({ inheritAttrs: false })

const props = defineProps<{ class?: HTMLAttributes['class'] }>()
const model = defineModel<string>({ default: '' })
const shown = ref(false)
</script>

<template>
  <div class="relative">
    <Input
      v-bind="$attrs"
      v-model="model"
      :type="shown ? 'text' : 'password'"
      :class="['pr-12', props.class]"
    />
    <Button
      type="button"
      variant="ghost"
      size="icon-sm"
      class="absolute top-1/2 right-1.5 -translate-y-1/2 text-muted-foreground"
      :aria-label="shown ? 'Hide password' : 'Show password'"
      :aria-pressed="shown"
      @click="shown = !shown"
    >
      <EyeOff v-if="shown" />
      <Eye v-else />
    </Button>
  </div>
</template>
