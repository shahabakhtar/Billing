<script setup lang="ts">
import type { DataColumn } from '@/components/data/columns'
import type { Region, RegionSort } from '@/services/regions'
import { Ellipsis, Plus, RefreshCw } from '@lucide/vue'
import { computed, ref } from 'vue'
import { toast } from 'vue-sonner'
import { ApiError } from '@/api/errors'
import DataPagination from '@/components/data/DataPagination.vue'
import DataTable from '@/components/data/DataTable.vue'
import SearchInput from '@/components/data/SearchInput.vue'
import StatusCapsule from '@/components/display/StatusCapsule.vue'
import StatusDot from '@/components/display/StatusDot.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import ConfirmDialog from '@/components/feedback/ConfirmDialog.vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import PageHeader from '@/components/page/PageHeader.vue'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuSeparator, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip'
import { useListPage } from '@/composables/useListPage'
import { Permissions } from '@/lib/permissions'
import { listRegions, setDefaultRegion } from '@/services/regions'
import { useAuthStore } from '@/stores/auth'
import RegionCountriesDialog from '../components/RegionCountriesDialog.vue'
import RegionCountriesPopover from '../components/RegionCountriesPopover.vue'
import RegionDialog from '../components/RegionDialog.vue'
import RegionGatewaysDialog from '../components/RegionGatewaysDialog.vue'
import { pageSizes, regionListQuery } from '../listQuery'

const auth = useAuthStore()
const canCreate = computed(() => auth.can(Permissions.RegionsCreate))
const canUpdate = computed(() => auth.can(Permissions.RegionsUpdate))

const list = useListPage(regionListQuery, listRegions)
const { state, searchText, items, totalItems, totalPages, hasFilters, loading, loaded, error } = list

const columns: DataColumn<RegionSort>[] = [
  { key: 'name', label: 'Region', sort: 'name' },
  { key: 'currency', label: 'Currency', sort: 'currency', class: 'tabular-nums' },
  { key: 'countries', label: 'Countries' },
  { key: 'gateways', label: 'Gateways', class: 'whitespace-normal' },
  { key: 'status', label: 'Status', sort: 'status' },
  ...(canUpdate.value ? [{ key: 'actions', label: 'Actions', align: 'right', class: 'w-12', srOnly: true } as DataColumn<RegionSort>] : []),
]

function gatewayWarning(region: Region) {
  if (!region.hasOnlineGateway) return 'No online gateway'
  if (!region.hasActiveOnlineGateway) return 'No online gateway enabled'
  return ''
}

const rows = computed(() => items.value.map(region => ({
  ...region,
  warning: gatewayWarning(region),
  noCountryText: region.isDefault ? 'Every country not in another region' : 'No countries yet',
  countrySummary: region.countries.length
    ? region.countries.map(country => country.name).join(', ')
    : (region.isDefault ? 'Every country not in another region' : 'No countries yet'),
})))

// ── Windows ──
const createOpen = ref(false)
const editFor = ref<string | null>(null)
const countriesFor = ref<string | null>(null)
const gatewaysFor = ref<string | null>(null)
const defaultFor = ref<Region | null>(null)
const settingDefault = ref(false)
const defaultError = ref<string | null>(null)

const currentDefaultName = computed(() => items.value.find(region => region.isDefault)?.name)

function askDefault(region: Region) {
  defaultError.value = null
  defaultFor.value = region
}

async function makeDefault() {
  if (!defaultFor.value) return
  settingDefault.value = true
  defaultError.value = null
  try {
    const region = await setDefaultRegion(defaultFor.value.id)
    toast.success(`${region.name} is now the default region`)
    defaultFor.value = null
    await list.reload()
  }
  catch (failure) {
    defaultError.value = failure instanceof ApiError ? failure.message : 'Something went wrong. Please try again.'
  }
  finally {
    settingDefault.value = false
  }
}

function saved() {
  createOpen.value = false
  editFor.value = null
  list.reload()
}
</script>

<template>
  <PageHeader
    title="Regions"
    description="A region sets the currency and the ways to pay for the countries in it. A country in no region uses the default region."
  >
    <template v-if="canCreate" #actions>
      <Button data-test="create-region" @click="createOpen = true">
        <Plus aria-hidden="true" />
        Create region
      </Button>
    </template>
  </PageHeader>

  <Card aria-label="Regions list">
    <div class="flex flex-wrap items-center gap-2 border-b border-line-soft px-4 py-3">
      <SearchInput v-model="searchText" label="Search regions" placeholder="Search region or country" data-test="search" />
      <button
        v-if="hasFilters"
        type="button"
        class="h-9 px-1.5 text-[13px] font-medium text-muted-foreground underline underline-offset-3 hover:text-foreground"
        @click="list.clearFilters"
      >
        Clear search
      </button>
    </div>

    <AppAlert v-if="error" variant="danger" :title="`Couldn't load regions. ${error}`" class="m-4">
      <template #action>
        <Tooltip>
          <TooltipTrigger as-child>
            <Button variant="ghost" size="icon-xs" aria-label="Try again" @click="list.reload">
              <RefreshCw />
            </Button>
          </TooltipTrigger>
          <TooltipContent>Try again</TooltipContent>
        </Tooltip>
      </template>
    </AppAlert>

    <DataTable
      label="Regions"
      :columns="columns"
      :rows="rows"
      :loading="loading"
      :loaded="loaded"
      :sort="state.sort"
      :dir="state.dir"
      @sort="list.sortBy"
    >
      <template #cell-name="{ row }">
        <span class="flex flex-wrap items-center gap-2">
          <span class="font-medium">{{ row.name }}</span>
          <Badge v-if="row.isDefault" data-test="default-badge">Default</Badge>
        </span>
      </template>
      <template #cell-countries="{ row }">
        <RegionCountriesPopover
          v-if="row.countries.length"
          :region-name="row.name"
          :countries="row.countries"
          :can-manage="canUpdate"
          @manage="countriesFor = row.id"
        />
        <span v-else class="text-[13px] text-muted-foreground">{{ row.noCountryText }}</span>
      </template>
      <template #cell-gateways="{ row }">
        <div class="flex max-w-[300px] flex-wrap gap-1.5">
          <StatusCapsule
            v-for="gateway in row.gateways"
            :key="gateway.gatewayId"
            :on="gateway.isEnabled && gateway.gatewayIsActive"
            :title="gateway.isEnabled && gateway.gatewayIsActive ? 'Enabled' : 'Disabled'"
          >
            {{ gateway.name }}
          </StatusCapsule>
        </div>
      </template>
      <template #cell-status="{ row }">
        <span class="flex flex-col gap-1">
          <span class="inline-flex items-center gap-2">
            <StatusDot :tone="row.isActive ? 'success' : 'neutral'" />
            {{ row.isActive ? 'Active' : 'Inactive' }}
          </span>
          <span v-if="row.warning" class="inline-flex items-center gap-2 text-[13px]" data-test="gateway-warning">
            <StatusDot tone="warning" />
            {{ row.warning }}
          </span>
        </span>
      </template>
      <template #cell-actions="{ row }">
        <DropdownMenu>
          <DropdownMenuTrigger as-child>
            <Button variant="ghost" size="icon-sm" :aria-label="`Actions for ${row.name}`" :data-test="`actions-${row.code}`">
              <Ellipsis />
            </Button>
          </DropdownMenuTrigger>
          <DropdownMenuContent align="end" class="w-[240px]">
            <DropdownMenuItem :data-test="`edit-${row.code}`" @select="editFor = row.id">Edit region</DropdownMenuItem>
            <DropdownMenuSeparator />
            <DropdownMenuItem @select="countriesFor = row.id">Add or remove countries</DropdownMenuItem>
            <DropdownMenuItem @select="gatewaysFor = row.id">Add or remove gateways</DropdownMenuItem>
            <DropdownMenuSeparator />
            <DropdownMenuItem v-if="!row.isDefault" data-test="set-default" @select="askDefault(row)">Set as default region</DropdownMenuItem>
            <p v-else class="px-2.5 py-1.5 text-xs leading-normal text-muted-foreground">
              This is the default region. To change it, set another region as the default.
            </p>
          </DropdownMenuContent>
        </DropdownMenu>
      </template>

      <template #mobile="{ row }">
        <div class="flex flex-col gap-2">
          <div class="flex flex-wrap items-center gap-2">
            <span class="flex-1 font-medium">{{ row.name }}</span>
            <Badge v-if="row.isDefault">Default</Badge>
            <span class="text-[13px] text-muted-foreground tabular-nums">{{ row.currency }}</span>
          </div>
          <div class="text-[13px] text-muted-foreground">{{ row.countrySummary }}</div>
          <div class="flex flex-wrap gap-1.5">
            <StatusCapsule v-for="gateway in row.gateways" :key="gateway.gatewayId" :on="gateway.isEnabled && gateway.gatewayIsActive">
              {{ gateway.name }}
            </StatusCapsule>
          </div>
          <span v-if="row.warning" class="inline-flex items-center gap-2 text-[13px]">
            <StatusDot tone="warning" />
            {{ row.warning }}
          </span>
          <div v-if="canUpdate" class="flex flex-wrap gap-2">
            <Button size="sm" variant="outline" @click="editFor = row.id">Edit</Button>
            <Button size="sm" variant="outline" @click="countriesFor = row.id">Countries</Button>
            <Button size="sm" variant="outline" @click="gatewaysFor = row.id">Gateways</Button>
            <Button v-if="!row.isDefault" size="sm" variant="outline" @click="askDefault(row)">Set as default</Button>
          </div>
        </div>
      </template>

      <template #empty>
        <template v-if="!error">
          <EmptyState v-if="hasFilters" :title="`No region matches &quot;${state.search}&quot;`" description="Search looks at region names and the countries in each region.">
            <Button variant="outline" @click="list.clearFilters">Clear search</Button>
          </EmptyState>
          <EmptyState v-else title="No regions yet" description="Create the first region. It becomes the default for every country." />
        </template>
      </template>
    </DataTable>

    <DataPagination
      v-if="loaded && totalItems > 0"
      :page="state.page"
      :total-pages="totalPages"
      :total-items="totalItems"
      :page-count="items.length"
      :size="state.size"
      :sizes="pageSizes"
      :noun="['region', 'regions']"
      @update:page="page => list.update({ page })"
      @update:size="size => list.update({ size })"
    />
  </Card>

  <RegionDialog :open="createOpen || !!editFor" :region-id="editFor" @saved="saved" @cancel="createOpen = false; editFor = null" />
  <RegionCountriesDialog :open="!!countriesFor" :region-id="countriesFor" @changed="list.reload" @close="countriesFor = null" />
  <RegionGatewaysDialog :open="!!gatewaysFor" :region-id="gatewaysFor" @changed="list.reload" @close="gatewaysFor = null" />
  <ConfirmDialog
    :open="!!defaultFor"
    :title="`Make ${defaultFor?.name} the default region?`"
    :description="`${currentDefaultName ?? 'The current default region'} stops being the default. Organizations in countries that aren't in any region will be priced in ${defaultFor?.name} (${defaultFor?.currency}) from their next renewal or plan change. Running subscriptions keep their price.`"
    confirm-text="Make default"
    :loading="settingDefault"
    :error="defaultError"
    @confirm="makeDefault"
    @cancel="defaultFor = null"
  />
</template>
