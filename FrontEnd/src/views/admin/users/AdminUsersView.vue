<script setup lang="ts">
import type { AdminUser, AdminUserListState, AdminUserSort, AdminUserStatus } from '@/services/adminUsers'
import { useDebounceFn, useLocalStorage } from '@vueuse/core'
import { ArrowDown, ArrowUp, ArrowUpDown, ChevronDown, ChevronLeft, ChevronRight, CircleAlert, CirclePlus, Columns3, Search } from '@lucide/vue'
import { computed, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { Button } from '@/components/ui/button'
import {
  DropdownMenu,
  DropdownMenuCheckboxItem,
  DropdownMenuContent,
  DropdownMenuLabel,
  DropdownMenuRadioGroup,
  DropdownMenuRadioItem,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { ApiError } from '@/api/errors'
import { formatRecent, initials } from '@/lib/format'
import { hasActiveFilters, nextSort, parseListQuery, toListQuery } from '@/lib/listQuery'
import { pageItems } from '@/lib/pagination'
import { listAdminUsers } from '@/services/adminUsers'
import { useAuthStore } from '@/stores/auth'
import { adminUserListQuery, pageSizes, statusFilters } from './listQuery'

const auth = useAuthStore()
const route = useRoute()
const router = useRouter()

// ── List state lives in the URL ──────────────────────────────────────────────
const state = computed(() => parseListQuery(route.query, adminUserListQuery))

function update(change: Partial<AdminUserListState>, resetPage = true) {
  const next = { ...state.value, ...change, ...(resetPage && !('page' in change) ? { page: 1 } : {}) }
  return router.replace({ query: toListQuery(next, adminUserListQuery) })
}

const searchText = ref(state.value.search)
const applySearch = useDebounceFn((value: string) => update({ search: value }), 300)
watch(searchText, value => applySearch(value))
// Back/forward or "Clear filters" changes the URL; keep the box in step.
watch(() => state.value.search, (value) => {
  if (value !== searchText.value.trim())
    searchText.value = value
})

const hasFilters = computed(() => hasActiveFilters(state.value))

function clearFilters() {
  searchText.value = ''
  return update({ search: '', filters: {} })
}

// ── Loading ──────────────────────────────────────────────────────────────────
const users = ref<AdminUser[]>([])
const total = ref(0)
const totalPages = ref(1)
const loading = ref(true)
const loaded = ref(false)
const error = ref<string | null>(null)
let latest = 0

async function load() {
  const request = state.value
  const ticket = ++latest
  loading.value = true
  error.value = null
  try {
    const page = await listAdminUsers(request)
    if (ticket !== latest)
      return
    users.value = page.items
    total.value = page.totalItems
    totalPages.value = Math.max(1, page.totalPages)
    loaded.value = true
    // A shared link or a narrower filter can point past the last page.
    if (page.totalItems > 0 && request.page > page.totalPages)
      await update({ page: page.totalPages }, false)
  }
  catch (failure) {
    if (ticket !== latest)
      return
    error.value = failure instanceof ApiError ? failure.message : 'Something went wrong. Please try again.'
  }
  finally {
    if (ticket === latest)
      loading.value = false
  }
}

watch(() => JSON.stringify(state.value), load, { immediate: true })

// ── Columns ──────────────────────────────────────────────────────────────────
type OptionalColumn = 'role' | 'status' | 'lastLogin' | 'phone'
const defaultColumns: Record<OptionalColumn, boolean> = { role: true, status: true, lastLogin: true, phone: false }
const columns = useLocalStorage<Record<OptionalColumn, boolean>>('billing.adminUsers.columns', { ...defaultColumns }, { mergeDefaults: true })
const columnOptions: { key: OptionalColumn, label: string }[] = [
  { key: 'role', label: 'Role' },
  { key: 'status', label: 'Status' },
  { key: 'lastLogin', label: 'Last sign-in' },
  { key: 'phone', label: 'Phone' },
]
const visibleColumnCount = computed(() => 2 + columnOptions.filter(column => columns.value[column.key]).length)

// ── Sorting ──────────────────────────────────────────────────────────────────
function sortBy(column: AdminUserSort) {
  return update(nextSort(state.value, column, adminUserListQuery))
}

function ariaSort(column: AdminUserSort) {
  if (state.value.sort !== column)
    return 'none'
  return state.value.dir === 'asc' ? 'ascending' : 'descending'
}

function sortIcon(column: AdminUserSort) {
  if (state.value.sort !== column)
    return ArrowUpDown
  return state.value.dir === 'asc' ? ArrowUp : ArrowDown
}

// ── Status filter ────────────────────────────────────────────────────────────
const statusValue = computed({
  get: () => state.value.filters.status ?? 'any',
  set: (value: string) => update({ filters: { ...state.value.filters, status: value === 'any' ? undefined : value as AdminUserStatus } }),
})

const statusDot: Record<AdminUserStatus, string> = {
  Active: 'rounded-full bg-c1',
  Invited: 'rounded-full ring-[1.5px] ring-c2 ring-inset',
  Locked: 'rounded-[2px] bg-c2',
  Archived: 'rounded-full bg-c3',
  None: 'rounded-full bg-c3',
}

function statusNote(user: AdminUser) {
  if (user.status !== 'Locked')
    return ''
  return user.lockReason === 'TooManyAttempts' ? 'After 5 wrong passwords' : 'Locked by an admin'
}

// ── Rows ─────────────────────────────────────────────────────────────────────
const rows = computed(() => users.value.map(user => ({
  ...user,
  name: user.fullName || user.email,
  initials: initials(user.firstName, user.lastName) || initials(user.email),
  isYou: user.id === auth.user?.id,
  note: statusNote(user),
  lastSignIn: user.lastLogin ? formatRecent(user.lastLogin) : 'Not signed in yet',
})))

// ── Paging ───────────────────────────────────────────────────────────────────
const firstShown = computed(() => (state.value.page - 1) * state.value.size + 1)
const lastShown = computed(() => Math.min(total.value, firstShown.value + users.value.length - 1))
const pages = computed(() => pageItems(Math.min(state.value.page, totalPages.value), totalPages.value))
const countText = computed(() => total.value === 0
  ? 'No admin users'
  : `Showing ${firstShown.value}–${lastShown.value} of ${total.value} admin ${total.value === 1 ? 'user' : 'users'}`)

const sizeValue = computed({
  get: () => String(state.value.size),
  set: (value: string) => update({ size: Number(value) }),
})
</script>

<template>
  <div class="flex w-full flex-col gap-5 px-4 pt-4 pb-8 md:px-7 md:pt-6 md:pb-10">
    <div class="flex flex-wrap items-end justify-between gap-3">
      <div>
        <h1 class="text-[22px] font-semibold tracking-[-0.015em] md:text-[26px]">
          Admin users
        </h1>
        <p class="mt-1 max-w-[640px] text-sm leading-normal text-muted-foreground">
          People who can sign in to this admin portal. New admins get an email invitation and set their own password.
        </p>
      </div>
    </div>

    <section aria-label="Admin users list" class="flex min-w-0 flex-col rounded-xl border bg-card shadow-xs">
      <!-- Toolbar -->
      <div class="flex flex-wrap items-center justify-between gap-2 border-b border-line-soft px-4 py-3">
        <div class="flex flex-wrap items-center gap-2">
          <label class="flex h-9 w-full items-center gap-2 rounded-lg border bg-card px-2.5 text-muted-foreground focus-within:border-ring sm:w-[260px]">
            <Search class="size-[15px] shrink-0" aria-hidden="true" />
            <span class="sr-only">Search admin users</span>
            <input
              v-model="searchText"
              type="search"
              placeholder="Search name, email or phone"
              class="min-w-0 flex-1 bg-transparent text-[13px] text-foreground outline-none placeholder:text-muted-foreground"
              data-test="search"
            >
          </label>

          <DropdownMenu>
            <DropdownMenuTrigger as-child>
              <button
                type="button"
                :class="[
                  'inline-flex h-9 items-center gap-1.5 rounded-lg border bg-card px-3 text-[13px] whitespace-nowrap hover:bg-accent',
                  state.filters.status ? 'border-foreground' : 'border-dashed border-c2',
                ]"
                data-test="status-filter"
              >
                <CirclePlus v-if="!state.filters.status" class="size-3.5" aria-hidden="true" />
                Status
                <template v-if="state.filters.status">
                  <span class="h-4 w-px bg-border" aria-hidden="true" />
                  <span class="font-medium">{{ state.filters.status }}</span>
                </template>
                <ChevronDown class="size-3.5 text-muted-foreground" aria-hidden="true" />
              </button>
            </DropdownMenuTrigger>
            <DropdownMenuContent align="start" class="w-[220px]">
              <DropdownMenuLabel>Filter by status</DropdownMenuLabel>
              <DropdownMenuRadioGroup v-model="statusValue">
                <DropdownMenuRadioItem value="any">
                  Any status
                </DropdownMenuRadioItem>
                <DropdownMenuRadioItem v-for="option in statusFilters" :key="option" :value="option">
                  <span :class="['size-[7px] shrink-0', statusDot[option]]" aria-hidden="true" />
                  {{ option }}
                </DropdownMenuRadioItem>
              </DropdownMenuRadioGroup>
            </DropdownMenuContent>
          </DropdownMenu>

          <button
            v-if="hasFilters"
            type="button"
            class="h-9 px-1.5 text-[13px] font-medium text-muted-foreground underline underline-offset-3 hover:text-foreground"
            @click="clearFilters"
          >
            Clear filters
          </button>
        </div>

        <DropdownMenu>
          <DropdownMenuTrigger as-child>
            <Button variant="outline" size="sm" class="hidden md:inline-flex">
              <Columns3 aria-hidden="true" />
              Columns
            </Button>
          </DropdownMenuTrigger>
          <DropdownMenuContent align="end" class="w-[200px]">
            <DropdownMenuLabel>Show columns</DropdownMenuLabel>
            <DropdownMenuCheckboxItem :model-value="true" disabled>
              Name
            </DropdownMenuCheckboxItem>
            <DropdownMenuCheckboxItem
              v-for="column in columnOptions"
              :key="column.key"
              :model-value="columns[column.key]"
              @select.prevent
              @update:model-value="(on: boolean) => (columns[column.key] = on)"
            >
              {{ column.label }}
            </DropdownMenuCheckboxItem>
            <DropdownMenuSeparator />
            <button
              type="button"
              class="w-full rounded-md px-1.5 py-1 text-left text-[13px] text-muted-foreground hover:bg-accent hover:text-foreground"
              @click="columns = { ...defaultColumns }"
            >
              Reset to default
            </button>
          </DropdownMenuContent>
        </DropdownMenu>
      </div>

      <div v-if="error" role="alert" class="m-4 flex flex-wrap items-center gap-2.5 rounded-xl border border-danger bg-danger-soft px-3.5 py-3 text-sm">
        <CircleAlert class="size-[18px] shrink-0 text-danger" aria-hidden="true" />
        <span class="flex-1 font-semibold text-danger">Couldn't load admin users. {{ error }}</span>
        <Button variant="outline" size="sm" @click="load">
          Try again
        </Button>
      </div>

      <!-- Table (tablet and up) -->
      <div class="relative hidden overflow-x-auto md:block" :aria-busy="loading">
        <table class="w-full text-sm tabular" :class="loading && loaded ? 'opacity-60 transition-opacity' : ''">
          <thead>
            <tr class="border-b text-left text-[13px] text-muted-foreground">
              <th scope="col" class="px-4 py-2.5 font-medium" :aria-sort="ariaSort('name')">
                <button type="button" class="inline-flex items-center gap-1 hover:text-foreground" data-test="sort-name" @click="sortBy('name')">
                  Name
                  <component :is="sortIcon('name')" class="size-3.5" aria-hidden="true" />
                </button>
              </th>
              <th v-if="columns.role" scope="col" class="px-4 py-2.5 font-medium">
                Role
              </th>
              <th v-if="columns.status" scope="col" class="px-4 py-2.5 font-medium">
                Status
              </th>
              <th v-if="columns.lastLogin" scope="col" class="px-4 py-2.5 font-medium" :aria-sort="ariaSort('lastLogin')">
                <button type="button" class="inline-flex items-center gap-1 hover:text-foreground" data-test="sort-last" @click="sortBy('lastLogin')">
                  Last sign-in
                  <component :is="sortIcon('lastLogin')" class="size-3.5" aria-hidden="true" />
                </button>
              </th>
              <th v-if="columns.phone" scope="col" class="px-4 py-2.5 font-medium">
                Phone
              </th>
            </tr>
          </thead>
          <tbody v-if="!loaded && loading">
            <tr v-for="index in 5" :key="index" class="border-b border-line-soft">
              <td :colspan="visibleColumnCount - 1" class="px-4 py-3">
                <div class="flex items-center gap-3">
                  <span class="size-[34px] animate-pulse rounded-full bg-muted" />
                  <span class="h-3.5 w-48 animate-pulse rounded bg-muted" />
                </div>
              </td>
            </tr>
          </tbody>
          <tbody v-else>
            <tr v-for="user in rows" :key="user.id" class="border-b border-line-soft last:border-0 hover:bg-accent" data-test="row">
              <td class="px-4 py-3">
                <div class="flex items-center gap-3">
                  <span class="flex size-[34px] shrink-0 items-center justify-center rounded-full border bg-muted text-xs font-semibold" aria-hidden="true">
                    {{ user.initials }}
                  </span>
                  <div class="flex min-w-0 flex-col">
                    <span class="flex items-center gap-2 font-medium">
                      {{ user.name }}
                      <span v-if="user.isYou" class="rounded-md border px-2 py-px text-xs font-medium text-muted-foreground">You</span>
                    </span>
                    <span class="truncate text-[13px] text-muted-foreground">{{ user.email }}</span>
                  </div>
                </div>
              </td>
              <td v-if="columns.role" class="px-4 py-3">
                {{ user.roleName || 'No role' }}
              </td>
              <td v-if="columns.status" class="px-4 py-3">
                <div class="flex flex-col gap-0.5">
                  <span class="inline-flex items-center gap-2">
                    <span :class="['size-[7px] shrink-0', statusDot[user.status]]" aria-hidden="true" />
                    {{ user.status }}
                  </span>
                  <span v-if="user.note" class="pl-[15px] text-xs text-muted-foreground">{{ user.note }}</span>
                </div>
              </td>
              <td v-if="columns.lastLogin" class="px-4 py-3 text-muted-foreground">
                {{ user.lastSignIn }}
              </td>
              <td v-if="columns.phone" class="px-4 py-3 text-muted-foreground">
                {{ user.phoneNumber || '—' }}
              </td>
            </tr>
          </tbody>
        </table>
      </div>

      <!-- List (phones) -->
      <ul class="md:hidden" :aria-busy="loading">
        <li v-for="user in rows" :key="user.id" class="flex flex-col gap-2 border-b border-line-soft px-4 py-3.5 last:border-0">
          <div class="flex items-center gap-3">
            <span class="flex size-[34px] shrink-0 items-center justify-center rounded-full border bg-muted text-xs font-semibold" aria-hidden="true">
              {{ user.initials }}
            </span>
            <div class="flex min-w-0 flex-1 flex-col">
              <span class="flex items-center gap-2 font-medium">
                {{ user.name }}
                <span v-if="user.isYou" class="rounded-md border px-2 py-px text-xs font-medium text-muted-foreground">You</span>
              </span>
              <span class="truncate text-[13px] text-muted-foreground">{{ user.email }}</span>
            </div>
          </div>
          <div class="flex flex-wrap items-center gap-x-3.5 gap-y-1.5 pl-[46px] text-[13px] text-muted-foreground">
            <span class="inline-flex items-center gap-2 text-foreground">
              <span :class="['size-[7px] shrink-0', statusDot[user.status]]" aria-hidden="true" />
              {{ user.status }}
            </span>
            <span>{{ user.roleName || 'No role' }}</span>
            <span>{{ user.lastLogin ? `Signed in ${user.lastSignIn}` : 'Never signed in' }}</span>
          </div>
        </li>
      </ul>

      <!-- Empty -->
      <div v-if="loaded && !error && total === 0" class="flex flex-col items-center gap-1.5 px-4 py-14 text-center" data-test="empty">
        <template v-if="hasFilters">
          <span class="text-[15px] font-medium">No admin users match these filters</span>
          <span class="text-[13px] text-muted-foreground">Search looks at names, email addresses and phone numbers.</span>
          <Button variant="outline" class="mt-1.5" @click="clearFilters">
            Clear filters
          </Button>
        </template>
        <span v-else class="text-[15px] font-medium">No admin users yet</span>
      </div>

      <!-- Footer -->
      <div v-if="loaded && total > 0" class="flex flex-wrap items-center justify-between gap-3 border-t border-line-soft px-4 py-2.5 text-[13px] text-muted-foreground tabular">
        <span data-test="count">{{ countText }}</span>
        <div class="flex flex-wrap items-center gap-3">
          <div class="hidden items-center gap-2 md:flex">
            <span>Rows per page</span>
            <DropdownMenu>
              <DropdownMenuTrigger as-child>
                <Button variant="outline" size="sm">
                  {{ state.size }}
                  <ChevronDown class="size-3" aria-hidden="true" />
                </Button>
              </DropdownMenuTrigger>
              <DropdownMenuContent align="end" class="min-w-[110px]">
                <DropdownMenuRadioGroup v-model="sizeValue">
                  <DropdownMenuRadioItem v-for="size in pageSizes" :key="size" :value="String(size)">
                    {{ size }}
                  </DropdownMenuRadioItem>
                </DropdownMenuRadioGroup>
              </DropdownMenuContent>
            </DropdownMenu>
          </div>
          <nav class="flex items-center gap-1" aria-label="Pages">
            <Button variant="outline" size="icon-sm" :disabled="state.page <= 1" aria-label="Previous page" @click="update({ page: state.page - 1 }, false)">
              <ChevronLeft aria-hidden="true" />
            </Button>
            <template v-for="(item, index) in pages" :key="index">
              <span v-if="item === 'gap'" class="px-1" aria-hidden="true">…</span>
              <button
                v-else
                type="button"
                :class="[
                  'h-8 min-w-8 rounded-lg border px-2 text-[13px]',
                  item === state.page ? 'border-primary bg-primary text-primary-foreground' : 'bg-card text-foreground hover:bg-accent',
                ]"
                :aria-current="item === state.page ? 'page' : undefined"
                :aria-label="`Page ${item}`"
                @click="update({ page: item }, false)"
              >
                {{ item }}
              </button>
            </template>
            <Button variant="outline" size="icon-sm" :disabled="state.page >= totalPages" aria-label="Next page" @click="update({ page: state.page + 1 }, false)">
              <ChevronRight aria-hidden="true" />
            </Button>
          </nav>
        </div>
      </div>
    </section>
  </div>
</template>
