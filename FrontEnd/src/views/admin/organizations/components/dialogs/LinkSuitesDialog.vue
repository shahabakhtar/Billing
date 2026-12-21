<script setup lang="ts">
import type { SuitesFeatureUsage, SuitesOrganization, SuitesOrganizationList, SuitesUsage } from '@/services/organizations'
import { ArrowLeft, ArrowRight, Building2, Check, Link2, Lock, ReceiptText, RefreshCw } from '@lucide/vue'
import { computed, ref, watch } from 'vue'
import { toast } from 'vue-sonner'
import DataPagination from '@/components/data/DataPagination.vue'
import SearchInput from '@/components/data/SearchInput.vue'
import StatusBadge from '@/components/display/StatusBadge.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import Skeleton from '@/components/feedback/Skeleton.vue'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { formatDate } from '@/lib/date'
import { initials } from '@/lib/format/text'
import { pageError } from '@/lib/forms'
import { getSuitesUsage, linkSuites, listSuitesOrganizations } from '@/services/organizations'

/**
 * Links the organization to its organization in Company Suits. Step 1 finds and selects it, linked or not;
 * Continue reads its usage of every feature, and step 2 compares it with this organization before linking.
 */
const props = defineProps<{
  open: boolean
  organizationId: string
  organizationName: string
  organizationSlug: string
  ownerName: string
  ownerEmail: string
}>()
const emit = defineEmits<{ close: [], linked: [] }>()

const pageSize = 10
const search = ref('')
const pageNumber = ref(1)
const list = ref<SuitesOrganizationList | null>(null)
const listLoading = ref(false)
const listError = ref<string | null>(null)

const selected = ref<SuitesOrganization | null>(null)
const reviewing = ref(false)
const picked = computed(() => reviewing.value ? selected.value : null)
const steps = ['Find organization', 'Check & link']
const currentStep = computed(() => picked.value ? 1 : 0)
const usage = ref<SuitesUsage | null>(null)
const usageLoading = ref(false)
const usageError = ref<string | null>(null)
const linking = ref(false)
const linkError = ref<string | null>(null)

let searchTimer: ReturnType<typeof setTimeout> | undefined
let listRequest = 0

watch(() => props.open, (open) => {
  if (!open) return
  search.value = ''
  pageNumber.value = 1
  selected.value = null
  reviewing.value = false
  linkError.value = null
  loadList()
}, { immediate: true })

watch(search, () => {
  clearTimeout(searchTimer)
  searchTimer = setTimeout(() => {
    pageNumber.value = 1
    loadList()
  }, 300)
})

async function loadList() {
  const request = ++listRequest
  listLoading.value = true
  listError.value = null
  try {
    const result = await listSuitesOrganizations(props.organizationId, { search: search.value.trim() || undefined, pageNumber: pageNumber.value, pageSize })
    if (request === listRequest) list.value = result
  }
  catch (failure) {
    if (request === listRequest) listError.value = pageError(failure, 'Couldn\'t list the organizations in Company Suits.')
  }
  finally {
    if (request === listRequest) listLoading.value = false
  }
}

function changePage(page: number) {
  pageNumber.value = page
  loadList()
}

async function review(organization: SuitesOrganization) {
  reviewing.value = true
  usage.value = null
  linkError.value = null
  usageLoading.value = true
  usageError.value = null
  try {
    usage.value = await getSuitesUsage(props.organizationId, organization.id)
  }
  catch (failure) {
    usageError.value = pageError(failure, 'Couldn\'t read the usage from Company Suits.')
  }
  finally {
    usageLoading.value = false
  }
}

function back() {
  reviewing.value = false
  usage.value = null
  linkError.value = null
}

const resultCount = computed(() => {
  const total = list.value?.totalItems ?? 0
  return `${total} ${total === 1 ? 'result' : 'results'}`
})

const ownersDiffer = computed(() => !!picked.value
  && (picked.value.ownerEmail ?? '').trim().toLowerCase() !== props.ownerEmail.trim().toLowerCase())

const statusWarning = computed(() => {
  switch (usage.value?.status) {
    case 'Pending': return 'The subscription is Pending'
    case 'Unpaid': return 'The subscription is Unpaid'
    case 'Cancelled': return 'The subscription is Cancelled'
    default: return null
  }
})

const allFit = computed(() => !!usage.value?.features.every(feature => feature.fits))

function usedText(feature: SuitesFeatureUsage) {
  if (!feature.inPlan) return `${feature.used} used · Not in the plan`
  if (feature.isUnlimited) return `${feature.used} used · Unlimited`
  return `${feature.used} / ${feature.max}`
}

function usedPercent(feature: SuitesFeatureUsage) {
  if (!feature.max) return 100
  return Math.min(100, Math.round(feature.used / feature.max * 100))
}

function maxDetail(feature: SuitesFeatureUsage) {
  if (!feature.inPlan || feature.isUnlimited) return ''
  return feature.max === feature.included ? 'No extras sold' : `${feature.included} in the plan, up to ${(feature.max ?? 0) - (feature.included ?? 0)} extra`
}

async function link() {
  if (!picked.value || !usage.value?.canLink || linking.value) return
  linking.value = true
  linkError.value = null
  try {
    const result = await linkSuites(props.organizationId, picked.value.id)
    if (result.synced) toast.success(`${props.organizationName} is linked to Company Suits.`)
    else toast.warning('Linked, but Company Suits didn’t answer. Use Sync now to send the plan and limits.')
    emit('linked')
    emit('close')
  }
  catch (failure) {
    linkError.value = pageError(failure, 'Couldn\'t link the organization. Please try again.')
  }
  finally {
    linking.value = false
  }
}
</script>

<template>
  <Dialog :open="open" @update:open="value => { if (!value && !linking) emit('close') }">
    <DialogContent class="flex max-h-[94vh] flex-col gap-0 overflow-hidden p-0 sm:max-w-[640px]" data-test="link-suites-dialog">
      <DialogHeader class="gap-1.5 px-6 pt-6 pr-12">
        <DialogTitle class="text-lg">Link to Company Suits</DialogTitle>
        <DialogDescription v-if="!picked">
          Find <span class="rounded-md border bg-muted px-1.5 py-0.5 text-xs font-medium text-foreground">{{ organizationName }}</span>
          among the organizations in Company Suits. Once linked, its plan, status and limits sync automatically.
        </DialogDescription>
        <DialogDescription v-else>
          Review ownership and plan limits before linking {{ organizationName }} to {{ picked.name }}.
        </DialogDescription>
      </DialogHeader>

      <ol class="m-0 mt-4 grid list-none grid-cols-2 gap-4 px-6" aria-label="Steps">
        <li
          v-for="(step, index) in steps"
          :key="step"
          :aria-current="index === currentStep ? 'step' : undefined"
          :class="['flex items-center gap-2 border-b-2 pb-2.5 text-sm', index === currentStep ? 'border-foreground font-semibold' : 'border-border text-muted-foreground']"
          :data-test="`step-${index + 1}`"
        >
          <span :class="['flex size-5 items-center justify-center rounded-full text-[11px] font-semibold', index <= currentStep ? 'bg-foreground text-background' : 'border']">
            <Check v-if="index < currentStep" class="size-3" aria-hidden="true" />
            <template v-else>{{ index + 1 }}</template>
          </span>
          {{ step }}
        </li>
      </ol>

      <div class="flex min-h-0 flex-1 flex-col gap-4 overflow-y-auto px-6 py-5">
        <template v-if="!picked">
          <SearchInput v-model="search" class="sm:w-full" label="Search Company Suits organizations" placeholder="Search by name, slug or owner email…" data-test="suites-search" />

          <AppAlert v-if="listError" variant="danger" :title="listError">
            <template #action>
              <Button variant="outline" size="sm" @click="loadList">Try again</Button>
            </template>
          </AppAlert>
          <div v-else-if="listLoading && !list" class="flex flex-col gap-2" role="status" aria-label="Loading organizations">
            <Skeleton v-for="row in 3" :key="row" class="h-20 w-full rounded-xl" />
          </div>
          <p v-else-if="list && !list.items.length" class="m-0 rounded-xl border px-4 py-6 text-center text-sm text-muted-foreground" data-test="no-suites-organizations">
            No organization in Company Suits matches.
          </p>
          <template v-else-if="list">
            <div class="flex items-center justify-between text-xs text-muted-foreground">
              <span class="font-medium">Organizations in Company Suits</span>
              <span class="tabular-nums" data-test="suites-count">{{ resultCount }}</span>
            </div>
            <div class="flex flex-col gap-2" role="radiogroup" aria-label="Organizations in Company Suits">
              <button
                v-for="organization in list.items"
                :key="organization.id"
                type="button"
                role="radio"
                :aria-checked="selected?.id === organization.id"
                :class="[
                  'grid w-full grid-cols-[auto_minmax(0,1fr)] items-start gap-3 rounded-xl border p-4 text-left transition-colors hover:bg-muted/60 focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none sm:grid-cols-[auto_minmax(0,1fr)_auto]',
                  selected?.id === organization.id && 'border-foreground bg-muted/60 ring-1 ring-foreground',
                ]"
                :data-test="`suites-organization-${organization.slug}`"
                @click="selected = organization"
              >
                <span class="flex size-9 items-center justify-center rounded-lg border bg-muted text-xs font-semibold" aria-hidden="true">{{ initials(organization.name) }}</span>
                <span class="flex min-w-0 flex-col gap-1">
                  <span class="flex flex-wrap items-center gap-2">
                    <span class="text-sm font-semibold">{{ organization.name }}</span>
                    <span class="rounded-md border bg-muted px-1.5 py-0.5 font-mono text-[11px] text-muted-foreground">{{ organization.slug }}</span>
                  </span>
                  <span class="text-xs break-all text-muted-foreground">Owner: {{ organization.ownerName || 'none' }}<template v-if="organization.ownerEmail"> · {{ organization.ownerEmail }}</template></span>
                  <span class="text-xs text-muted-foreground">Created {{ formatDate(organization.createdAt) }}</span>
                </span>
                <span class="col-start-2 flex items-center gap-2 sm:col-start-auto">
                  <StatusBadge v-if="organization.linkedOrganizationId" tone="info" data-test="linked-to">Linked to {{ organization.linkedOrganizationName }}</StatusBadge>
                  <StatusBadge v-else>Not linked</StatusBadge>
                  <Lock v-if="organization.linkedOrganizationId" class="size-4 text-muted-foreground" aria-hidden="true" data-test="linked-lock" />
                  <span v-else :class="['flex size-4 items-center justify-center rounded-full border', selected?.id === organization.id && 'border-foreground bg-foreground text-background']" aria-hidden="true">
                    <Check v-if="selected?.id === organization.id" class="size-3" />
                  </span>
                </span>
              </button>
            </div>
            <DataPagination
              v-if="list.totalItems > pageSize"
              :page="list.pageNumber"
              :total-pages="Math.ceil(list.totalItems / list.pageSize)"
              :total-items="list.totalItems"
              :page-count="list.items.length"
              :size="list.pageSize"
              :sizes="[pageSize]"
              :noun="['organization', 'organizations']"
              @update:page="changePage"
            />
          </template>
        </template>

        <template v-else>
          <div v-if="usageLoading" class="flex flex-col gap-3" role="status" aria-label="Reading the usage from Company Suits">
            <Skeleton class="h-32 w-full rounded-xl" />
            <Skeleton class="h-40 w-full rounded-xl" />
          </div>
          <AppAlert v-else-if="usageError" variant="danger" :title="usageError" data-test="usage-error">
            <template #action>
              <Button variant="outline" size="sm" @click="review(picked)">Try again</Button>
            </template>
          </AppAlert>
          <template v-else-if="usage">
            <AppAlert v-if="usage.problems.length" variant="danger" title="Can’t link this organization" data-test="link-problems">
              <ul class="m-0 pl-4">
                <li v-for="problem in usage.problems" :key="problem">{{ problem }}</li>
              </ul>
            </AppAlert>

            <div class="grid items-center gap-3 sm:grid-cols-[minmax(0,1fr)_auto_minmax(0,1fr)]" data-test="link-compare">
              <section class="flex h-full flex-col gap-1 rounded-xl border p-4">
                <span class="flex items-center justify-between text-xs text-muted-foreground">In billing<ReceiptText class="size-4" aria-hidden="true" /></span>
                <span class="mt-1 font-semibold">{{ organizationName }}</span>
                <span class="font-mono text-xs text-muted-foreground">{{ organizationSlug }}</span>
                <span class="mt-2 border-t pt-2 text-xs text-muted-foreground">Owner</span>
                <span class="text-[13px]">{{ ownerName }}</span>
                <span class="text-[13px] break-all text-muted-foreground">{{ ownerEmail }}</span>
              </section>
              <span class="mx-auto flex size-8 rotate-90 items-center justify-center rounded-full border bg-muted sm:rotate-0" aria-hidden="true"><ArrowRight class="size-4" /></span>
              <section class="flex h-full flex-col gap-1 rounded-xl border p-4">
                <span class="flex items-center justify-between text-xs text-muted-foreground">In Company Suits<Building2 class="size-4" aria-hidden="true" /></span>
                <span class="mt-1 font-semibold">{{ picked.name }}</span>
                <span class="font-mono text-xs text-muted-foreground">{{ picked.slug }}</span>
                <span class="mt-2 flex items-center justify-between border-t pt-2 text-xs text-muted-foreground">
                  Owner<StatusBadge v-if="ownersDiffer" tone="warning" data-test="owner-different">Different</StatusBadge>
                </span>
                <span :class="['text-[13px]', ownersDiffer && 'text-warning-fg']">{{ picked.ownerName || 'None' }}</span>
                <span :class="['text-[13px] break-all', ownersDiffer ? 'text-warning-fg' : 'text-muted-foreground']">{{ picked.ownerEmail || 'No email' }}</span>
              </section>
            </div>

            <AppAlert v-if="ownersDiffer" variant="attention" title="The owners are different people" data-test="owners-differ">
              Billing is owned by {{ ownerName }}, while Company Suits is owned by {{ picked.ownerName || 'no one' }}. Check that this is the same company before linking. Neither owner will be changed.
            </AppAlert>
            <AppAlert v-if="statusWarning" variant="attention" :title="statusWarning" data-test="status-warning">
              Linking still works, but Company Suits blocks {{ organizationName }} as soon as it gets this status, until it is paid.
            </AppAlert>

            <section class="overflow-hidden rounded-xl border" data-test="link-fit">
              <div class="flex items-center justify-between gap-3 bg-muted/60 px-4 py-3">
                <span class="text-sm font-semibold">Plan & limits check</span>
                <StatusBadge :tone="allFit ? 'success' : 'danger'" data-test="fit-summary">{{ allFit ? 'All limits fit' : 'Over the plan' }}</StatusBadge>
              </div>
              <div v-for="feature in usage.features" :key="feature.applicationFeatureId" class="flex flex-wrap items-center gap-3 border-t px-4 py-3" :data-test="`fit-${feature.name}`">
                <span class="flex min-w-0 flex-1 flex-col">
                  <span class="text-sm font-medium">{{ feature.name }}</span>
                  <span v-if="maxDetail(feature)" class="text-xs text-muted-foreground">{{ maxDetail(feature) }}</span>
                </span>
                <span class="flex flex-col items-end gap-1">
                  <span class="text-[13px] tabular-nums">{{ usedText(feature) }}</span>
                  <span v-if="feature.inPlan && !feature.isUnlimited" class="h-1 w-20 overflow-hidden rounded-full bg-muted" aria-hidden="true">
                    <span :class="['block h-full rounded-full', feature.fits ? 'bg-foreground' : 'bg-danger']" :style="{ width: `${usedPercent(feature)}%` }" />
                  </span>
                </span>
                <StatusBadge :tone="feature.fits ? 'success' : 'danger'">{{ feature.fits ? 'Fits' : `Over by ${feature.used - (feature.max ?? 0)}` }}</StatusBadge>
              </div>
            </section>

            <section v-if="usage.canLink" class="rounded-xl border p-4">
              <h3 class="m-0 mb-2 text-sm font-semibold">What happens when you link</h3>
              <ul class="m-0 flex list-none flex-col gap-2 p-0 text-[13px] text-muted-foreground">
                <li class="flex gap-2.5"><Link2 class="mt-0.5 size-4 shrink-0" aria-hidden="true" />Saves {{ picked.name }} as {{ organizationName }}’s organization in Company Suits. No other billing organization can link to it.</li>
                <li class="flex gap-2.5"><RefreshCw class="mt-0.5 size-4 shrink-0" aria-hidden="true" />Syncs the plan, status and limits now, then again every day.</li>
                <li class="flex gap-2.5"><Lock class="mt-0.5 size-4 shrink-0" aria-hidden="true" />Linking can’t be undone from this page.</li>
              </ul>
            </section>
          </template>

          <AppAlert v-if="linkError" variant="danger" :title="linkError" data-test="link-error" />
        </template>
      </div>

      <div class="flex flex-wrap items-center gap-2 border-t px-6 py-4">
        <template v-if="!picked">
          <span class="min-w-0 flex-1 truncate text-[13px] text-muted-foreground" data-test="selected">
            <template v-if="selected">Selected: <span class="font-semibold text-foreground">{{ selected.name }}</span></template>
            <template v-else>Select an organization to continue</template>
          </span>
          <Button variant="outline" @click="emit('close')">Cancel</Button>
          <Button :disabled="!selected" data-test="continue" @click="review(selected!)">Continue to review<ArrowRight aria-hidden="true" /></Button>
        </template>
        <template v-else>
          <Button variant="outline" :disabled="linking" data-test="back" @click="back"><ArrowLeft aria-hidden="true" />Back</Button>
          <span class="flex-1" />
          <Button variant="outline" :disabled="linking" @click="emit('close')">Cancel</Button>
          <Button :disabled="!usage?.canLink || linking" data-test="confirm-link" @click="link">{{ linking ? 'Linking…' : 'Link organization' }}</Button>
        </template>
      </div>
    </DialogContent>
  </Dialog>
</template>
