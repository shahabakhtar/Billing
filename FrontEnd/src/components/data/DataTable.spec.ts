import type { DataColumn } from './columns'
import { mount } from '@vue/test-utils'
import { afterEach, describe, expect, it } from 'vitest'
import { h } from 'vue'
import { useTableColumns } from '@/composables/useTableColumns'
import DataTable from './DataTable.vue'

interface Invoice { id: string, number: string, amount: string, status: string }

const columns: DataColumn<'number'>[] = [
  { key: 'number', label: 'Invoice', sort: 'number' },
  { key: 'status', label: 'Status' },
  { key: 'amount', label: 'Amount', align: 'right' },
]
const rows: Invoice[] = [
  { id: '1', number: 'INV-1042', amount: 'PKR 7,000', status: 'Paid' },
  { id: '2', number: 'INV-1043', amount: 'AED 2,150.00', status: 'Overdue' },
]

function table(props: Record<string, unknown> = {}, slots: Record<string, unknown> = {}) {
  return mount(DataTable, { props: { label: 'Invoices', columns, rows, ...props }, slots } as never)
}

describe('DataTable', () => {
  it('shows a row per item with the field each column names', () => {
    const view = table()
    const found = view.findAll('[data-test="row"]')
    expect(found).toHaveLength(2)
    expect(found[0]!.findAll('td').map(cell => cell.text())).toEqual(['INV-1042', 'Paid', 'PKR 7,000'])
    expect(found[0]!.findAll('td')[2]!.classes()).toContain('text-right')
  })

  it('lets the page fill a cell', () => {
    const view = table({}, { 'cell-status': ({ row }: { row: Invoice }) => h('strong', `${row.status}!`) })
    expect(view.find('[data-test="row"] strong').text()).toBe('Paid!')
  })

  it('sorts from a sortable header and marks the current order', async () => {
    const view = table({ sort: 'number', dir: 'desc' })
    expect(view.find('th[aria-sort="descending"]').text()).toContain('Invoice')
    expect(view.findAll('th')[1]!.attributes('aria-sort')).toBeUndefined()
    await view.find('[data-test="sort-number"]').trigger('click')
    expect(view.emitted('sort')).toEqual([['number']])
  })

  it('shows placeholders on the first load, then dims old rows on later loads', () => {
    expect(table({ loading: true, loaded: false, rows: [] }).findAll('tbody tr')).toHaveLength(5)
    const reloading = table({ loading: true, loaded: true })
    expect(reloading.findAll('[data-test="row"]')).toHaveLength(2)
    expect(reloading.find('table').classes()).toContain('opacity-60')
  })

  it('shows the empty slot only once loaded with nothing to show', () => {
    const empty = { empty: () => h('p', { 'data-test': 'empty' }, 'No invoices') }
    expect(table({ rows: [] }, empty).find('[data-test="empty"]').exists()).toBe(true)
    expect(table({ rows: [], loading: true, loaded: false }, empty).find('[data-test="empty"]').exists()).toBe(false)
    expect(table({}, empty).find('[data-test="empty"]').exists()).toBe(false)
  })

  it('adds a phone list when the page gives one', () => {
    const view = table({}, { mobile: ({ row }: { row: Invoice }) => h('span', row.number) })
    expect(view.findAll('ul li').map(item => item.text())).toEqual(['INV-1042', 'INV-1043'])
    expect(view.find('div.overflow-x-auto').classes()).toContain('hidden')
  })
})

describe('DataTable selection', () => {
  function selectable(selected: string[] = []) {
    return table({
      'selectable': true,
      'selected': selected,
      'rowLabel': (row: Invoice) => row.number,
      'onUpdate:selected': () => {},
    })
  }
  const emitted = (view: ReturnType<typeof table>) => view.emitted('update:selected')?.at(-1)?.[0]

  it('adds a named checkbox to each row', () => {
    const view = selectable()
    expect(view.findAll('[data-test="select-row"]').map(box => box.attributes('aria-label'))).toEqual(['Select INV-1042', 'Select INV-1043'])
    expect(view.find('[data-test="select-all"]').attributes('aria-label')).toBe('Select all invoices on this page')
  })

  it('selects and unselects a row by its key', async () => {
    const view = selectable(['2'])
    await view.findAll('[data-test="select-row"]')[0]!.trigger('click')
    expect(emitted(view)).toEqual(['2', '1'])
    expect(view.findAll('[data-test="row"]')[1]!.attributes('data-selected')).toBe('true')
  })

  it('shows a partly selected page and selects the rest from the header', async () => {
    const view = selectable(['1'])
    expect(view.find('[data-test="select-all"]').attributes('data-state')).toBe('indeterminate')
    await view.find('[data-test="select-all"]').trigger('click')
    expect(emitted(view)).toEqual(['1', '2'])
  })

  it('clears the page from the header when all rows are selected, keeping other keys', async () => {
    const view = selectable(['1', '2', 'elsewhere'])
    expect(view.find('[data-test="select-all"]').attributes('data-state')).toBe('checked')
    await view.find('[data-test="select-all"]').trigger('click')
    expect(emitted(view)).toEqual(['elsewhere'])
  })

  it('has no checkboxes unless asked', () => {
    expect(table().find('[data-test="select-all"]').exists()).toBe(false)
  })
})

describe('useTableColumns', () => {
  afterEach(() => localStorage.clear())

  const all: DataColumn[] = [
    { key: 'name', label: 'Name' },
    { key: 'role', label: 'Role', hideable: true },
    { key: 'phone', label: 'Phone', hiddenByDefault: true },
  ]

  it('shows fixed and default columns, and builds the Columns menu', () => {
    const { visible, menu } = useTableColumns('test.columns', all)
    expect(visible.value.map(column => column.key)).toEqual(['name', 'role'])
    expect(menu).toEqual({
      options: [{ key: 'role', label: 'Role' }, { key: 'phone', label: 'Phone' }],
      defaults: { role: true, phone: false },
      fixed: ['Name'],
    })
  })

  it('follows the admin\'s choice', () => {
    const { visible, visibility } = useTableColumns('test.columns', all)
    visibility.value = { role: false, phone: true }
    expect(visible.value.map(column => column.key)).toEqual(['name', 'phone'])
  })
})
