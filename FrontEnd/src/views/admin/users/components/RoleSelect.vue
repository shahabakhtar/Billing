<script setup lang="ts">
import type { RoleOption } from '@/services/roles'
import { Check } from '@lucide/vue'
import { computed, useAttrs } from 'vue'

defineOptions({ inheritAttrs: false })

defineProps<{
  roles: RoleOption[]
}>()

const model = defineModel<string>({ required: true })

// FormField's id, aria-invalid and aria-describedby go on the radios themselves (the first one takes the id, so the
// label and the scroll to the first error reach it); the list only shows the red border, since its radios are hidden.
const attrs = useAttrs()
const invalid = computed(() => attrs['aria-invalid'] === 'true' || attrs['aria-invalid'] === true ? 'true' as const : undefined)
const describedBy = computed(() => attrs['aria-describedby'] as string | undefined)
const rest = computed(() => {
  const { 'id': _id, 'aria-invalid': _invalid, 'aria-describedby': _describedBy, ...others } = attrs
  return others
})
</script>

<template>
  <div
    v-bind="rest"
    role="radiogroup"
    :class="['max-h-56 overflow-y-auto rounded-lg border transition-colors', invalid ? 'border-2 border-danger' : 'border-input']"
  >
    <label
      v-for="(role, index) in roles"
      :key="role.id"
      class="flex cursor-pointer items-center gap-3 px-3 py-2.5 transition-colors first:rounded-t-lg last:rounded-b-lg hover:bg-muted/50 has-focus-visible:bg-muted/60"
      :class="role.id === model ? 'bg-muted/40' : ''"
    >
      <input
        :id="index === 0 ? (attrs.id as string | undefined) : undefined"
        type="radio"
        name="role"
        :value="role.id"
        :checked="role.id === model"
        :aria-invalid="invalid"
        :aria-describedby="describedBy"
        class="sr-only"
        @change="model = role.id"
      />

      <span
        class="flex size-[18px] shrink-0 items-center justify-center rounded-[5px] border-[1.5px] transition-colors"
        :class="role.id === model ? 'border-primary bg-primary text-primary-foreground' : 'border-border bg-card'"
        aria-hidden="true"
      >
        <Check v-if="role.id === model" class="size-3" stroke-width="3" />
      </span>

      <span
        class="flex size-8 shrink-0 items-center justify-center rounded-[7px] border border-line-soft bg-muted text-xs font-bold"
        aria-hidden="true"
      >
        {{ (role.name ?? '?').charAt(0).toUpperCase() }}
      </span>

      <span class="min-w-0">
        <span class="block text-sm font-medium leading-tight">{{ role.name }}</span>
        <span v-if="role.description" class="block text-xs text-muted-foreground">{{ role.description }}</span>
      </span>
    </label>
  </div>
</template>
