import type { Slot, VNode } from 'vue'
import type { SortMode } from '@/api/types'
import { camelize, Fragment } from 'vue'
import TableActions from './TableActions.vue'
import TableColumn from './TableColumn.vue'

export type ColumnAlign = 'left' | 'center' | 'right'

/** One column of a DataTable, read from a `<TableColumn>` or `<TableActions>` in the page's template. */
export interface DataColumn {
  /** The row field shown (dot paths allowed); `actions` for the actions column. */
  key: string
  label: string
  /** The sort key the list sends for this column; set when the header is sortable. */
  sort?: string
  /** The direction the column sorts in when first clicked. */
  firstDir?: SortMode
  align: ColumnAlign
  width?: string
  hideable: boolean
  hiddenByDefault: boolean
  srOnly: boolean
  class?: string
  cell?: Slot
  actions: boolean
}

/**
 * `<TableColumn>` and `<TableActions>` with the row type fixed, so cell slots get a typed `row`:
 *   const { TableColumn, TableActions } = tableColumns<Plan>()
 */
export function tableColumns<T>() {
  return { TableColumn: TableColumn<T>, TableActions: TableActions<T> }
}

export function valueAt(row: unknown, path: string): unknown {
  return path.split('.').reduce<unknown>((value, part) => (value as Record<string, unknown> | null | undefined)?.[part], row)
}

function flag(value: unknown) {
  return value === '' || value === true
}

function normalizedProps(vnode: VNode) {
  return Object.fromEntries(Object.entries(vnode.props ?? {}).map(([key, value]) => [camelize(key), value])) as Record<string, unknown>
}

function slotOf(vnode: VNode) {
  return (vnode.children as Record<string, Slot> | null)?.default
}

function toColumn(vnode: VNode): DataColumn | null {
  const props = normalizedProps(vnode)
  if (vnode.type === TableActions) {
    return {
      key: 'actions',
      label: (props.label as string | undefined) ?? 'Actions',
      align: 'right',
      width: props.width as string | undefined,
      hideable: false,
      hiddenByDefault: false,
      srOnly: true,
      class: props.class as string | undefined,
      cell: slotOf(vnode),
      actions: true,
    }
  }
  if (vnode.type !== TableColumn)
    return null
  const field = String(props.field)
  const sortable = props.sortable
  return {
    key: field,
    label: String(props.label ?? ''),
    sort: typeof sortable === 'string' && sortable !== '' ? sortable : flag(sortable) ? field : undefined,
    firstDir: props.firstDir as SortMode | undefined,
    align: (props.align as ColumnAlign | undefined) ?? 'left',
    width: props.width as string | undefined,
    hideable: flag(props.hideable) || flag(props.hiddenByDefault),
    hiddenByDefault: flag(props.hiddenByDefault),
    srOnly: flag(props.srOnly),
    class: props.class as string | undefined,
    cell: slotOf(vnode),
    actions: false,
  }
}

function collect(nodes: VNode[], into: DataColumn[]) {
  for (const node of nodes) {
    if (node.type === Fragment && Array.isArray(node.children))
      collect(node.children as VNode[], into)
    else {
      const column = toColumn(node)
      if (column)
        into.push(column)
    }
  }
  return into
}

/** The columns declared in a table's default slot, in template order, with the actions column moved last. */
export function readColumns(nodes: VNode[] | undefined): DataColumn[] {
  const columns = collect(nodes ?? [], [])
  return [...columns.filter(column => !column.actions), ...columns.filter(column => column.actions)]
}
