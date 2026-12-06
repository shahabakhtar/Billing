import type { DataColumn } from '@/components/data/columns'
import { useLocalStorage } from '@vueuse/core'
import { computed } from 'vue'

/**
 * Which columns of a table are shown, remembered per browser. Returns the visible columns for DataTable and the
 * props for ColumnsMenu:
 *
 *   const table = useTableColumns('billing.adminUsers.columns', columns)
 *   <ColumnsMenu v-model="table.visibility.value" v-bind="table.menu" />
 *   <DataTable :columns="table.visible.value" … />
 */
export function useTableColumns<S extends string>(storageKey: string, columns: DataColumn<S>[]) {
  const hideable = columns.filter(column => column.hideable || column.hiddenByDefault)
  const defaults: Record<string, boolean> = Object.fromEntries(hideable.map(column => [column.key, !column.hiddenByDefault]))

  const visibility = useLocalStorage<Record<string, boolean>>(storageKey, { ...defaults }, { mergeDefaults: true })
  const visible = computed(() => columns.filter(column => !(column.key in defaults) || visibility.value[column.key]))

  const menu = {
    options: hideable.map(({ key, label }) => ({ key, label })),
    defaults,
    fixed: columns.filter(column => !(column.key in defaults)).map(column => column.label),
  }

  return { visibility, visible, menu }
}
