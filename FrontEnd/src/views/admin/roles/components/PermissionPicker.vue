<script setup lang="ts">
import type { PermissionGroup } from '@/services/roles'
import { Check, Minus } from '@lucide/vue'
import { Checkbox } from '@/components/ui/checkbox'
import { groupState, groupSummary, toggle, toggleGroup, waitsForParent } from '../helpers/permissions'

const props = defineProps<{
  groups: PermissionGroup[]
  readonly?: boolean
}>()

const ticked = defineModel<string[]>({ required: true })

const groupBoxClass = 'data-[state=indeterminate]:border-primary data-[state=indeterminate]:bg-primary data-[state=indeterminate]:text-primary-foreground'
</script>

<template>
  <ul class="flex flex-col" aria-label="Permissions by page">
    <li
      v-for="group in props.groups"
      :key="group.groupName"
      class="flex flex-wrap items-center gap-x-4 gap-y-2.5 border-b border-line-soft px-5 py-3"
      data-test="permission-group"
    >
      <div class="flex min-w-0 flex-[1_1_220px] items-center gap-3">
        <Checkbox
          :model-value="groupState(group, ticked)"
          :disabled="readonly"
          :aria-label="`All ${group.groupName} permissions`"
          :class="groupBoxClass"
          @update:model-value="ticked = toggleGroup(groups, ticked, group)"
        >
          <Minus v-if="groupState(group, ticked) === 'indeterminate'" />
          <Check v-else />
        </Checkbox>
        <div class="flex min-w-0 flex-col">
          <span class="text-sm font-medium">{{ group.groupName }}</span>
          <span class="text-[13px] text-muted-foreground" data-test="group-summary">{{ groupSummary(group, ticked) }}</span>
        </div>
      </div>
      <div class="flex flex-wrap gap-1.5">
        <label
          v-for="permission in group.permissions"
          :key="permission.name"
          :title="!readonly && waitsForParent(groups, ticked, permission.name) ? `Tick Read ${group.groupName} first` : permission.description || permission.displayName"
          :class="[
            'inline-flex h-8 items-center gap-2 rounded-lg border px-2.5 text-[13px] select-none',
            ticked.includes(permission.name) ? 'border-foreground' : 'border-border',
            !readonly && waitsForParent(groups, ticked, permission.name) ? 'opacity-45' : '',
            readonly || waitsForParent(groups, ticked, permission.name) ? 'cursor-not-allowed' : 'cursor-pointer hover:bg-accent',
          ]"
        >
          <Checkbox
            :model-value="ticked.includes(permission.name)"
            :disabled="readonly || waitsForParent(groups, ticked, permission.name)"
            :aria-label="permission.displayName"
            :data-test="`permission-${permission.name}`"
            class="size-3.5"
            @update:model-value="ticked = toggle(groups, ticked, permission.name)"
          />
          {{ permission.shortName }}
        </label>
      </div>
    </li>
  </ul>
</template>
