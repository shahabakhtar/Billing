import { mount } from '@vue/test-utils'
import { afterEach, describe, expect, it } from 'vitest'
import { defineComponent, h, nextTick, ref } from 'vue'
import DataTable from './DataTable.vue'
import TableActions from './TableActions.vue'
import TableColumn from './TableColumn.vue'

interface Invoice { id: string, number: string, amount: string, status: string, customer: { name: string } }

const rows: Invoice[] = [
  { id: '1', number: 'INV-1042', amount: 'PKR 7,000', status: 'Paid', customer: { name: 'Acme' } },
  { id: '2', number: 'INV-1043', amount: 'AED 2,150.00', status: 'Overdue', customer: { name: 'Globex' } },
]

const standardColumns = () => [
  h(TableColumn, { field: 'number', label: 'Invoice', sortable: true }),
  h(TableColumn, { field: 'status', label: 'Status' }),
  h(TableColumn, { field: 'amount', label: 'Amount', align: 'right' }),
]

function table(props: Record<string, unknown> = {}, slots: Record<string, unknown> = {}) {
  return mount(DataTable, { props: { label: 'Invoices', rows, ...props }, slots: { default: standardColumns, ...slots } } as never)
}

const cellTexts = (view: ReturnType<typeof mount>, row = 0) => view.findAll('[data-test="row"]')[row]!.findAll('td').map(cell => cell.text())
const headers = (view: ReturnType<typeof mount>) => view.findAll('th').map(cell => cell.text())

describe('DataTable', () => {
  it('shows a row per item with the field each column names', () => {
    const view = table()
    expect(view.findAll('[data-test="row"]')).toHaveLength(2)
    expect(cellTexts(view)).toEqual(['INV-1042', 'Paid', 'PKR 7,000'])
    expect(view.findAll('[data-test="row"]')[0]!.findAll('td')[2]!.classes()).toContain('text-right')
  })

  it('reads dot paths and centres a column when asked', () => {
    const view = table({}, { default: () => [h(TableColumn, { 'field': 'customer.name', 'label': 'Customer', 'align': 'center', 'sr-only': '' })] })
    expect(cellTexts(view)).toEqual(['Acme'])
    expect(view.find('td').classes()).toContain('text-center')
    expect(view.find('th span').classes()).toContain('sr-only')
  })

  it('lets the page fill a cell', () => {
    const view = table({}, {
      default: () => [h(TableColumn, { field: 'status', label: 'Status' }, { default: ({ row, value }: { row: Invoice, value: unknown }) => h('strong', `${row.number}: ${value}`) })],
    })
    expect(view.find('[data-test="row"] strong').text()).toBe('INV-1042: Paid')
  })

  it('keeps template order, skips columns left out with v-if, and puts the actions column last', async () => {
    const showStatus = ref(true)
    const Page = defineComponent(() => () => h(DataTable, { label: 'Invoices', rows }, {
      default: () => [
        h(TableActions, null, { default: ({ row }: { row: Invoice }) => h('button', `Open ${row.number}`) }),
        h(TableColumn, { field: 'number', label: 'Invoice' }),
        showStatus.value ? h(TableColumn, { field: 'status', label: 'Status' }) : null,
        h(TableColumn, { field: 'amount', label: 'Amount' }),
      ],
    }))
    const view = mount(Page)
    expect(headers(view)).toEqual(['Invoice', 'Status', 'Amount', 'Actions'])
    expect(cellTexts(view)).toEqual(['INV-1042', 'Paid', 'PKR 7,000', 'Open INV-1042'])

    showStatus.value = false
    await nextTick()
    expect(headers(view)).toEqual(['Invoice', 'Amount', 'Actions'])
  })

  it('sorts from a sortable header and marks the current order', async () => {
    const view = table({ sort: 'number', dir: 'desc' })
    expect(view.find('th[aria-sort="descending"]').text()).toContain('Invoice')
    expect(view.findAll('th')[1]!.attributes('aria-sort')).toBeUndefined()
    await view.find('[data-test="sort-number"]').trigger('click')
    expect(view.emitted('sort')).toEqual([['number']])
  })

  it('sorts by another key when the column names one', async () => {
    const view = table({}, { default: () => [h(TableColumn, { field: 'amount', label: 'Amount', sortable: 'total' })] })
    await view.find('[data-test="sort-amount"]').trigger('click')
    expect(view.emitted('sort')).toEqual([['total']])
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

describe('DataTable hideable columns', () => {
  afterEach(() => localStorage.clear())

  const columns = () => [
    h(TableColumn, { field: 'number', label: 'Invoice' }),
    h(TableColumn, { field: 'status', label: 'Status', hideable: true }),
    h(TableColumn, { 'field': 'amount', 'label': 'Amount', 'hidden-by-default': '' }),
  ]

  it('shows fixed and default columns, and builds the Columns menu', () => {
    const view = table({ columnsKey: 'test.columns' }, { default: columns })
    expect(headers(view)).toEqual(['Invoice', 'Status'])
    expect((view.vm as unknown as { menu: unknown }).menu).toEqual({
      options: [{ key: 'status', label: 'Status' }, { key: 'amount', label: 'Amount' }],
      defaults: { status: true, amount: false },
      fixed: ['Invoice'],
    })
  })

  it('follows the admin\'s choice and remembers it', async () => {
    const view = table({ columnsKey: 'test.columns' }, { default: columns })
    ;(view.vm as unknown as { visibility: Record<string, boolean> }).visibility = { status: false, amount: true }
    await nextTick()
    expect(headers(view)).toEqual(['Invoice', 'Amount'])
    expect(headers(table({ columnsKey: 'test.columns' }, { default: columns }))).toEqual(['Invoice', 'Amount'])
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

  it('puts a named checkbox first in each row', () => {
    const view = selectable()
    expect(view.findAll('[data-test="select-row"]').map(box => box.attributes('aria-label'))).toEqual(['Select INV-1042', 'Select INV-1043'])
    expect(view.find('[data-test="select-all"]').attributes('aria-label')).toBe('Select all invoices on this page')
    expect(view.find('[data-test="row"] td').find('[data-test="select-row"]').exists()).toBe(true)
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

  it('clears the page from the header when all rows are selected, keeping other pages\' keys', async () => {
    const view = selectable(['1', '2', 'elsewhere'])
    expect(view.find('[data-test="select-all"]').attributes('data-state')).toBe('checked')
    await view.find('[data-test="select-all"]').trigger('click')
    expect(emitted(view)).toEqual(['elsewhere'])
  })

  it('has no checkboxes unless asked', () => {
    expect(table().find('[data-test="select-all"]').exists()).toBe(false)
  })
})
