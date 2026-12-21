import type { ListFilter } from './types'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, ref } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { ApiError } from '@/api/errors'
import { TooltipProvider } from '@/components/ui/tooltip'
import { useAuthStore } from '@/stores/auth'
import DataPagination from './DataPagination.vue'
import ListTable from './ListTable.vue'
import TableActions from './TableActions.vue'
import TableColumn from './TableColumn.vue'

interface Thing { id: string, name: string, kind: string }

const fetch = vi.fn()
const filters: ListFilter[] = [{ key: 'kind', label: 'Kind', options: [{ value: 'A', label: 'A' }, { value: 'B', label: 'B' }] }]

function things(page: number, count = 2): Thing[] {
  return Array.from({ length: count }, (_, index) => ({ id: `${page}-${index}`, name: `Thing ${page}.${index}`, kind: 'A' }))
}
function pageOf(items: Thing[], totalItems = 30) {
  return { items, totalItems, totalPages: Math.ceil(totalItems / 10), pageNumber: 1, pageSize: 10 }
}

const selected = ref<(string | number)[]>([])
const table = ref<{ reload: () => Promise<void> } | null>(null)

const Page = defineComponent(() => () => h(TooltipProvider, () => h(ListTable<Thing>, {
  'ref': table,
  'label': 'Things',
  'noun': ['thing', 'things'],
  'fetch': fetch,
  'filters': filters,
  'defaultSort': 'created',
  'storageKey': 'things',
  'selectable': true,
  'rowLabel': (row: Thing) => row.name,
  'selected': selected.value,
  'onUpdate:selected': (keys: (string | number)[]) => { selected.value = keys },
}, {
  'default': () => [
    h(TableActions, null, { default: ({ row }: { row: Thing }) => h('button', { 'data-test': 'open' }, `Open ${row.name}`) }),
    h(TableColumn, { field: 'name', label: 'Name', sortable: true }),
    h(TableColumn, { 'field': 'kind', 'label': 'Kind', 'sortable': '', 'first-dir': 'desc' }),
  ],
  'bulk-actions': ({ keys, rows }: { keys: string[], rows: Thing[] }) => h('span', { 'data-test': 'bulk' }, `${keys.length}:${rows.map(row => row.name).join('|')}`),
})))

async function mountAt(path = '/things') {
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/things', component: Page }] })
  await router.push(path)
  await router.isReady()
  const view = mount({ render: () => h(Page) }, { global: { plugins: [router] } })
  await flushPromises()
  return { view, router }
}

const lastRequest = () => fetch.mock.calls.at(-1)![0]

describe('ListTable', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    useAuthStore().user = { id: 'me', firstName: 'A', lastName: 'B', fullName: 'A B', email: 'a@b.c', defaultLoginPage: '/', permissions: [] }
    fetch.mockReset()
    fetch.mockImplementation(async (state: { page: number }) => pageOf(things(state.page)))
    selected.value = []
  })
  afterEach(() => localStorage.clear())

  it('asks for the first page once, with the defaults', async () => {
    await mountAt()
    expect(fetch).toHaveBeenCalledTimes(1)
    expect(lastRequest()).toEqual({ search: '', filters: {}, sort: 'created', dir: 'asc', page: 1, size: 10 })
  })

  it('reads the request from the URL, accepting only column sorts and listed filter values', async () => {
    await mountAt('/things?q=x&kind=B&sort=kind&dir=desc&page=2')
    expect(lastRequest()).toEqual({ search: 'x', filters: { kind: 'B' }, sort: 'kind', dir: 'desc', page: 2, size: 10 })

    await mountAt('/things?kind=Z&sort=secret')
    expect(lastRequest()).toMatchObject({ filters: {}, sort: 'created' })
  })

  it('sorts from a header, starting in the direction the column asks for', async () => {
    const { view, router } = await mountAt()
    await view.find('[data-test="sort-kind"]').trigger('click')
    await flushPromises()
    expect(router.currentRoute.value.query).toMatchObject({ sort: 'kind', dir: 'desc' })
    expect(lastRequest()).toMatchObject({ sort: 'kind', dir: 'desc', page: 1 })
  })

  it('pages from the footer', async () => {
    const { view } = await mountAt()
    await view.find('[aria-label="Page 2"]').trigger('click')
    await flushPromises()
    expect(lastRequest()).toMatchObject({ page: 2 })
  })

  it('puts the actions column last', async () => {
    const { view } = await mountAt()
    expect(view.findAll('th').map(cell => cell.text()).slice(1)).toEqual(['Name', 'Kind', 'Actions'])
    expect(view.find('[data-test="row"] td:last-child').text()).toBe('Open Thing 1.0')
  })

  it('shows the error with a way to try again, and reloads when asked', async () => {
    fetch.mockRejectedValueOnce(new ApiError(500, 'Error', 'Server down', [{ message: 'Server down', showToast: false } as never], false))
    const { view } = await mountAt()
    expect(view.text()).toContain('Couldn\'t load things. Server down')
    expect(view.find('th').exists()).toBe(false)

    await view.find('[data-test="retry"]').trigger('click')
    await flushPromises()
    expect(view.findAll('[data-test="row"]')).toHaveLength(2)

    await table.value!.reload()
    expect(fetch).toHaveBeenCalledTimes(3)
  })

  describe('page size', () => {
    it('remembers the chosen size for this admin and uses it next time', async () => {
      const { view, router } = await mountAt()
      view.findComponent(DataPagination).vm.$emit('update:size', 25)
      await flushPromises()
      expect(lastRequest()).toMatchObject({ size: 25 })
      expect(router.currentRoute.value.query.size).toBeUndefined()
      expect(localStorage.getItem('billing.me.things.pageSize')).toBe('25')

      await mountAt()
      expect(lastRequest()).toMatchObject({ size: 25 })
    })

    it('lets a size in the URL win over the remembered one', async () => {
      localStorage.setItem('billing.me.things.pageSize', '25')
      await mountAt('/things?size=50')
      expect(lastRequest()).toMatchObject({ size: 50 })
    })

    it('keeps each admin\'s size apart', async () => {
      localStorage.setItem('billing.someone-else.things.pageSize', '50')
      await mountAt()
      expect(lastRequest()).toMatchObject({ size: 10 })
    })
  })

  describe('selection', () => {
    it('keeps rows selected through paging, sorting, search and filters', async () => {
      const { view, router } = await mountAt()
      await view.findAll('[data-test="select-row"]')[0]!.trigger('click')

      await view.find('[aria-label="Page 2"]').trigger('click')
      await flushPromises()
      await view.findAll('[data-test="select-row"]')[1]!.trigger('click')
      await router.replace({ query: { q: 'thing', kind: 'A', sort: 'name', dir: 'desc' } })
      await flushPromises()

      expect(selected.value).toEqual(['1-0', '2-1'])
      expect(view.find('[data-test="selected-count"]').text()).toBe('2 things selected')
      expect(view.find('[data-test="bulk"]').text()).toBe('2:Thing 1.0|Thing 2.1')
    })

    it('ticks only the current page from the header and clears from the bar', async () => {
      const { view } = await mountAt()
      selected.value = ['elsewhere']
      await flushPromises()
      await view.find('[data-test="select-all"]').trigger('click')
      expect(selected.value).toEqual(['elsewhere', '1-0', '1-1'])

      await view.find('[role="region"] button').trigger('click')
      expect(selected.value).toEqual([])
      expect(view.find('[data-test="search"]').exists()).toBe(true)
    })
  })
})
