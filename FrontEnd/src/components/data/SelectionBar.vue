<script setup lang="ts">
/**
 * Takes the toolbar's place while rows are selected: "3 admin users selected · Clear selection" on the left, the
 * bulk actions on the right. An action that applies to only some of the selection says so in its label
 * ("Lock 2 of 3") and skips the rest.
 *
 *   <SelectionBar v-if="selected.length" :count="selected.length" :noun="['admin user', 'admin users']" @clear="…">
 *     <Button variant="outline" size="sm">Lock</Button>
 *   </SelectionBar>
 */
const props = defineProps<{
  count: number
  /** What the rows are, singular and plural. */
  noun: [string, string]
}>()

const emit = defineEmits<{ clear: [] }>()
</script>

<template>
  <div
    role="region"
    :aria-label="`Selected ${props.noun[1]}`"
    class="flex flex-wrap items-center justify-between gap-2.5 border-b border-line-soft bg-muted px-4 py-3"
  >
    <div class="flex items-center gap-3 text-sm">
      <span class="font-semibold" aria-live="polite" data-test="selected-count">
        {{ count }} {{ count === 1 ? noun[0] : noun[1] }} selected
      </span>
      <button
        type="button"
        class="h-8 text-[13px] font-medium text-muted-foreground underline underline-offset-3 hover:text-foreground"
        @click="emit('clear')"
      >
        Clear selection
      </button>
    </div>
    <div v-if="$slots.default" class="flex flex-wrap gap-2">
      <slot />
    </div>
  </div>
</template>
