<script setup lang="ts">
import type { Region, RegionListState } from '@/services/regions'
import { Ellipsis, Plus } from '@lucide/vue'
import { computed, ref } from 'vue'
import { toast } from 'vue-sonner'
import { ApiError } from '@/api/errors'
import { tableColumns } from '@/components/data/columns'
import ListTable from '@/components/data/ListTable.vue'
import StatusCapsule from '@/components/display/StatusCapsule.vue'
import StatusDot from '@/components/display/StatusDot.vue'
import ConfirmDialog from '@/components/feedback/ConfirmDialog.vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import PageHeader from '@/components/page/PageHeader.vue'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuSeparator, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { Permissions } from '@/lib/permissions'
import { listRegions, setDefaultRegion } from '@/services/regions'
import { useAuthStore } from '@/stores/auth'
import RegionCountriesDialog from '../components/RegionCountriesDialog.vue'
import RegionCountriesPopover from '../components/RegionCountriesPopover.vue'
import RegionDialog from '../components/RegionDialog.vue'
import RegionGatewaysDialog from '../components/RegionGatewaysDialog.vue'

const auth = useAuthStore()
const canCreate = computed(() => auth.can(Permissions.RegionsCreate))
const canUpdate = computed(() => auth.can(Permissions.RegionsUpdate))


function gatewayWarning(region: Region) {
  if (!region.hasOnlineGateway) return 'No online gateway'
  if (!region.hasActiveOnlineGateway) return 'No online gateway enabled'
  return ''
}

function toRow(region: Region) {
  const noCountryText = region.isDefault ? 'Every country not in another region' : 'No countries yet'
  return {
    ...region,
    warning: gatewayWarning(region),
    noCountryText,
    countrySummary: region.countries.length ? region.countries.map(country => country.name).join(', ') : noCountryText,
  }
}

async function fetchRows(state: RegionListState) {
  const page = await listRegions(state)
  return { ...page, items: page.items.map(toRow) }
}

const { TableColumn, TableActions } = tableColumns<ReturnType<typeof toRow>>()
const table = ref<{ reload: () => Promise<void>, items: Region[] } | null>(null)
const reload = () => table.value?.reload()

// ── Windows ──
const createOpen = ref(false)
const editFor = ref<string | null>(null)
const countriesFor = ref<string | null>(null)
const gatewaysFor = ref<string | null>(null)
const defaultFor = ref<Region | null>(null)
const settingDefault = ref(false)
const defaultError = ref<string | null>(null)

const currentDefaultName = computed(() => table.value?.items.find(region => region.isDefault)?.name)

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
    await reload()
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
  reload()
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

  <ListTable
    ref="table"
    label="Regions"
    :noun="['region', 'regions']"
    :fetch="fetchRows"
    default-sort="created"
    storage-key="regions"
    search-placeholder="Search region or country"
  >
    <TableColumn field="name" label="Region" sortable>
      <template #default="{ row }">
        <span class="flex flex-wrap items-center gap-2">
          <span class="font-medium">{{ row.name }}</span>
          <Badge v-if="row.isDefault" data-test="default-badge">Default</Badge>
        </span>
      </template>
    </TableColumn>
    <TableColumn field="currency" label="Currency" sortable class="tabular-nums" />
    <TableColumn field="countries" label="Countries">
      <template #default="{ row }">
        <RegionCountriesPopover
          v-if="row.countries.length"
          :region-name="row.name"
          :countries="row.countries"
          :can-manage="canUpdate"
          @manage="countriesFor = row.id"
        />
        <span v-else class="text-[13px] text-muted-foreground">{{ row.noCountryText }}</span>
      </template>
    </TableColumn>
    <TableColumn field="gateways" label="Gateways" class="whitespace-normal">
      <template #default="{ row }">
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
    </TableColumn>
    <TableColumn field="status" label="Status" sortable>
      <template #default="{ row }">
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
    </TableColumn>
    <TableActions v-if="canUpdate">
      <template #default="{ row }">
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
    </TableActions>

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

    <template #empty="{ filtered, search, clearFilters }">
      <EmptyState v-if="filtered" :title="`No region matches &quot;${search}&quot;`" description="Search looks at region names and the countries in each region.">
        <Button variant="outline" @click="clearFilters">Clear search</Button>
      </EmptyState>
      <EmptyState v-else title="No regions yet" description="Create the first region. It becomes the default for every country." />
    </template>
  </ListTable>

  <RegionDialog :open="createOpen || !!editFor" :region-id="editFor" @saved="saved" @cancel="createOpen = false; editFor = null" />
  <RegionCountriesDialog :open="!!countriesFor" :region-id="countriesFor" @changed="reload" @close="countriesFor = null" />
  <RegionGatewaysDialog :open="!!gatewaysFor" :region-id="gatewaysFor" @changed="reload" @close="gatewaysFor = null" />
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
