<script setup lang="ts">
import type { RoleOption } from '@/services/roles'
import { Check } from '@lucide/vue'

defineOptions({ inheritAttrs: false })

defineProps<{
  roles: RoleOption[]
}>()

const model = defineModel<string>({ required: true })
</script>

<template>
  <!-- aria-invalid and aria-describedby from FormField slot land on this wrapper via $attrs -->
  <div
    v-bind="$attrs"
    role="radiogroup"
    class="max-h-56 overflow-y-auto rounded-lg border transition-colors aria-invalid:border-2 aria-invalid:border-danger"
    :class="model ? 'border-input' : 'border-input'"
  >
    <label
      v-for="role in roles"
      :key="role.id"
      class="flex cursor-pointer items-center gap-3 px-3 py-2.5 transition-colors first:rounded-t-lg last:rounded-b-lg hover:bg-muted/50"
      :class="role.id === model ? 'bg-muted/40' : ''"
    >
      <!-- hidden radio for form semantics -->
      <input
        type="radio"
        name="role"
        :value="role.id"
        :checked="role.id === model"
        class="sr-only"
        @change="model = role.id"
      />

      <!-- check square -->
      <span
        class="flex size-[18px] shrink-0 items-center justify-center rounded-[5px] border-[1.5px] transition-colors"
        :class="role.id === model ? 'border-primary bg-primary text-primary-foreground' : 'border-border bg-card'"
        aria-hidden="true"
      >
        <Check v-if="role.id === model" class="size-3" stroke-width="3" />
      </span>

      <!-- role tile -->
      <span
        class="flex size-8 shrink-0 items-center justify-center rounded-[7px] border border-line-soft bg-muted text-xs font-bold"
        aria-hidden="true"
      >
        {{ (role.name ?? '?').charAt(0).toUpperCase() }}
      </span>

      <!-- name + description -->
      <span class="min-w-0">
        <span class="block text-sm font-medium leading-tight">{{ role.name }}</span>
        <span v-if="role.description" class="block text-xs text-muted-foreground">{{ role.description }}</span>
      </span>
    </label>
  </div>
</template>
