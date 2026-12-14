<script setup lang="ts">
import type { ApplicationDetails, ApplicationFeature } from '@/services/applications'
import { ChevronLeft, Info } from '@lucide/vue'
import { computed, ref, watch } from 'vue'
import { RouterLink } from 'vue-router'
import { toast } from 'vue-sonner'
import { ApiError } from '@/api/errors'
import { tableColumns } from '@/components/data/columns'
import DataTable from '@/components/data/DataTable.vue'
import LabelCapsule from '@/components/display/LabelCapsule.vue'
import StatusCapsule from '@/components/display/StatusCapsule.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import ConfirmDialog from '@/components/feedback/ConfirmDialog.vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import { Button } from '@/components/ui/button'
import { Card, CardDescription, CardFooter, CardHeader, CardTitle } from '@/components/ui/card'
import { formatDateTime } from '@/lib/date'
import { Permissions } from '@/lib/permissions'
import { pageError } from '@/lib/forms'
import { enableFeature, getApplication } from '@/services/applications'
import { useAuthStore } from '@/stores/auth'
import RoleTile from '../../roles/components/RoleTile.vue'
import DisableFeatureDialog from '../components/dialogs/DisableFeatureDialog.vue'
import FeatureHistoryDialog from '../components/dialogs/FeatureHistoryDialog.vue'

const props = defineProps<{ id: string }>()

const auth = useAuthStore()
const canDisable = computed(() => auth.can(Permissions.ApplicationFeaturesDisable))

const application = ref<ApplicationDetails | null>(null)
const loading = ref(true)
const loadError = ref<string | null>(null)
const notFound = ref(false)

async function load() {
  loading.value = true
  loadError.value = null
  notFound.value = false
  try {
    application.value = await getApplication(props.id)
  }
  catch (failure) {
    if (failure instanceof ApiError && failure.status === 404)
      notFound.value = true
    else
      loadError.value = pageError(failure, 'Something went wrong. Please try again.') ?? 'Something went wrong. Please try again.'
  }
  finally {
    loading.value = false
  }
}
watch(() => props.id, load, { immediate: true })

/** The disabled parent that switches this feature off, if any. */
function offBy(feature: ApplicationFeature) {
  const parent = application.value?.features.find(item => item.id === feature.parentFeatureId)
  return parent?.isDisabled ? parent.name : null
}

const features = computed(() => (application.value?.features ?? []).map(feature => ({
  ...feature,
  offByParent: offBy(feature),
  isOff: feature.isDisabled || !!offBy(feature),
  statusText: feature.isDisabled ? 'Disabled' : offBy(feature) ? 'Off' : 'Enabled',
  kindText: feature.kind === 'Quota' ? `Limit in ${plural(feature.unitLabel)}` : 'On or off',
  untilText: feature.disabledUntil ? `Until ${formatDateTime(feature.disabledUntil)}` : 'Until someone enables it',
  byText: feature.disabledByName ? `By ${feature.disabledByName}, ${formatDateTime(feature.disabledAt)}` : `Since ${formatDateTime(feature.disabledAt)}`,
  canDisable: canDisable.value && !feature.isDisabled && !feature.isMandatory && !offBy(feature),
  canEnable: canDisable.value && feature.isDisabled,
})))
const disabled = computed(() => features.value.filter(feature => feature.isOff))
const disabledSummary = computed(() => disabled.value.length === 1
  ? `${disabled.value[0]!.name} is disabled for every organization.`
  : `${disabled.value.length} features are disabled for every organization.`)

function plural(unit: string) {
  return !unit ? 'units' : unit.endsWith('s') ? unit : `${unit}s`
}

// The elbow line that ties a child feature to the parent above it.
const childConnector = 'before:absolute before:-left-5 before:-top-2 before:h-5 before:w-3 before:rounded-bl-md before:border-b before:border-l'

const disabling = ref<ApplicationFeature | null>(null)
const viewingHistory = ref<ApplicationFeature | null>(null)
const enabling = ref<ApplicationFeature | null>(null)
const enablingBusy = ref(false)
const enableError = ref<string | null>(null)

function disabledSaved(saved: ApplicationDetails) {
  application.value = saved
  disabling.value = null
}

function askEnable(feature: ApplicationFeature) {
  enableError.value = null
  enabling.value = feature
}

async function confirmEnable() {
  if (!enabling.value || !application.value) return
  enablingBusy.value = true
  enableError.value = null
  try {
    application.value = await enableFeature(application.value.id, enabling.value.id)
    toast.success(`${enabling.value.name} enabled`)
    enabling.value = null
  }
  catch (failure) {
    enableError.value = pageError(failure, 'Something went wrong. Please try again.')
  }
  finally {
    enablingBusy.value = false
  }
}

const { TableColumn, TableActions } = tableColumns<(typeof features.value)[number]>()
</script>

<template>
  <RouterLink :to="{ name: 'applications' }" class="inline-flex w-fit items-center gap-1.5 text-[13px] font-medium text-muted-foreground hover:text-foreground">
    <ChevronLeft class="size-3.5" aria-hidden="true" />
    Applications
  </RouterLink>

  <div v-if="loading" class="flex flex-col gap-5" aria-busy="true">
    <div class="flex items-center gap-4">
      <span class="size-14 animate-pulse rounded-xl bg-muted" />
      <span class="h-6 w-48 animate-pulse rounded bg-muted" />
    </div>
    <span class="h-80 animate-pulse rounded-xl bg-muted" />
  </div>

  <EmptyState v-else-if="notFound" title="This application doesn't exist" description="Check the link, or go back to the list.">
    <Button variant="outline" as-child>
      <RouterLink :to="{ name: 'applications' }">Back to applications</RouterLink>
    </Button>
  </EmptyState>

  <AppAlert v-else-if="loadError" variant="danger" :title="`Couldn't load the application. ${loadError}`">
    <template #action>
      <Button variant="outline" size="sm" @click="load">Try again</Button>
    </template>
  </AppAlert>

  <template v-else-if="application">
    <div class="flex items-center gap-3.5">
      <RoleTile :name="application.name" size="lg" />
      <div class="min-w-0">
        <div class="flex flex-wrap items-center gap-2.5">
          <h1 class="text-[22px] font-semibold tracking-[-0.015em] md:text-[26px]">{{ application.name }}</h1>
          <StatusCapsule :on="application.isActive">{{ application.isActive ? 'Active' : 'Inactive' }}</StatusCapsule>
        </div>
        <p class="mt-0.5 text-sm text-muted-foreground">{{ application.code }}. {{ application.description }}</p>
      </div>
    </div>

    <div v-if="disabled.length > 0" role="status" class="flex items-start gap-2.5 rounded-lg border px-3.5 py-3 text-sm leading-normal" data-test="disabled-summary">
      <Info class="mt-0.5 size-4.5 shrink-0" aria-hidden="true" />
      <span>{{ disabledSummary }}</span>
    </div>

    <Card aria-labelledby="features-title" class="gap-0 py-0">
      <CardHeader class="border-b border-line-soft py-4">
        <CardTitle id="features-title" class="text-[15px]">Features</CardTitle>
        <CardDescription>Disabling a feature switches it off for every organization straight away. Plans, subscriptions and invoices don't change, so it comes back for everyone when you enable it.</CardDescription>
      </CardHeader>

      <DataTable label="Features" :rows="features" :loaded="true">
        <TableColumn field="name" label="Feature">
          <template #default="{ row }">
            <div :class="['relative flex flex-col gap-0.5', row.parentFeatureId && ['ml-7', childConnector]]" :data-test="`feature-${row.code}`">
              <span class="flex items-center gap-2 font-medium">
                {{ row.name }}
                <LabelCapsule v-if="row.isMandatory">Required</LabelCapsule>
              </span>
              <span class="max-w-60 text-[13px] leading-snug whitespace-normal text-muted-foreground">{{ row.description }}</span>
            </div>
          </template>
        </TableColumn>
        <TableColumn field="kindText" label="Type" />
        <TableColumn field="isDisabled" label="Status">
          <template #default="{ row }">
            <StatusCapsule :on="!row.isOff" :data-test="`status-${row.code}`">{{ row.statusText }}</StatusCapsule>
          </template>
        </TableColumn>
        <TableColumn field="disabledReason" label="Why it's disabled">
          <template #default="{ row }">
            <span v-if="!row.isDisabled && row.offByParent" class="text-[13px] leading-snug whitespace-normal text-muted-foreground">Off because {{ row.offByParent }} is off</span>
            <div v-else-if="row.isDisabled" class="flex max-w-65 flex-col gap-0.5 whitespace-normal">
              <span class="font-medium">{{ row.disabledReason }}</span>
              <span class="text-[13px] leading-snug text-muted-foreground">{{ row.untilText }}</span>
              <span v-if="row.disabledMessage" class="text-[13px] leading-snug text-muted-foreground">“{{ row.disabledMessage }}”</span>
              <span class="text-[13px] leading-snug text-muted-foreground">{{ row.byText }}</span>
            </div>
          </template>
        </TableColumn>
        <TableActions>
          <template #default="{ row }">
            <div class="flex justify-end gap-1.5">
              <Button size="sm" variant="ghost" :aria-label="`History of ${row.name}`" :data-test="`history-${row.code}`" @click="viewingHistory = row">History</Button>
              <template v-if="row.canEnable">
                <Button size="sm" variant="outline" :aria-label="`Change why ${row.name} is disabled`" :data-test="`change-${row.code}`" @click="disabling = row">Change</Button>
                <Button size="sm" :aria-label="`Enable ${row.name}`" :data-test="`enable-${row.code}`" @click="askEnable(row)">Enable</Button>
              </template>
              <Button v-if="row.canDisable" size="sm" variant="outline" :aria-label="`Disable ${row.name}`" :data-test="`disable-${row.code}`" @click="disabling = row">Disable</Button>
            </div>
          </template>
        </TableActions>

        <template #mobile="{ row }">
          <div :class="['flex flex-col gap-2', row.parentFeatureId && 'ml-4 border-l pl-3']">
            <div class="flex items-center gap-2.5">
              <span class="flex flex-1 flex-wrap items-center gap-2 font-medium">
                {{ row.name }}
                <LabelCapsule v-if="row.isMandatory">Required</LabelCapsule>
              </span>
              <StatusCapsule :on="!row.isOff">{{ row.statusText }}</StatusCapsule>
            </div>
            <span v-if="!row.isDisabled && row.offByParent" class="text-[13px] text-muted-foreground">Off because {{ row.offByParent }} is off</span>
            <span class="text-[13px] leading-snug text-muted-foreground">{{ row.kindText }}. {{ row.description }}</span>
            <div v-if="row.isDisabled" class="flex flex-col gap-0.5 text-sm">
              <span class="font-medium">{{ row.disabledReason }}</span>
              <span class="text-[13px] text-muted-foreground">{{ row.untilText }}</span>
              <span v-if="row.disabledMessage" class="text-[13px] text-muted-foreground">“{{ row.disabledMessage }}”</span>
            </div>
            <div class="flex flex-wrap gap-2">
              <Button size="sm" variant="outline" @click="viewingHistory = row">History</Button>
              <template v-if="row.canEnable">
                <Button size="sm" variant="outline" @click="disabling = row">Change</Button>
                <Button size="sm" @click="askEnable(row)">Enable</Button>
              </template>
              <Button v-if="row.canDisable" size="sm" variant="outline" @click="disabling = row">Disable</Button>
            </div>
          </div>
        </template>

        <template #empty>
          <EmptyState title="No features yet" description="Features are added by developers." />
        </template>
      </DataTable>

      <CardFooter class="border-t border-line-soft py-3">
        <span class="text-[13px] text-muted-foreground" data-test="features-footer">
          {{ canDisable
            ? `Required features are in every plan of ${application.name}, so they can't be disabled.`
            : 'You can view features. Disabling them needs the Disable features permission.' }}
        </span>
      </CardFooter>
    </Card>

    <DisableFeatureDialog
      :application-id="application.id"
      :application-name="application.name"
      :feature="disabling"
      @saved="disabledSaved"
      @cancel="disabling = null"
    />
    <FeatureHistoryDialog :application-id="application.id" :feature="viewingHistory" @close="viewingHistory = null" />
    <ConfirmDialog
      :open="!!enabling"
      :title="`Enable ${enabling?.name} in ${application.name}?`"
      :description="`Every organization whose plan includes ${enabling?.name} can use it again straight away. The reason and message you gave stay in its history.`"
      cancel-text="Keep disabled"
      :confirm-text="`Enable ${enabling?.name}`"
      :loading="enablingBusy"
      :error="enableError"
      @confirm="confirmEnable"
      @cancel="enabling = null"
    />
  </template>
</template>
