import type { Ref } from 'vue'
import type { DataColumn } from '@/components/data/columns'
import { useLocalStorage } from '@vueuse/core'
import { computed, ref } from 'vue'

/**
 * Which columns of a table are shown. The admin's choices are remembered under `storageKey` when given; a column
 * they never touched follows its own default.
 */
export function useTableColumns(storageKey: string | undefined, columns: Ref<DataColumn[]>) {
  const visibility: Ref<Record<string, boolean>> = storageKey
    ? useLocalStorage<Record<string, boolean>>(storageKey, {})
    : ref({})

  const isShown = (column: DataColumn) => !column.hideable || (visibility.value[column.key] ?? !column.hiddenByDefault)
  const visible = computed(() => columns.value.filter(isShown))

  const menu = computed(() => {
    const hideable = columns.value.filter(column => column.hideable)
    return {
      options: hideable.map(({ key, label }) => ({ key, label })),
      defaults: Object.fromEntries(hideable.map(column => [column.key, !column.hiddenByDefault])),
      fixed: columns.value.filter(column => !column.hideable && !column.actions).map(column => column.label),
    }
  })

  const state = computed({
    get: () => Object.fromEntries(menu.value.options.map(({ key }) => [key, isShown(columns.value.find(column => column.key === key)!)])),
    set: (value: Record<string, boolean>) => {
      visibility.value = value
    },
  })

  return { visibility: state, visible, menu }
}
