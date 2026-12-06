<script setup lang="ts">
import { LoaderCircle } from '@lucide/vue'
import AppAlert from './AppAlert.vue'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'

const props = defineProps<{
  open: boolean
  title: string
  description?: string
  confirmText?: string
  cancelText?: string
  /** Show a spinner and disable both buttons while the action is running */
  loading?: boolean
  /** Style the confirm button as a destructive action */
  danger?: boolean
  /** Error message shown above the footer */
  error?: string | null
}>()

const emit = defineEmits<{
  confirm: []
  cancel: []
}>()
</script>

<template>
  <Dialog :open="open" @update:open="open => !open && !loading && emit('cancel')">
    <DialogContent class="sm:max-w-[440px]" :show-close-button="false">
      <DialogHeader>
        <DialogTitle class="text-lg">
          {{ title }}
        </DialogTitle>
        <DialogDescription v-if="description" class="text-sm leading-normal">
          {{ description }}
        </DialogDescription>
      </DialogHeader>
      <slot />
      <AppAlert v-if="error" variant="danger" :title="error" />
      <DialogFooter>
        <Button variant="outline" :disabled="loading" @click="emit('cancel')">
          {{ cancelText ?? 'Cancel' }}
        </Button>
        <Button :variant="danger ? 'destructive' : 'default'" :disabled="loading" @click="emit('confirm')">
          <LoaderCircle v-if="loading" class="animate-spin" aria-hidden="true" />
          {{ confirmText ?? 'Confirm' }}
        </Button>
      </DialogFooter>
    </DialogContent>
  </Dialog>
</template>
