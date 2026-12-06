<script setup lang="ts">
import { ref, watch } from 'vue'
import { toast } from 'vue-sonner'
import { ApiError } from '@/api/errors'
import ConfirmDialog from '@/components/feedback/ConfirmDialog.vue'
import { deleteRole } from '@/services/roles'

const props = defineProps<{ role: { id: string, name: string } | null }>()
const emit = defineEmits<{ deleted: [], cancel: [] }>()

const deleting = ref(false)
const error = ref<string | null>(null)

watch(() => props.role, () => { error.value = null })

async function confirm() {
  if (!props.role) return
  deleting.value = true
  error.value = null
  try {
    await deleteRole(props.role.id)
    toast.success(`${props.role.name} role deleted`)
    emit('deleted')
  }
  catch (failure) {
    error.value = failure instanceof ApiError ? failure.message : 'Something went wrong. Please try again.'
  }
  finally {
    deleting.value = false
  }
}
</script>

<template>
  <ConfirmDialog
    :open="!!role"
    :title="`Delete the ${role?.name} role?`"
    description="No admin has this role, so nobody loses access. The role and its permissions are removed for good."
    confirm-text="Delete role"
    cancel-text="Cancel"
    :loading="deleting"
    :error="error"
    danger
    data-test="delete-dialog"
    @confirm="confirm"
    @cancel="emit('cancel')"
  />
</template>
