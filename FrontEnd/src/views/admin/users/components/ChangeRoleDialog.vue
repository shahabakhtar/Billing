<script setup lang="ts">
import type { Role } from '@/services/roles'
import { LoaderCircle } from '@lucide/vue'
import { ref, watch } from 'vue'
import { toast } from 'vue-sonner'
import { ApiError } from '@/api/errors'
import AppAlert from '@/components/feedback/AppAlert.vue'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { changeAdminRole } from '@/services/adminUsers'
import { listRoles } from '@/services/roles'
import RoleTile from '../../roles/components/RoleTile.vue'

const props = defineProps<{
  open: boolean
  userId: string
  currentRoleId: string | null
  userName: string
}>()

const emit = defineEmits<{
  changed: [roleName: string]
  cancel: []
}>()

const roles = ref<Role[]>([])
const rolesLoaded = ref(false)
const selectedRoleId = ref<string | null>(null)
const saving = ref(false)
const error = ref<string | null>(null)

watch(() => props.open, async (open) => {
  if (!open) return
  error.value = null
  selectedRoleId.value = props.currentRoleId
  if (rolesLoaded.value) return
  try {
    const result = await listRoles({ search: '', filters: {}, sort: 'name', dir: 'asc', page: 1, size: 100 })
    roles.value = result.items
    rolesLoaded.value = true
  }
  catch {
    error.value = 'Could not load roles. Please try again.'
  }
})

async function save() {
  if (!selectedRoleId.value || selectedRoleId.value === props.currentRoleId) {
    emit('cancel')
    return
  }
  saving.value = true
  error.value = null
  try {
    await changeAdminRole(props.userId, selectedRoleId.value)
    const role = roles.value.find(r => r.id === selectedRoleId.value)
    toast.success(`Role changed to ${role?.name ?? 'new role'}`)
    emit('changed', role?.name ?? '')
  }
  catch (failure) {
    error.value = failure instanceof ApiError ? failure.message : 'Something went wrong. Please try again.'
  }
  finally {
    saving.value = false
  }
}
</script>

<template>
  <Dialog :open="open" @update:open="open => !open && !saving && emit('cancel')">
    <DialogContent class="sm:max-w-[460px]" :show-close-button="false">
      <DialogHeader>
        <DialogTitle>Change role</DialogTitle>
        <DialogDescription>
          Choose a new role for {{ userName }}. The change takes effect on their next click.
        </DialogDescription>
      </DialogHeader>

      <div class="max-h-[260px] overflow-y-auto rounded-lg border border-line-soft">
        <div
          v-for="role in roles"
          :key="role.id"
          class="flex cursor-pointer items-center gap-3 px-3 py-2.5 hover:bg-muted/60"
          :class="{ 'bg-muted/60 font-medium': role.id === selectedRoleId }"
          @click="selectedRoleId = role.id"
        >
          <div
            class="flex size-4 shrink-0 items-center justify-center rounded border"
            :class="role.id === selectedRoleId ? 'border-primary bg-primary' : 'border-input bg-background'"
          >
            <svg v-if="role.id === selectedRoleId" viewBox="0 0 16 16" fill="none" class="size-3 text-primary-foreground"><path d="M2.5 8.5l3.5 3.5 7-7" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round"/></svg>
          </div>
          <RoleTile :name="role.name" size="sm" />
          <div class="min-w-0">
            <div class="text-sm font-medium leading-tight">{{ role.name }}</div>
            <div v-if="role.description" class="truncate text-xs text-muted-foreground">{{ role.description }}</div>
          </div>
        </div>
      </div>

      <AppAlert v-if="error" variant="danger" :title="error" />

      <DialogFooter>
        <Button variant="outline" :disabled="saving" @click="emit('cancel')">Cancel</Button>
        <Button :disabled="saving || !selectedRoleId || selectedRoleId === currentRoleId" @click="save">
          <LoaderCircle v-if="saving" class="animate-spin" aria-hidden="true" />
          Change role
        </Button>
      </DialogFooter>
    </DialogContent>
  </Dialog>
</template>
